
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Students;

using Xunit;

namespace SIMS.Tests;

public sealed class UpdateStudentRequestValidationTests
{
    // ==========================================
    // 1. Valid Request
    // ==========================================

    [Fact]
    public void ValidRequest_ShouldPassValidation()
    {
        var request = CreateValidRequest();

        var errors = Validate(request);

        Assert.Empty(errors);
    }

    // ==========================================
    // 2. Invalid Student ID
    // ==========================================

    [Fact]
    public void StudentId_Zero_ShouldFailValidation()
    {
        var request = CreateValidRequest();
        request.StudentId = 0;

        AssertInvalidProperty(request, nameof(request.StudentId));
    }

    // ==========================================
    // 3. Empty Student Code
    // ==========================================

    [Fact]
    public void StudentCode_Empty_ShouldFailValidation()
    {
        var request = CreateValidRequest();
        request.StudentCode = string.Empty;

        AssertInvalidProperty(request, nameof(request.StudentCode));
    }

    // ==========================================
    // 4. Empty Full Name
    // ==========================================

    [Fact]
    public void FullName_Empty_ShouldFailValidation()
    {
        var request = CreateValidRequest();
        request.FullName = string.Empty;

        AssertInvalidProperty(request, nameof(request.FullName));
    }

    // ==========================================
    // 5. Invalid Email
    // ==========================================

    [Fact]
    public void Email_InvalidFormat_ShouldFailValidation()
    {
        var request = CreateValidRequest();
        request.Email = "invalid-email";

        AssertInvalidProperty(request, nameof(request.Email));
    }

    // ==========================================
    // 6. Invalid Class
    // ==========================================

    [Fact]
    public void ClassId_Zero_ShouldFailValidation()
    {
        var request = CreateValidRequest();
        request.ClassId = 0;

        AssertInvalidProperty(request, nameof(request.ClassId));
    }

    // ==========================================
    // 7. Invalid Student Status
    // ==========================================

    [Theory]
    [InlineData("Pending")]
    [InlineData("Deleted")]
    [InlineData("Unknown")]
    [InlineData("")]
    public void InvalidStatus_ShouldFailValidation(
        string status)
    {
        var request = CreateValidRequest();
        request.Status = status;

        AssertInvalidProperty(request, nameof(request.Status));
    }

    // ==========================================
    // 8. Valid Student Status
    // ==========================================

    [Theory]
    [InlineData("Active")]
    [InlineData("Inactive")]
    [InlineData("Suspended")]
    [InlineData("Graduated")]
    public void ValidStatus_ShouldPassValidation(
        string status)
    {
        var request = CreateValidRequest();
        request.Status = status;

        var errors = Validate(request);

        Assert.Empty(errors);
    }

    // ==========================================
    // 9. Phone Length Validation
    // ==========================================

    [Fact]
    public void Phone_TooLong_ShouldFailValidation()
    {
        var request = CreateValidRequest();
        request.Phone = new string('1', 26);

        AssertInvalidProperty(request, nameof(request.Phone));
    }

    // ==========================================
    // 10. Optional Phone
    // ==========================================

    [Fact]
    public void Phone_Null_ShouldPassValidation()
    {
        var request = CreateValidRequest();
        request.Phone = null;

        var errors = Validate(request);

        Assert.Empty(errors);
    }

    // ==========================================
    // 11. Student Code Length
    // ==========================================

    [Fact]
    public void StudentCode_TooLong_ShouldFailValidation()
    {
        var request = CreateValidRequest();
        request.StudentCode = new string('S', 33);

        AssertInvalidProperty(
            request,
            nameof(request.StudentCode));
    }

    // ==========================================
    // 12. Test Data Factory
    // ==========================================

    private static UpdateStudentRequest CreateValidRequest()
    {
        return new UpdateStudentRequest
        {
            StudentId = 1,
            StudentCode = "SV26001",
            FullName = "Nguyen Van A",
            Email = "student@example.com",
            Phone = "0912345678",
            ClassId = 1,
            Status = "Active"
        };
    }

    // ==========================================
    // 13. Validation Helper
    // ==========================================

    private static List<ValidationResult> Validate(
        UpdateStudentRequest request)
    {
        var results = new List<ValidationResult>();

        var context = new ValidationContext(request);

        Validator.TryValidateObject(
            request,
            context,
            results,
            validateAllProperties: true);

        return results;
    }

    // ==========================================
    // 14. Assert Invalid Property
    // ==========================================

    private static void AssertInvalidProperty(
        UpdateStudentRequest request,
        string propertyName)
    {
        var errors = Validate(request);

        Assert.Contains(
            errors,
            error =>
                error.MemberNames.Contains(propertyName));
    }
}
