
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Accounts;

public sealed class EditUserAccountRequest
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
    // 2. Username
    // ==========================================

    [Required(
        ErrorMessage = "Username is required.")]
    [StringLength(
        100,
        ErrorMessage =
            "Username cannot exceed 100 characters.")]
    public string Username { get; set; } = string.Empty;
}
