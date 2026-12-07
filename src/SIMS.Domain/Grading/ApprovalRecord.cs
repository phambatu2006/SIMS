
namespace SIMS.Domain.Grading;

public class ApprovalRecord
{
    public long ApprovalRecordId { get; set; }

    public int GradeSheetId { get; set; }

    public int DecidedBy { get; set; }

    public string Decision { get; set; } = string.Empty;

    public string? Reason { get; set; }

    public DateTime DecidedAt { get; set; }
}
