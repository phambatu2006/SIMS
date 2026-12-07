
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Grades;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeContractValidationTests
{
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

    private static UpdateGradeEntryScoreRequest
        ValidScoreRequest()
    {
        return new UpdateGradeEntryScoreRequest
        {
            GradeEntryId = 1,
            Score = 8.5m,
            Reason = "Grade entered by lecturer.",
            ExpectedScore = null,
            ExpectedUpdatedAt = null,
            HasExpectedSnapshot = true
        };
    }

    [Fact]
    public void Score_Zero_IsValid()
    {
        var request = ValidScoreRequest();
        request.Score = 0m;
        Assert.True(IsValid(request));
    }

    [Fact]
    public void Score_Ten_IsValid()
    {
        var request = ValidScoreRequest();
        request.Score = 10m;
        Assert.True(IsValid(request));
    }

    [Fact]
    public void Score_TwoDecimalPlaces_IsValid()
    {
        var request = ValidScoreRequest();
        request.Score = 8.75m;
        Assert.True(IsValid(request));
    }

    [Fact]
    public void Score_Negative_IsInvalid()
    {
        var request = ValidScoreRequest();
        request.Score = -1m;
        Assert.False(IsValid(request));
    }

    [Fact]
    public void Score_GreaterThanTen_IsInvalid()
    {
        var request = ValidScoreRequest();
        request.Score = 10.01m;
        Assert.False(IsValid(request));
    }

    [Fact]
    public void Score_Null_IsInvalid()
    {
        var request = ValidScoreRequest();
        request.Score = null;
        Assert.False(IsValid(request));
    }

    [Fact]
    public void GradeEntryId_Zero_IsInvalid()
    {
        var request = ValidScoreRequest();
        request.GradeEntryId = 0;
        Assert.False(IsValid(request));
    }

    [Fact]
    public void Reason_Empty_IsInvalid()
    {
        var request = ValidScoreRequest();
        request.Reason = string.Empty;
        Assert.False(IsValid(request));
    }

    [Fact]
    public void GradeSheetId_Zero_IsInvalid()
    {
        var request = new ChangeGradeSheetStatusRequest
        {
            GradeSheetId = 0,
            Status = "Submitted",
            RowVersion = new byte[8]
        };

        Assert.False(IsValid(request));
    }

    [Fact]
    public void Status_Empty_IsInvalid()
    {
        var request = new ChangeGradeSheetStatusRequest
        {
            GradeSheetId = 1,
            Status = string.Empty,
            RowVersion = new byte[8]
        };

        Assert.False(IsValid(request));
    }

    [Fact]
    public void MissingGradeSnapshot_IsInvalid()
    {
        var request = ValidScoreRequest();
        request.HasExpectedSnapshot = false;

        Assert.False(IsValid(request));
    }
}
