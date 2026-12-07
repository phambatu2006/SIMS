
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Lecturers;

public sealed class UpdateLecturerRequest
{
    // ==========================================
    // 1. Lecturer Identification
    // ==========================================

    [Range(1, int.MaxValue)]
    public int LecturerId { get; set; }

    [Required]
    [StringLength(32)]
    public string LecturerCode { get; set; } = string.Empty;

    // ==========================================
    // 2. Personal Information
    // ==========================================

    [Required]
    [StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(255)]
    public string Email { get; set; } = string.Empty;

    // ==========================================
    // 3. Academic Information
    // ==========================================

    [Range(1, int.MaxValue)]
    public int FacultyId { get; set; }

    // ==========================================
    // 4. Status
    // ==========================================

    [Required]
    [StringLength(24)]
    public string Status { get; set; } = string.Empty;
}
