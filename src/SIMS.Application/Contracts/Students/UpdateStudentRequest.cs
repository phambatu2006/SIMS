
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Students;

public sealed class UpdateStudentRequest
{
    // ==========================================
    // 1. Student Identification
    // ==========================================

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Invalid student ID.")]
    public int StudentId { get; set; }

    [Required(ErrorMessage = "Student code is required.")]
    [StringLength(
        32,
        ErrorMessage = "Student code cannot exceed 32 characters.")]
    public string StudentCode { get; set; } = string.Empty;

    // ==========================================
    // 2. Personal Information
    // ==========================================

    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(
        150,
        ErrorMessage = "Full name cannot exceed 150 characters.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Invalid email address.")]
    [StringLength(
        255,
        ErrorMessage = "Email cannot exceed 255 characters.")]
    public string Email { get; set; } = string.Empty;

    [StringLength(
        25,
        ErrorMessage = "Phone cannot exceed 25 characters.")]
    public string? Phone { get; set; }

    // ==========================================
    // 3. Academic Information
    // ==========================================

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Please select a valid class.")]
    public int ClassId { get; set; }

    // ==========================================
    // 4. Student Status
    // ==========================================

    [Required(ErrorMessage = "Status is required.")]
    [StringLength(
        24,
        ErrorMessage = "Status cannot exceed 24 characters.")]
    [RegularExpression(
        "^(Active|Inactive|Suspended|Graduated)$",
        ErrorMessage =
            "Status must be Active, Inactive, Suspended or Graduated.")]
    public string Status { get; set; } = string.Empty;
}
