
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class GradeUserRoleRepository
    : IGradeUserRoleRepository
{
    // ==========================================
    // 1. DEPENDENCY
    // ==========================================

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. CONSTRUCTOR
    // ==========================================

    public GradeUserRoleRepository(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 3. GET ACTIVE ROLES BY USER ID
    // ==========================================

    public async Task<IReadOnlyList<string>>
        GetActiveRoleNamesAsync(
            int userId,
            CancellationToken cancellationToken = default)
    {
        // Reject invalid identifiers.

        if (userId <= 0)
        {
            return Array.Empty<string>();
        }

        // Read only actual active role
        // assignments stored in SIMSDB.
        //
        // Uses the existing relationships:
        //
        // UserRoleAssignment.UserId
        // UserRoleAssignment.RoleId
        // Role.RoleId
        // Role.RoleName
        //
        // No user-supplied role is trusted.

        var roleNames =
            await (
                from assignment
                    in _context.UserRoleAssignments
                        .AsNoTracking()

                join role
                    in _context.Roles
                        .AsNoTracking()

                    on assignment.RoleId
                    equals role.RoleId

                where assignment.UserId == userId
                    && assignment.Status == "Active"

                select role.RoleName
            )
            .Distinct()
            .OrderBy(roleName => roleName)
            .ToListAsync(cancellationToken);

        // Remove blank role names defensively.
        // Unknown role names will be rejected
        // later by GradeRolePermissionRules.

        return roleNames
            .Where(roleName =>
                !string.IsNullOrWhiteSpace(roleName))
            .ToList();
    }
}
