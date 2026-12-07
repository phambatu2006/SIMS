
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Accounts;

public sealed class LinkLecturerProfileRequest
{
    [Range(1, int.MaxValue)]
    public int UserId { get; set; }

    [Range(1, int.MaxValue,
        ErrorMessage = "Please select a lecturer.")]
    public int LecturerId { get; set; }
}

public sealed class AvailableLecturerProfileDto
{
    public int LecturerId { get; set; }

    public string LecturerCode { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;
}
