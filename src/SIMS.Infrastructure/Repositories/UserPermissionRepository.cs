
using Microsoft.EntityFrameworkCore;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class UserPermissionRepository
    : IUserPermissionRepository
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public UserPermissionRepository(SIMSDbContext context)
    {
        _context = context;
    }

    // ==========================================
    // 3. Get Permissions By User ID
    // ==========================================

    public async Task<IReadOnlyList<string>>
        GetPermissionsByUserIdAsync(
            int userId,
            CancellationToken cancellationToken = default)
    {
        // Reject invalid user IDs.
        if (userId <= 0)
        {
            return Array.Empty<string>();
        }

        // Get permission codes assigned through
        // active user-role assignments.
        var permissions = await (
            from assignment in
                _context.UserRoleAssignments.AsNoTracking()

            join rolePermission in
                _context.RolePermissions.AsNoTracking()
                on assignment.RoleId equals rolePermission.RoleId

            join permission in
                _context.Permissions.AsNoTracking()
                on rolePermission.PermissionId
                equals permission.PermissionId

            where assignment.UserId == userId
                  && assignment.Status == "Active"

            select permission.PermissionCode
        )
        .Distinct()
        .OrderBy(code => code)
        .ToListAsync(cancellationToken);

        return permissions;
    }
}
