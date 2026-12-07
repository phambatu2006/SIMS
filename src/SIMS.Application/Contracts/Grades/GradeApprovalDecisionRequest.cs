
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Grades;

public sealed class GradeApprovalDecisionRequest
{
    // ==========================================
    // 1. GradeSheet Identifier
    // ==========================================

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Invalid GradeSheetId.")]
    public int GradeSheetId { get; set; }

    // ==========================================
    // 2. Approval Decision
    // ==========================================

    // Allowed values:
    // Approved
    // Returned
    //
    // Final validation is performed
    // by the Grade Service.

    [Required]
    [StringLength(24)]
    public string Decision { get; set; } =
        string.Empty;

    // ==========================================
    // 3. Reason
    // ==========================================

    // Required when returning a GradeSheet.
    // Optional when approving.
    //
    // Cross-field validation belongs
    // to the Service.

    [StringLength(600)]
    public string? Reason { get; set; }

    // ==========================================
    // 4. Concurrency Protection
    // ==========================================

    [Required]
    [MinLength(8)]
    [MaxLength(8)]
    public byte[] RowVersion { get; set; } =
        Array.Empty<byte>();
}
