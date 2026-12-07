
using SIMS.Domain.Security;

namespace SIMS.Application.Interfaces.Repositories;

public interface IRoleRevocationRepository
{
    // ==========================================
    // 1. Get Active Role Assignment
    // ==========================================

    Task<UserRoleAssignment?>
        GetActiveAssignmentAsync(
            long assignmentId,
            int userId,
            CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Find Administrator Role
    // ==========================================

    Task<int?> GetAdministratorRoleIdAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Count Active Administrators
    // ==========================================

    Task<int> CountActiveAdministratorsAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Mark Assignment Inactive
    // ==========================================

    void MarkInactive(
        UserRoleAssignment assignment);
}
