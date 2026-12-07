
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Accounts;

public sealed class LinkStudentProfileRequest
{
    [Range(1, int.MaxValue)]
    public int UserId { get; set; }

    [Range(1, int.MaxValue,
        ErrorMessage = "Please select a student.")]
    public int StudentId { get; set; }
}

public sealed class AvailableStudentProfileDto
{
    public int StudentId { get; set; }

    public string StudentCode { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;
}
