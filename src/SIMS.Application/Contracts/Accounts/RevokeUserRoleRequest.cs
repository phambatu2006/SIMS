
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Accounts;

public sealed class RevokeUserRoleRequest
{
    // ==========================================
    // 1. User Account ID
    // ==========================================

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Invalid user account ID.")]
    public int UserId { get; set; }

    // ==========================================
    // 2. Role Assignment ID
    // ==========================================

    [Range(
        1,
        long.MaxValue,
        ErrorMessage = "Invalid role assignment ID.")]
    public long AssignmentId { get; set; }
}
