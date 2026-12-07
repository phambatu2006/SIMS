
namespace SIMS.Domain.Security;

public class UserRoleAssignment
{
    public long AssignmentId { get; set; }

    public int UserId { get; set; }

    public int RoleId { get; set; }

    public DateTime AssignedAt { get; set; }

    public string Status { get; set; } = string.Empty;
}
