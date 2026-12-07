
namespace SIMS.Domain.IdentityAcademic;

public class UserAccount
{
    public int UserId { get; set; }

    public string Username { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    // Manual account lock controlled by Admin.
    public bool IsLocked { get; set; }

    public string Status { get; set; } = string.Empty;

    public int? StudentId { get; set; }

    public int? LecturerId { get; set; }

    // Invalidate old authentication sessions.
    public string SecurityStamp { get; set; } = string.Empty;

    // Automatic Account Lockout.
    public int FailedLoginAttempts { get; set; }

    public DateTime? LockoutEndUtc { get; set; }
}
