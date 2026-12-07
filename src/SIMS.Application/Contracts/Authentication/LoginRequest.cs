
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Authentication;

public sealed class LoginRequest
{
    // ==========================================
    // 1. Username
    // ==========================================

    [Required(ErrorMessage = "Username is required.")]
    public string Username { get; set; } = string.Empty;

    // ==========================================
    // 2. Password
    // ==========================================

    [Required(ErrorMessage = "Password is required.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
}
