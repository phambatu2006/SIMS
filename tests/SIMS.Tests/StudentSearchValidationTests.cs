
using System.ComponentModel.DataAnnotations;
using System.Reflection;

using Microsoft.AspNetCore.Authorization;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Students;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class StudentSearchValidationTests
{
    // ==========================================
    // 1. Validate Search Request
    // ==========================================

    private static bool IsValid(StudentSearchRequest request)
    {
        var results = new List<ValidationResult>();

        return Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);
    }

    // ==========================================
    // 2. Valid Search Conditions
    // ==========================================

    [Theory]
    [InlineData("ST001", null, null)]
    [InlineData("Nguyen", null, null)]
    [InlineData(null, 1, null)]
    [InlineData(null, null, "Active")]
    [InlineData("Nguyen", 1, "Active")]
    public void SearchRequest_ValidFilters_PassesValidation(
        string? keyword,
        int? classId,
        string? status)
    {
        var request = new StudentSearchRequest
        {
            Keyword = keyword,
            ClassId = classId,
            Status = status
        };

        Assert.True(IsValid(request));
    }

    // ==========================================
    // 3. Empty Search Is Valid
    // ==========================================

    [Fact]
    public void SearchRequest_NoFilters_PassesValidation()
    {
        var request = new StudentSearchRequest();

        Assert.True(IsValid(request));
    }

    // ==========================================
    // 4. Keyword Length Validation
    // ==========================================

    [Fact]
    public void SearchRequest_LongKeyword_FailsValidation()
    {
        var request = new StudentSearchRequest
        {
            Keyword = new string('A', 151)
        };

        Assert.False(IsValid(request));
    }

    // ==========================================
    // 5. Class ID Validation
    // ==========================================

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void SearchRequest_InvalidClassId_FailsValidation(
        int classId)
    {
        var request = new StudentSearchRequest
        {
            ClassId = classId
        };

        Assert.False(IsValid(request));
    }

    // ==========================================
    // 6. Status Validation
    // ==========================================

    [Theory]
    [InlineData("Unknown")]
    [InlineData("Deleted")]
    [InlineData("Pending")]
    public void SearchRequest_InvalidStatus_FailsValidation(
        string status)
    {
        var request = new StudentSearchRequest
        {
            Status = status
        };

        Assert.False(IsValid(request));
    }

    // ==========================================
    // 7. Search Requires Authorization
    // ==========================================

    [Fact]
    public void SearchAction_RequiresStudentReadPermission()
    {
        var method = typeof(StudentController)
            .GetMethod(
                "Search",
                new[]
                {
                    typeof(StudentSearchRequest),
                    typeof(CancellationToken)
                });

        Assert.NotNull(method);

        var authorization = method!
            .GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authorization);

        Assert.Equal(
            StudentPermissions.View,
            authorization!.Policy);
    }
}
