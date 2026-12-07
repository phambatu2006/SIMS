
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authentication.Cookies;

using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Repositories;

namespace SIMS.Web.Security;

public sealed class GradeAuthorizationContextFactory
{
    // ==========================================
    // 1. DEPENDENCIES
    // ==========================================

    private readonly IGradeUserRoleRepository
        _roleRepository;

    private readonly IUserPermissionRepository
        _permissionRepository;

    // ==========================================
    // 2. CONSTRUCTOR
    // ==========================================

    public GradeAuthorizationContextFactory(
        IGradeUserRoleRepository roleRepository,
        IUserPermissionRepository permissionRepository)
    {
        _roleRepository = roleRepository
            ?? throw new ArgumentNullException(
                nameof(roleRepository));

        _permissionRepository = permissionRepository
            ?? throw new ArgumentNullException(
                nameof(permissionRepository));
    }

    // ==========================================
    // 3. CREATE AUTHORIZATION CONTEXT
    // ==========================================

    // The principal must come from the
    // ASP.NET Core authenticated request.
    //
    // Never construct the principal from
    // user-supplied form or query values.

    public async Task<GradeAuthorizationContext>
        CreateAsync(
            ClaimsPrincipal? principal,
            CancellationToken cancellationToken = default)
    {
        // ======================================
        // STEP 1: VERIFY AUTHENTICATION
        // ======================================

        if (principal?.Identity?.IsAuthenticated != true)
        {
            return CreateDeniedContext();
        }

        // Only use an authenticated identity
        // created by the SIMS cookie scheme.

        var identity = principal.Identities
            .Where(x =>
                x.IsAuthenticated &&
                x.AuthenticationType ==
                    CookieAuthenticationDefaults
                        .AuthenticationScheme)
            .ToArray();

        if (identity.Length != 1)
        {
            return CreateDeniedContext();
        }

        // ======================================
        // STEP 2: EXTRACT USER ID
        // ======================================

        var userIdClaims = identity[0]
            .FindAll(ClaimTypes.NameIdentifier)
            .ToArray();

        // Avoid ambiguous user identities.

        if (userIdClaims.Length != 1)
        {
            return CreateDeniedContext();
        }

        if (!int.TryParse(
                userIdClaims[0].Value,
                out var userId) ||
            userId <= 0)
        {
            return CreateDeniedContext();
        }

        cancellationToken.ThrowIfCancellationRequested();

        // ======================================
        // STEP 3: READ ACTIVE ROLES
        // ======================================

        // Read current role assignments
        // from SIMS database.
        //
        // Do not trust a Role supplied by
        // an HTTP request or cached form field.

        var activeRoles =
            await _roleRepository
                .GetActiveRoleNamesAsync(
                    userId,
                    cancellationToken);

        // ======================================
        // STEP 4: READ EFFECTIVE PERMISSIONS
        // ======================================

        // Permissions come from the existing
        // SIMS RBAC repository.
        //
        // This avoids relying on claims
        // that may have changed since login.

        var permissions =
            await _permissionRepository
                .GetPermissionsByUserIdAsync(
                    userId,
                    cancellationToken);

        // ======================================
        // STEP 5: BUILD AUTHORIZATION CONTEXT
        // ======================================

        return new GradeAuthorizationContext(
            userId: userId,
            isAuthenticated: true,
            roles: activeRoles,
            permissions: permissions);
    }

    // ==========================================
    // 4. DENIED CONTEXT
    // ==========================================

    private static GradeAuthorizationContext
        CreateDeniedContext()
    {
        // Fail closed.
        //
        // Missing or invalid authentication
        // never receives roles or permissions.

        return new GradeAuthorizationContext(
            userId: 0,
            isAuthenticated: false,
            roles: Array.Empty<string>(),
            permissions: Array.Empty<string>());
    }
}
