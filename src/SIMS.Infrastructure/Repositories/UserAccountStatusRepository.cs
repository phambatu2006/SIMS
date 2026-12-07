
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.IdentityAcademic;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class UserAccountStatusRepository
    : IUserAccountStatusRepository
{
    private readonly SIMSDbContext _context;

    public UserAccountStatusRepository(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 1. Get Tracked Account
    // ==========================================

    public async Task<UserAccount?> GetTrackedByIdAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            return null;
        }

        return await _context.UserAccounts
            .FirstOrDefaultAsync(
                account => account.UserId == userId,
                cancellationToken);
    }

    // ==========================================
    // 2. Check Active Administrator
    // ==========================================

    public async Task<bool> IsActiveAdministratorAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            return false;
        }

        return await _context.UserAccounts
            .AsNoTracking()
            .AnyAsync(
                account =>
                    account.UserId == userId &&
                    account.Status == "Active" &&
                    !account.IsLocked &&
                    _context.UserRoleAssignments
                        .Any(assignment =>
                            assignment.UserId == account.UserId &&
                            assignment.Status == "Active" &&
                            _context.Roles.Any(role =>
                                role.RoleId == assignment.RoleId &&
                                role.RoleName == "Administrator")),
                cancellationToken);
    }

    // ==========================================
    // 3. Count Active Administrators
    // ==========================================

    public async Task<int> CountActiveAdministratorsAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.UserAccounts
            .AsNoTracking()
            .Where(account =>
                account.Status == "Active" &&
                !account.IsLocked)
            .Where(account =>
                _context.UserRoleAssignments.Any(
                    assignment =>
                        assignment.UserId == account.UserId &&
                        assignment.Status == "Active" &&
                        _context.Roles.Any(role =>
                            role.RoleId == assignment.RoleId &&
                            role.RoleName == "Administrator")))
            .CountAsync(cancellationToken);
    }
}
