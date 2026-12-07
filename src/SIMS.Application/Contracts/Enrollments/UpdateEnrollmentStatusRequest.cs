
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Enrollments;

public sealed class UpdateEnrollmentStatusRequest
{
    // ==========================================
    // Enrollment ID
    // SQL: bigint
    // ==========================================

    [Range(
        1,
        long.MaxValue,
        ErrorMessage = "Invalid enrollment ID.")]
    public long EnrollmentId { get; set; }

    // ==========================================
    // Registration Status
    // ==========================================

    [Required(
        ErrorMessage = "Registration status is required.")]
    [StringLength(
        24,
        ErrorMessage =
            "Registration status cannot exceed 24 characters.")]
    public string RegistrationStatus { get; set; }
        = string.Empty;
}
