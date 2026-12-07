
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Grades;

public sealed class UpdateGradeEntryScoreRequest
{
    [Range(1, long.MaxValue)]
    public long GradeEntryId { get; set; }

    [Required]
    [Range(
        typeof(decimal),
        "0",
        "10",
        ErrorMessage = "Score must be between 0 and 10.")]
    public decimal? Score { get; set; }

    [Required]
    [StringLength(600, MinimumLength = 1)]
    public string Reason { get; set; } =
        string.Empty;

    // ==========================================
    // Optimistic concurrency snapshot
    // ==========================================

    // These values represent what the user saw
    // when opening the Edit Score screen.
    //
    // ExpectedScore = null is legitimate
    // when the score has not been entered.
    //
    // ExpectedUpdatedAt = null is legitimate
    // when the entry has never been updated.

    public decimal? ExpectedScore { get; set; }

    public DateTime? ExpectedUpdatedAt { get; set; }

    // Must be explicitly true for score updates.
    // Prevents clients from bypassing the
    // snapshot comparison by omitting the fields.

    [Range(
        typeof(bool),
        "true",
        "true",
        ErrorMessage =
            "The original grade snapshot is required.")]
    public bool HasExpectedSnapshot { get; set; }
}
