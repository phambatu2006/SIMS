
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Accounts;

public sealed class CreateUserAccountRequest
{
    // ==========================================
    // 1. Username
    // ==========================================

    [Required(ErrorMessage = "Username is required.")]
    [StringLength(
        100,
        ErrorMessage = "Username cannot exceed 100 characters.")]
    public string Username { get; set; } = string.Empty;

    // ==========================================
    // 2. Password
    // ==========================================

    [Required(ErrorMessage = "Password is required.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    // ==========================================
    // 3. Confirm Password
    // ==========================================

    [Required(
        ErrorMessage = "Confirm password is required.")]
    [DataType(DataType.Password)]
    [Compare(
        nameof(Password),
        ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    // ==========================================
    // 4. Account Status
    // ==========================================

    [Required(
        ErrorMessage = "Account status is required.")]
    [StringLength(
        24,
        ErrorMessage = "Status cannot exceed 24 characters.")]
    public string Status { get; set; } = "Active";

    // ==========================================
    // 5. Linked Student Profile
    // ==========================================

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Invalid student ID.")]
    public int? StudentId { get; set; }

    // ==========================================
    // 6. Linked Lecturer Profile
    // ==========================================

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Invalid lecturer ID.")]
    public int? LecturerId { get; set; }
}
