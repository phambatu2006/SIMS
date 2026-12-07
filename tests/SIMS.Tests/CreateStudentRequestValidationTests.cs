
using System.ComponentModel.DataAnnotations;
using SIMS.Application.Contracts.Students;

namespace SIMS.Tests;

public sealed class CreateStudentRequestValidationTests
{
    // ==========================================
    // 1. Valid Request
    // ==========================================

    private static CreateStudentRequest CreateValidRequest()
    {
        return new CreateStudentRequest
        {
            StudentCode = "SV26009",
            FullName = "Nguyen Van A",
            Email = "student@example.com",
            Phone = "0912345678",
            ClassId = 1,
            Status = "Active"
        };
    }

    // ==========================================
    // 2. Validation Helper
    // ==========================================

    private static List<ValidationResult> Validate(
        CreateStudentRequest request)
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
    // 3. Valid Request
    // ==========================================

    [Fact]
    public void ValidRequest_PassesValidation()
    {
        var request = CreateValidRequest();

        var results = Validate(request);

        Assert.Empty(results);
    }

    // ==========================================
    // 4. Missing Student Code
    // ==========================================

    [Fact]
    public void MissingStudentCode_FailsValidation()
    {
        var request = CreateValidRequest();

        request.StudentCode = string.Empty;

        var results = Validate(request);

        Assert.Contains(
            results,
            result => result.MemberNames.Contains(
                nameof(CreateStudentRequest.StudentCode)));
    }

    // ==========================================
    // 5. Missing Full Name
    // ==========================================

    [Fact]
    public void MissingFullName_FailsValidation()
    {
        var request = CreateValidRequest();

        request.FullName = string.Empty;

        var results = Validate(request);

        Assert.Contains(
            results,
            result => result.MemberNames.Contains(
                nameof(CreateStudentRequest.FullName)));
    }

    // ==========================================
    // 6. Invalid Email
    // ==========================================

    [Fact]
    public void InvalidEmail_FailsValidation()
    {
        var request = CreateValidRequest();

        request.Email = "invalid-email";

        var results = Validate(request);

        Assert.Contains(
            results,
            result => result.MemberNames.Contains(
                nameof(CreateStudentRequest.Email)));
    }

    // ==========================================
    // 7. Invalid Class ID
    // ==========================================

    [Fact]
    public void InvalidClassId_FailsValidation()
    {
        var request = CreateValidRequest();

        request.ClassId = 0;

        var results = Validate(request);

        Assert.Contains(
            results,
            result => result.MemberNames.Contains(
                nameof(CreateStudentRequest.ClassId)));
    }

    // ==========================================
    // 8. Student Code Too Long
    // ==========================================

    [Fact]
    public void StudentCodeTooLong_FailsValidation()
    {
        var request = CreateValidRequest();

        request.StudentCode = new string('A', 33);

        var results = Validate(request);

        Assert.Contains(
            results,
            result => result.MemberNames.Contains(
                nameof(CreateStudentRequest.StudentCode)));
    }
}
