
namespace SIMS.Application.Contracts.Grades;

public sealed class GradeChangeHistoryDto
{
    public long HistoryId { get; set; }

    public long GradeEntryId { get; set; }

    public int ChangedBy { get; set; }

    public decimal? OldScore { get; set; }

    public decimal NewScore { get; set; }

    public string Reason { get; set; } =
        string.Empty;

    public DateTime ChangedAt { get; set; }
}
