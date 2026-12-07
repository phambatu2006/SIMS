
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Accounts;

public sealed class ResetUserAccountPasswordRequest
{
    // ==========================================
    // 1. User Account ID
    // ==========================================

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Invalid User ID.")]
    public int UserId { get; set; }

    // ==========================================
    // 2. New Password
    // ==========================================

    [Required(
        ErrorMessage = "New password is required.")]
    [StringLength(
        128,
        MinimumLength = 8,
        ErrorMessage =
            "Password must contain between 8 and 128 characters.")]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } =
        string.Empty;

    // ==========================================
    // 3. Confirm Password
    // ==========================================

    [Required(
        ErrorMessage = "Please confirm the new password.")]
    [Compare(
        nameof(NewPassword),
        ErrorMessage = "Passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } =
        string.Empty;
}
