
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Students;

public sealed class StudentSearchRequest
{
    // ==========================================
    // 1. Search Keyword
    // ==========================================

    // Search by StudentCode, FullName or Email.
    // Null or empty means no keyword filter.

    [StringLength(
        150,
        ErrorMessage =
            "Search keyword cannot exceed 150 characters.")]
    public string? Keyword { get; set; }

    // ==========================================
    // 2. Administrative Class Filter
    // ==========================================

    // Null means all administrative classes.

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Invalid administrative class.")]
    public int? ClassId { get; set; }

    // ==========================================
    // 3. Student Status Filter
    // ==========================================

    // Null or empty means all statuses.

    [RegularExpression(
        "^(Active|Inactive|Suspended|Graduated)$",
        ErrorMessage = "Invalid student status.")]
    public string? Status { get; set; }
}
