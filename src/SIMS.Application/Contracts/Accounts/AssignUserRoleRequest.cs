
using System.ComponentModel.DataAnnotations;

namespace SIMS.Application.Contracts.Accounts;

public sealed class AssignUserRoleRequest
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
    // 2. Role ID
    // ==========================================

    [Range(
        1,
        int.MaxValue,
        ErrorMessage = "Please select a valid role.")]
    public int RoleId { get; set; }
}
