
using System.Security.Claims;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

using SIMS.Application.Interfaces.Repositories;

namespace SIMS.Web.Security;

public sealed class SimsCookieAuthenticationEvents
    : CookieAuthenticationEvents
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IUserAccountRepository
        _userAccountRepository;

    private readonly IUserPermissionRepository
        _userPermissionRepository;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public SimsCookieAuthenticationEvents(
        IUserAccountRepository userAccountRepository,
        IUserPermissionRepository userPermissionRepository)
    {
        _userAccountRepository = userAccountRepository
            ?? throw new ArgumentNullException(
                nameof(userAccountRepository));

        _userPermissionRepository = userPermissionRepository
            ?? throw new ArgumentNullException(
                nameof(userPermissionRepository));
    }

    // ==========================================
    // 3. Validate Authentication Cookie
    // ==========================================

    public override async Task ValidatePrincipal(
        CookieValidatePrincipalContext context)
    {
        // Step 1: Get principal.
        var principal = context.Principal;

        if (principal?.Identity?.IsAuthenticated != true)
        {
            await RejectCookieAsync(context);
            return;
        }

        // ======================================
        // Step 2: Validate User ID
        // ======================================

        var userIdClaim = principal.FindFirst(
            ClaimTypes.NameIdentifier);

        if (userIdClaim == null ||
            !int.TryParse(
                userIdClaim.Value,
                out var userId) ||
            userId <= 0)
        {
            await RejectCookieAsync(context);
            return;
        }

        // ======================================
        // Step 3: Validate SecurityStamp Claim
        // ======================================

        var stampClaims = principal
            .FindAll("SecurityStamp")
            .ToArray();

        // Exactly one SecurityStamp must exist.
        if (stampClaims.Length != 1 ||
            string.IsNullOrWhiteSpace(
                stampClaims[0].Value))
        {
            await RejectCookieAsync(context);
            return;
        }

        var cookieSecurityStamp =
            stampClaims[0].Value;

        // ======================================
        // Step 4: Read Current Account
        // ======================================

        var account = await _userAccountRepository
            .GetByIdAsync(
                userId,
                context.HttpContext.RequestAborted);

        // Reject deleted or locked accounts.
        if (account == null || account.IsLocked)
        {
            await RejectCookieAsync(context);
            return;
        }

        // ======================================
        // Step 5: Validate Account Status
        // ======================================

        if (!string.Equals(
                account.Status,
                "Active",
                StringComparison.OrdinalIgnoreCase))
        {
            await RejectCookieAsync(context);
            return;
        }

        // ======================================
        // Step 6: Compare SecurityStamp
        // ======================================

        if (string.IsNullOrWhiteSpace(
                account.SecurityStamp) ||
            !string.Equals(
                cookieSecurityStamp,
                account.SecurityStamp,
                StringComparison.Ordinal))
        {
            // Password may have been reset,
            // or the authentication session
            // may have been invalidated.
            await RejectCookieAsync(context);
            return;
        }

        // ======================================
        // Step 7: Read Current Permissions
        // ======================================

        var permissions = await _userPermissionRepository
            .GetPermissionsByUserIdAsync(
                account.UserId,
                context.HttpContext.RequestAborted);

        var currentPermissions = permissions
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToArray();

        // ======================================
        // Step 8: Read Cookie Permissions
        // ======================================

        var cookiePermissions = principal
            .FindAll("Permission")
            .Select(claim => claim.Value)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToArray();

        // ======================================
        // Step 9: Detect Changes
        // ======================================

        var usernameChanged = !string.Equals(
            principal.Identity?.Name,
            account.Username,
            StringComparison.Ordinal);

        var permissionsChanged =
            !currentPermissions.SequenceEqual(
                cookiePermissions,
                StringComparer.Ordinal);

        // No change: keep the existing principal.
        if (!usernameChanged && !permissionsChanged)
        {
            return;
        }

        // ======================================
        // 4. Rebuild Authentication Claims
        // ======================================

        var claims = new List<Claim>
        {
            new Claim(
                ClaimTypes.NameIdentifier,
                account.UserId.ToString()),

            new Claim(
                ClaimTypes.Name,
                account.Username),

            // IMPORTANT:
            // Preserve the valid SecurityStamp
            // when rebuilding the identity.
            new Claim(
                "SecurityStamp",
                account.SecurityStamp)
        };

        foreach (var permission in currentPermissions)
        {
            claims.Add(
                new Claim(
                    "Permission",
                    permission));
        }

        // ======================================
        // 5. Replace Authentication Principal
        // ======================================

        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme);

        var updatedPrincipal =
            new ClaimsPrincipal(identity);

        context.ReplacePrincipal(updatedPrincipal);

        // Renew cookie with updated claims.
        context.ShouldRenew = true;
    }

    // ==========================================
    // 6. Reject Invalid Cookie
    // ==========================================

    private static async Task RejectCookieAsync(
        CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();

        await context.HttpContext.SignOutAsync(
            CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
