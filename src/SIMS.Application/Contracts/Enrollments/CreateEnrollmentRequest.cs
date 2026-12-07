
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Enrollments;

public sealed class CreateEnrollmentRequest
{
    // ==========================================
    // Student Selection
    // ==========================================

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Please select a valid student.")]
    public int StudentId { get; set; }

    // ==========================================
    // Course Section Selection
    // ==========================================

    [Range(
        1,
        int.MaxValue,
        ErrorMessage =
            "Please select a valid course section.")]
    public int SectionId { get; set; }
}
