
namespace SIMS.Application.Contracts.Authentication;

public sealed class AuthenticationResult
{
    // ==========================================
    // 1. Authentication Status
    // ==========================================

    public bool IsSuccess { get; set; }

    // ==========================================
    // 2. Authenticated User Information
    // ==========================================

    public int? UserId { get; set; }

    public string? Username { get; set; }

    // ==========================================
    // 3. User Permissions
    // ==========================================

    public IReadOnlyList<string> Permissions { get; set; }
        = Array.Empty<string>();

    // ==========================================
    // 4. Security Stamp
    // ==========================================

    // Used by Cookie Authentication to detect
    // sessions invalidated after password reset.
    // This value must never be exposed to the UI.
    public string? SecurityStamp { get; set; }

    // ==========================================
    // 5. Result Message
    // ==========================================

    public string Message { get; set; } = string.Empty;
}
