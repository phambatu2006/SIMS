
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.Security;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class RoleRevocationRepository
    : IRoleRevocationRepository
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public RoleRevocationRepository(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 3. Get Active Role Assignment
    // ==========================================

    public async Task<UserRoleAssignment?>
        GetActiveAssignmentAsync(
            long assignmentId,
            int userId,
            CancellationToken cancellationToken = default)
    {
        if (assignmentId <= 0 || userId <= 0)
        {
            return null;
        }

        // Tracking is required because the
        // assignment may be updated later.
        return await _context.UserRoleAssignments
            .FirstOrDefaultAsync(
                assignment =>
                    assignment.AssignmentId == assignmentId &&
                    assignment.UserId == userId &&
                    assignment.Status == "Active",
                cancellationToken);
    }

    // ==========================================
    // 4. Get Administrator Role ID
    // ==========================================

    public async Task<int?> GetAdministratorRoleIdAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Roles
            .AsNoTracking()
            .Where(role =>
                role.RoleName == "Administrator")
            .Select(role => (int?)role.RoleId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    // ==========================================
    // 5. Count Active Administrators
    // ==========================================

    public async Task<int> CountActiveAdministratorsAsync(
        CancellationToken cancellationToken = default)
    {
        var administratorRoleId =
            await GetAdministratorRoleIdAsync(
                cancellationToken);

        if (!administratorRoleId.HasValue)
        {
            return 0;
        }

        var administratorUserIds =
            from assignment in _context.UserRoleAssignments
            join account in _context.UserAccounts
                on assignment.UserId equals account.UserId
            where
                assignment.RoleId == administratorRoleId.Value &&
                assignment.Status == "Active" &&
                account.Status == "Active" &&
                !account.IsLocked
            select account.UserId;

        return await administratorUserIds
            .Distinct()
            .CountAsync(cancellationToken);
    }

    // ==========================================
    // 6. Mark Role Assignment Inactive
    // ==========================================

    public void MarkInactive(
        UserRoleAssignment assignment)
    {
        ArgumentNullException.ThrowIfNull(assignment);

        if (assignment.Status != "Active")
        {
            throw new InvalidOperationException(
                "Only active role assignments can be revoked.");
        }

        assignment.Status = "Revoked";
    }
}
