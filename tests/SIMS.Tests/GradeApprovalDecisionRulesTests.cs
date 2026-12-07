
using System;
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Grades;
using SIMS.Application.Services;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeApprovalDecisionRulesTests
{
    // ==========================================
    // 1. VALID REQUEST FACTORY
    // ==========================================

    private static GradeApprovalDecisionRequest
        CreateValidRequest(
            string decision = "Approved",
            string? reason = null)
    {
        return new GradeApprovalDecisionRequest
        {
            GradeSheetId = 1,
            Decision = decision,
            Reason = reason,
            RowVersion = new byte[8]
        };
    }

    // ==========================================
    // 2. VALID DECISIONS
    // ==========================================

    [Theory]
    [InlineData("Approved")]
    [InlineData("Returned")]
    public void ValidDecision_ReturnsTrue(
        string decision)
    {
        Assert.True(
            GradeApprovalDecisionRules
                .IsValidDecision(decision));
    }

    // ==========================================
    // 3. INVALID DECISIONS
    // ==========================================

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Rejected")]
    [InlineData("Published")]
    [InlineData("approved")]
    public void InvalidDecision_ReturnsFalse(
        string? decision)
    {
        Assert.False(
            GradeApprovalDecisionRules
                .IsValidDecision(decision));
    }

    // ==========================================
    // 4. APPROVED WITHOUT REASON
    // ==========================================

    [Fact]
    public void Approved_NullReason_IsValid()
    {
        Assert.True(
            GradeApprovalDecisionRules.IsReasonValid(
                "Approved",
                null));
    }

    // ==========================================
    // 5. RETURNED WITH REASON
    // ==========================================

    [Fact]
    public void Returned_ValidReason_IsValid()
    {
        Assert.True(
            GradeApprovalDecisionRules.IsReasonValid(
                "Returned",
                "Please correct the exam scores."));
    }

    // ==========================================
    // 6. RETURNED WITHOUT REASON
    // ==========================================

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Returned_MissingReason_IsInvalid(
        string? reason)
    {
        Assert.False(
            GradeApprovalDecisionRules.IsReasonValid(
                "Returned",
                reason));
    }

    // ==========================================
    // 7. REASON LENGTH
    // ==========================================

    [Fact]
    public void Reason_600Characters_IsValid()
    {
        var reason = new string('A', 600);

        Assert.True(
            GradeApprovalDecisionRules.IsReasonValid(
                "Returned",
                reason));
    }

    [Fact]
    public void Reason_601Characters_IsInvalid()
    {
        var reason = new string('A', 601);

        Assert.False(
            GradeApprovalDecisionRules.IsReasonValid(
                "Returned",
                reason));
    }

    // ==========================================
    // 8. VALID APPROVAL REQUEST
    // ==========================================

    [Fact]
    public void ValidApprovedRequest_DoesNotThrow()
    {
        var request = CreateValidRequest();

        var exception = Record.Exception(
            () => GradeApprovalDecisionRules
                .ValidateRequest(request));

        Assert.Null(exception);
    }

    // ==========================================
    // 9. VALID RETURN REQUEST
    // ==========================================

    [Fact]
    public void ValidReturnedRequest_DoesNotThrow()
    {
        var request = CreateValidRequest(
            "Returned",
            "Correction required.");

        var exception = Record.Exception(
            () => GradeApprovalDecisionRules
                .ValidateRequest(request));

        Assert.Null(exception);
    }

    // ==========================================
    // 10. INVALID APPROVAL DECISION
    // ==========================================

    [Fact]
    public void InvalidDecision_ThrowsValidationException()
    {
        var request = CreateValidRequest(
            "Rejected");

        Assert.Throws<ValidationException>(
            () => GradeApprovalDecisionRules
                .ValidateRequest(request));
    }

    // ==========================================
    // 11. RETURNED WITHOUT REASON
    // ==========================================

    [Fact]
    public void ReturnedWithoutReason_Throws()
    {
        var request = CreateValidRequest(
            "Returned",
            "   ");

        Assert.Throws<ValidationException>(
            () => GradeApprovalDecisionRules
                .ValidateRequest(request));
    }

    // ==========================================
    // 12. INVALID ROWVERSION
    // ==========================================

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(9)]
    public void InvalidRowVersion_Throws(
        int length)
    {
        var request = CreateValidRequest();

        request.RowVersion = new byte[length];

        Assert.Throws<ValidationException>(
            () => GradeApprovalDecisionRules
                .ValidateRequest(request));
    }

    // ==========================================
    // 13. VALID STATUS TRANSITIONS
    // ==========================================

    [Theory]
    [InlineData("Submitted", "Approved")]
    [InlineData("Submitted", "Returned")]
    public void ValidTransition_DoesNotThrow(
        string currentStatus,
        string decision)
    {
        var exception = Record.Exception(
            () => GradeApprovalDecisionRules
                .ValidateTransition(
                    currentStatus,
                    decision));

        Assert.Null(exception);
    }

    // ==========================================
    // 14. INVALID STATUS TRANSITIONS
    // ==========================================

    [Theory]
    [InlineData("Draft", "Approved")]
    [InlineData("Draft", "Returned")]
    [InlineData("Approved", "Returned")]
    [InlineData("Returned", "Approved")]
    [InlineData("Published", "Approved")]
    public void InvalidTransition_Throws(
        string currentStatus,
        string decision)
    {
        Assert.Throws<ValidationException>(
            () => GradeApprovalDecisionRules
                .ValidateTransition(
                    currentStatus,
                    decision));
    }

    // ==========================================
    // 15. NORMALIZE REASON
    // ==========================================

    [Fact]
    public void NormalizeReason_RemovesWhitespace()
    {
        var result =
            GradeApprovalDecisionRules
                .NormalizeReason(
                    "  Please correct the scores.  ");

        Assert.Equal(
            "Please correct the scores.",
            result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NormalizeReason_Empty_ReturnsNull(
        string? reason)
    {
        var result =
            GradeApprovalDecisionRules
                .NormalizeReason(reason);

        Assert.Null(result);
    }
}
