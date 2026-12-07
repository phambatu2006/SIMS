
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Grades;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeApprovalDecisionValidationTests
{
    // ==========================================
    // 1. Validation Helper
    // ==========================================

    private static bool IsValid(object model)
    {
        var context = new ValidationContext(model);

        var errors = new List<ValidationResult>();

        return Validator.TryValidateObject(
            model,
            context,
            errors,
            validateAllProperties: true);
    }

    // ==========================================
    // 2. Valid Request Factory
    // ==========================================

    private static GradeApprovalDecisionRequest
        ValidRequest()
    {
        return new GradeApprovalDecisionRequest
        {
            GradeSheetId = 1,

            Decision = "Approved",

            Reason = "Grades verified.",

            RowVersion = new byte[8]
        };
    }

    // ==========================================
    // TC01: Valid Approved Request
    // ==========================================

    [Fact]
    public void ApprovedRequest_IsValid()
    {
        var request = ValidRequest();

        Assert.True(IsValid(request));
    }

    // ==========================================
    // TC02: Valid Returned Request
    // ==========================================

    [Fact]
    public void ReturnedRequest_IsValid()
    {
        var request = ValidRequest();

        request.Decision = "Returned";

        request.Reason =
            "Some student scores need correction.";

        Assert.True(IsValid(request));
    }

    // ==========================================
    // TC03: GradeSheetId = 0
    // ==========================================

    [Fact]
    public void GradeSheetId_Zero_IsInvalid()
    {
        var request = ValidRequest();

        request.GradeSheetId = 0;

        Assert.False(IsValid(request));
    }

    // ==========================================
    // TC04: Negative GradeSheetId
    // ==========================================

    [Fact]
    public void GradeSheetId_Negative_IsInvalid()
    {
        var request = ValidRequest();

        request.GradeSheetId = -1;

        Assert.False(IsValid(request));
    }

    // ==========================================
    // TC05: Empty Decision
    // ==========================================

    [Fact]
    public void Decision_Empty_IsInvalid()
    {
        var request = ValidRequest();

        request.Decision = string.Empty;

        Assert.False(IsValid(request));
    }

    // ==========================================
    // TC06: Null Decision
    // ==========================================

    [Fact]
    public void Decision_Null_IsInvalid()
    {
        var request = ValidRequest();

        request.Decision = null!;

        Assert.False(IsValid(request));
    }

    // ==========================================
    // TC07: Decision Over 24 Characters
    // ==========================================

    [Fact]
    public void Decision_TooLong_IsInvalid()
    {
        var request = ValidRequest();

        request.Decision = new string('A', 25);

        Assert.False(IsValid(request));
    }

    // ==========================================
    // TC08: Null Reason For Approved
    // ==========================================

    [Fact]
    public void Approved_WithNullReason_IsValid()
    {
        var request = ValidRequest();

        request.Reason = null;

        Assert.True(IsValid(request));
    }

    // ==========================================
    // TC09: Reason Exactly 600 Characters
    // ==========================================

    [Fact]
    public void Reason_600Characters_IsValid()
    {
        var request = ValidRequest();

        request.Reason = new string('A', 600);

        Assert.True(IsValid(request));
    }

    // ==========================================
    // TC10: Reason Over 600 Characters
    // ==========================================

    [Fact]
    public void Reason_601Characters_IsInvalid()
    {
        var request = ValidRequest();

        request.Reason = new string('A', 601);

        Assert.False(IsValid(request));
    }

    // ==========================================
    // TC11: Empty RowVersion
    // ==========================================

    [Fact]
    public void RowVersion_Empty_IsInvalid()
    {
        var request = ValidRequest();

        request.RowVersion = Array.Empty<byte>();

        Assert.False(IsValid(request));
    }

    // ==========================================
    // TC12: RowVersion Too Short
    // ==========================================

    [Fact]
    public void RowVersion_SevenBytes_IsInvalid()
    {
        var request = ValidRequest();

        request.RowVersion = new byte[7];

        Assert.False(IsValid(request));
    }

    // ==========================================
    // TC13: RowVersion Too Long
    // ==========================================

    [Fact]
    public void RowVersion_NineBytes_IsInvalid()
    {
        var request = ValidRequest();

        request.RowVersion = new byte[9];

        Assert.False(IsValid(request));
    }

    // ==========================================
    // TC14: Correct RowVersion
    // ==========================================

    [Fact]
    public void RowVersion_EightBytes_IsValid()
    {
        var request = ValidRequest();

        request.RowVersion = new byte[8];

        Assert.True(IsValid(request));
    }
}
