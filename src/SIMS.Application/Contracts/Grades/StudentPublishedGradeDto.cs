
namespace SIMS.Application.Contracts.Grades;

public sealed class StudentPublishedGradeDto
{
    public long GradeEntryId { get; set; }

    public int GradeSheetId { get; set; }

    public int SectionId { get; set; }

    public string SectionCode { get; set; } = string.Empty;

    public string ComponentName { get; set; } = string.Empty;

    public decimal Weight { get; set; }

    public decimal? Score { get; set; }

    public DateTime? PublishedAt { get; set; }
}
