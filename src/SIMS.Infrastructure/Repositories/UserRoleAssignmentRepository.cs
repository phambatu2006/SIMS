
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.Security;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class UserRoleAssignmentRepository
    : IUserRoleAssignmentRepository
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public UserRoleAssignmentRepository(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 3. Get All Roles
    // ==========================================

    public async Task<IReadOnlyList<Role>> GetAllRolesAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Roles
            .AsNoTracking()
            .OrderBy(role => role.RoleName)
            .ThenBy(role => role.RoleId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 4. Check Role Exists
    // ==========================================

    public async Task<bool> RoleExistsAsync(
        int roleId,
        CancellationToken cancellationToken = default)
    {
        if (roleId <= 0)
        {
            return false;
        }

        return await _context.Roles
            .AsNoTracking()
            .AnyAsync(
                role => role.RoleId == roleId,
                cancellationToken);
    }

    // ==========================================
    // 5. Check Active Role Assignment
    // ==========================================

    public async Task<bool> HasActiveRoleAsync(
        int userId,
        int roleId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || roleId <= 0)
        {
            return false;
        }

        return await _context.UserRoleAssignments
            .AsNoTracking()
            .AnyAsync(
                assignment =>
                    assignment.UserId == userId &&
                    assignment.RoleId == roleId &&
                    assignment.Status == "Active",
                cancellationToken);
    }

    // ==========================================
    // 6. Get Active Assignments By User
    // ==========================================

    public async Task<IReadOnlyList<UserRoleAssignment>>
        GetActiveAssignmentsByUserIdAsync(
            int userId,
            CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            return Array.Empty<UserRoleAssignment>();
        }

        return await _context.UserRoleAssignments
            .AsNoTracking()
            .Where(assignment =>
                assignment.UserId == userId &&
                assignment.Status == "Active")
            .OrderBy(assignment => assignment.RoleId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 7. Add Role Assignment
    // ==========================================

    public async Task AddAsync(
        UserRoleAssignment assignment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assignment);

        await _context.UserRoleAssignments
            .AddAsync(
                assignment,
                cancellationToken);
    }
}
