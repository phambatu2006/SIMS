
using SIMS.Domain.Security;

namespace SIMS.Application.Interfaces.Repositories;

public interface IUserRoleAssignmentRepository
{
    // ==========================================
    // 1. Get All Roles
    // ==========================================

    Task<IReadOnlyList<Role>> GetAllRolesAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Check Role Exists
    // ==========================================

    Task<bool> RoleExistsAsync(
        int roleId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Check Active Role Assignment
    // ==========================================

    Task<bool> HasActiveRoleAsync(
        int userId,
        int roleId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Get Active Roles By User
    // ==========================================

    Task<IReadOnlyList<UserRoleAssignment>>
        GetActiveAssignmentsByUserIdAsync(
            int userId,
            CancellationToken cancellationToken = default);

    // ==========================================
    // 5. Add Role Assignment
    // ==========================================

    Task AddAsync(
        UserRoleAssignment assignment,
        CancellationToken cancellationToken = default);
}
