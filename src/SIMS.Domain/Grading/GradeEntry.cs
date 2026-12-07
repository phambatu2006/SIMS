
namespace SIMS.Domain.Grading;

public class GradeEntry
{
    public long GradeEntryId { get; set; }

    public int GradeSheetId { get; set; }

    public long EnrollmentId { get; set; }

    public int ComponentId { get; set; }

    public decimal? Score { get; set; }

    public DateTime? UpdatedAt { get; set; }
}
