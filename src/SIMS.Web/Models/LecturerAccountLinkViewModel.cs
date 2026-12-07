
using System.ComponentModel.DataAnnotations;
using SIMS.Application.Contracts.Accounts;

namespace SIMS.Web.Models;

public sealed class LecturerAccountLinkViewModel
{
    public int UserId { get; set; }

    public string Username { get; set; } = string.Empty;

    [Range(1, int.MaxValue,
        ErrorMessage = "Please select a lecturer.")]
    public int LecturerId { get; set; }

    public IReadOnlyList<AvailableLecturerProfileDto>
        AvailableLecturers
    { get; set; } =
            Array.Empty<AvailableLecturerProfileDto>();
}
