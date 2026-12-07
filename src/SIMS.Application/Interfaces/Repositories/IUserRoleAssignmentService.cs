
using SIMS.Application.Contracts.Accounts;
using SIMS.Domain.Security;

namespace SIMS.Application.Interfaces.Services;

public interface IUserRoleAssignmentService
{
    // ==========================================
    // 1. Get Available Roles
    // ==========================================

    Task<IReadOnlyList<Role>> GetAllRolesAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Assign Role To Account
    // ==========================================

    Task AssignRoleAsync(
        AssignUserRoleRequest request,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Get Assigned Roles By User
    // ==========================================

    Task<IReadOnlyList<AssignedUserRoleDto>>
        GetActiveRolesByUserIdAsync(
            int userId,
            CancellationToken cancellationToken = default);
}
