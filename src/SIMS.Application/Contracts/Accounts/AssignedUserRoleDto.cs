
namespace SIMS.Application.Contracts.Accounts;

public sealed class AssignedUserRoleDto
{
    public long AssignmentId { get; set; }

    public int RoleId { get; set; }

    public string RoleName { get; set; } = string.Empty;

    public DateTime AssignedAt { get; set; }

    public string Status { get; set; } = string.Empty;
}
