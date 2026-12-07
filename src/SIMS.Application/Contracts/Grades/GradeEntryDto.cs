
namespace SIMS.Application.Contracts.Grades;

public sealed class GradeEntryDto
{
    public long GradeEntryId { get; set; }

    public int GradeSheetId { get; set; }

    public long EnrollmentId { get; set; }

    public int ComponentId { get; set; }

    public GradeEntryDisplay? Display { get; set; }

    public decimal? Score { get; set; }

    public DateTime? UpdatedAt { get; set; }
}

public sealed record GradeEntryDisplay(long GradeEntryId, string StudentCode, string StudentName, string ComponentName);
