
namespace SIMS.Domain.Security;

public class UserScopeAssignment
{
    public long ScopeAssignmentId { get; set; }

    public int UserId { get; set; }

    public string ScopeType { get; set; } = string.Empty;

    public string ScopeReferenceId { get; set; } = string.Empty;

    public DateTime ValidFrom { get; set; }

    public DateTime? ValidTo { get; set; }
}
