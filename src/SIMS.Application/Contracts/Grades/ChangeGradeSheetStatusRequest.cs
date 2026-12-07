
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Grades;

public sealed class ChangeGradeSheetStatusRequest
{
    [Range(1, int.MaxValue)]
    public int GradeSheetId { get; set; }

    [Required]
    public string Status { get; set; } =
        string.Empty;

    [Required]
    public byte[] RowVersion { get; set; } =
        Array.Empty<byte>();
}
