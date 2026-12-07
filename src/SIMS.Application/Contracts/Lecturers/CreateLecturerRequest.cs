
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Lecturers;

public sealed class CreateLecturerRequest
{
    // ==========================================
    // 1. Lecturer Identification
    // ==========================================

    [Required(ErrorMessage = "Lecturer code is required.")]
    [StringLength(32)]
    public string LecturerCode { get; set; } = string.Empty;

    // ==========================================
    // 2. Personal Information
    // ==========================================

    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress]
    [StringLength(255)]
    public string Email { get; set; } = string.Empty;

    // ==========================================
    // 3. Faculty
    // ==========================================

    [Range(1, int.MaxValue,
        ErrorMessage = "Please select a valid faculty.")]
    public int FacultyId { get; set; }

    // ==========================================
    // 4. Status
    // ==========================================

    [Required]
    [StringLength(24)]
    public string Status { get; set; } = "Active";
}
