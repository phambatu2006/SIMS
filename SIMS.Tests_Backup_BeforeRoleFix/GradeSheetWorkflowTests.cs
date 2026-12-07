
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Services;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeSheetWorkflowTests
{
    // ==========================================
    // 1. VALID STATUS
    // ==========================================

    [Theory]
    [InlineData("Draft")]
    [InlineData("Submitted")]
    [InlineData("Returned")]
    [InlineData("Approved")]
    [InlineData("Published")]
    public void ValidStatus_ReturnsTrue(string status)
    {
        Assert.True(
            GradeSheetWorkflow.IsValidStatus(status));
    }

    // ==========================================
    // 2. INVALID STATUS
    // ==========================================

    [Theory]
    [InlineData("")]
    [InlineData("Invalid")]
    [InlineData("Deleted")]
    [InlineData("draft")]
    [InlineData(null)]
    public void InvalidStatus_ReturnsFalse(
        string? status)
    {
        Assert.False(
            GradeSheetWorkflow.IsValidStatus(status));
    }

    // ==========================================
    // 3. VALID TRANSITIONS
    // ==========================================

    [Theory]
    [InlineData("Draft", "Submitted")]
    [InlineData("Returned", "Submitted")]
    [InlineData("Submitted", "Approved")]
    [InlineData("Submitted", "Returned")]
    [InlineData("Approved", "Published")]
    public void ValidTransition_ReturnsTrue(
        string currentStatus,
        string targetStatus)
    {
        Assert.True(
            GradeSheetWorkflow.CanTransition(
                currentStatus,
                targetStatus));
    }

    // ==========================================
    // 4. INVALID TRANSITIONS
    // ==========================================

    [Theory]
    [InlineData("Draft", "Approved")]
    [InlineData("Draft", "Published")]
    [InlineData("Returned", "Approved")]
    [InlineData("Submitted", "Published")]
    [InlineData("Published", "Draft")]
    [InlineData("Draft", "Draft")]
    public void InvalidTransition_ReturnsFalse(
        string currentStatus,
        string targetStatus)
    {
        Assert.False(
            GradeSheetWorkflow.CanTransition(
                currentStatus,
                targetStatus));
    }

    // ==========================================
    // 5. EDITABLE STATUS
    // ==========================================

    [Theory]
    [InlineData("Draft")]
    [InlineData("Returned")]
    public void EditableStatus_AllowsScoreEditing(
        string status)
    {
        Assert.True(
            GradeSheetWorkflow.CanEditScores(status));
    }

    // ==========================================
    // 6. LOCKED STATUS
    // ==========================================

    [Theory]
    [InlineData("Submitted")]
    [InlineData("Approved")]
    [InlineData("Published")]
    public void LockedStatus_RejectsScoreEditing(
        string status)
    {
        Assert.False(
            GradeSheetWorkflow.CanEditScores(status));
    }

    // ==========================================
    // 7. REQUIRED SCORES
    // ==========================================

    [Fact]
    public void CompleteRequiredScores_ReturnsTrue()
    {
        var components =
            new List<(bool IsRequired, decimal? Score)>
            {
                (true, 8.50m),
                (true, 9.00m),
                (false, null)
            };

        Assert.True(
            GradeSheetWorkflow
                .AreRequiredScoresComplete(components));
    }

    [Fact]
    public void MissingRequiredScore_ReturnsFalse()
    {
        var components =
            new List<(bool IsRequired, decimal? Score)>
            {
                (true, 8.50m),
                (true, null),
                (false, null)
            };

        Assert.False(
            GradeSheetWorkflow
                .AreRequiredScoresComplete(components));
    }

    [Fact]
    public void ZeroScore_IsConsideredEntered()
    {
        var components =
            new List<(bool IsRequired, decimal? Score)>
            {
                (true, 0m),
                (true, 7.50m)
            };

        Assert.True(
            GradeSheetWorkflow
                .AreRequiredScoresComplete(components));
    }

    // ==========================================
    // 8. COMPONENT WEIGHTS
    // ==========================================

    [Fact]
    public void WeightTotal100_ReturnsTrue()
    {
        decimal[] weights = { 40m, 60m };

        Assert.True(
            GradeSheetWorkflow.IsWeightTotalValid(
                weights));
    }

    [Fact]
    public void WeightBelow100_ReturnsFalse()
    {
        decimal[] weights = { 30m, 50m };

        Assert.False(
            GradeSheetWorkflow.IsWeightTotalValid(
                weights));
    }

    [Fact]
    public void WeightAbove100_ReturnsFalse()
    {
        decimal[] weights = { 60m, 60m };

        Assert.False(
            GradeSheetWorkflow.IsWeightTotalValid(
                weights));
    }

    [Fact]
    public void EmptyWeights_ReturnsFalse()
    {
        decimal[] weights = Array.Empty<decimal>();

        Assert.False(
            GradeSheetWorkflow.IsWeightTotalValid(
                weights));
    }

    // ==========================================
    // 9. TRANSITION VALIDATION EXCEPTIONS
    // ==========================================

    [Fact]
    public void ValidateTransition_Valid_DoesNotThrow()
    {
        var exception = Record.Exception(
            () => GradeSheetWorkflow
                .ValidateTransition(
                    "Draft",
                    "Submitted"));

        Assert.Null(exception);
    }

    [Fact]
    public void ValidateTransition_Invalid_Throws()
    {
        Assert.Throws<ValidationException>(
            () => GradeSheetWorkflow
                .ValidateTransition(
                    "Draft",
                    "Published"));
    }
}
