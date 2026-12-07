
namespace SIMS.Application.Contracts.Accounts;

public sealed class UserAccountDto
{
    // ==========================================
    // 1. Account Identity
    // ==========================================

    public int UserId { get; set; }

    public string Username { get; set; } = string.Empty;

    // ==========================================
    // 2. Account Status
    // ==========================================

    public bool IsLocked { get; set; }

    public string Status { get; set; } = string.Empty;

    // ==========================================
    // 3. Linked Academic Profiles
    // ==========================================

    public int? StudentId { get; set; }

    public int? LecturerId { get; set; }
}
