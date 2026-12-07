
namespace SIMS.Domain.Grading;

public class GradeSheet
{
    public int GradeSheetId { get; set; }

    public int SectionId { get; set; }

    public string Status { get; set; } = string.Empty;

    public DateTime? SubmittedAt { get; set; }

    public DateTime? ApprovedAt { get; set; }

    public DateTime? PublishedAt { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
