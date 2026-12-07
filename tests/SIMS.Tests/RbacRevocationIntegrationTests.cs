
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.Security;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;
using SIMS.Web.Security;

using Xunit;

namespace SIMS.Tests;

public sealed class RbacRevocationIntegrationTests
{
    private const string TestUsername =
        "sims.integration.test";

    private const string Scheme =
        CookieAuthenticationDefaults.AuthenticationScheme;

    // ==========================================
    // IT01: Revoke Role Updates Permissions
    // And Authentication Cookie Claims
    // ==========================================

    [Fact]
    public async Task RevokedRole_RemovesPermissionsFromCookie()
    {
        await using var provider = CreateServiceProvider();

        await using var scope =
            provider.CreateAsyncScope();

        var services = scope.ServiceProvider;

        var db = services
            .GetRequiredService<SIMSDbContext>();

        var permissionRepository = services
            .GetRequiredService<IUserPermissionRepository>();

        var accountRepository = services
            .GetRequiredService<IUserAccountRepository>();

        // Step 1: Find the dedicated test account.
        var account = await db.UserAccounts
            .AsNoTracking()
            .SingleOrDefaultAsync(
                u => u.Username == TestUsername);

        Assert.NotNull(account);

        Assert.True(
            account.Status == "Active" &&
            !account.IsLocked,
            "The test account must be Active and Unlocked.");

        // NEW: The test account must have
        // a valid SecurityStamp.
        Assert.False(
            string.IsNullOrWhiteSpace(
                account.SecurityStamp),
            "The test account must have a SecurityStamp.");

        // Step 2: Require a clean account with
        // no active assignments.
        var hasActiveRole = await db.UserRoleAssignments
            .AsNoTracking()
            .AnyAsync(a =>
                a.UserId == account.UserId &&
                a.Status == "Active");

        Assert.False(
            hasActiveRole,
            "The dedicated test account must have " +
            "no Active roles before running this test.");

        // Step 3: Find a non-Administrator role
        // that actually grants permissions.
        var role = await db.Roles
            .AsNoTracking()
            .Where(r =>
                r.RoleName != "Administrator" &&
                db.RolePermissions.Any(rp =>
                    rp.RoleId == r.RoleId))
            .OrderBy(r =>
                r.RoleName == "Student" ? 0 : 1)
            .ThenBy(r => r.RoleId)
            .FirstOrDefaultAsync();

        Assert.NotNull(role);

        // Step 4: Start a database transaction.
        // All assignment changes are temporary.
        await using var transaction =
            await db.Database.BeginTransactionAsync();

        try
        {
            // Baseline: no active role permissions.
            var before = await permissionRepository
                .GetPermissionsByUserIdAsync(
                    account.UserId);

            Assert.Empty(before);

            // Step 5: Assign the selected role.
            var assignment = new UserRoleAssignment
            {
                UserId = account.UserId,
                RoleId = role.RoleId,
                Status = "Active",
                AssignedAt = DateTime.UtcNow
            };

            db.UserRoleAssignments.Add(assignment);

            await db.SaveChangesAsync();

            // Step 6: Verify permissions are granted.
            var grantedPermissions =
                await permissionRepository
                    .GetPermissionsByUserIdAsync(
                        account.UserId);

            Assert.NotEmpty(grantedPermissions);

            // Step 7: Create authenticated principal
            // containing permissions and SecurityStamp.
            var claims = new List<Claim>
            {
                new(
                    ClaimTypes.NameIdentifier,
                    account.UserId.ToString()),

                new(
                    ClaimTypes.Name,
                    account.Username),

                // NEW:
                // Use the real SecurityStamp stored
                // in SIMSDB for this test account.
                new(
                    "SecurityStamp",
                    account.SecurityStamp)
            };

            foreach (var code in grantedPermissions)
            {
                claims.Add(
                    new Claim("Permission", code));
            }

            var identity = new ClaimsIdentity(
                claims,
                Scheme);

            var principal = new ClaimsPrincipal(identity);

            // Step 8: Revoke the assignment.
            assignment.Status = "Revoked";

            await db.SaveChangesAsync();

            // Step 9: Query current permissions.
            var after = await permissionRepository
                .GetPermissionsByUserIdAsync(
                    account.UserId);

            Assert.Empty(after);

            // Step 10: Simulate Cookie validation
            // using the real repositories.
            var context = CreateCookieContext(
                services,
                principal);

            var events = new SimsCookieAuthenticationEvents(
                accountRepository,
                permissionRepository);

            await events.ValidatePrincipal(context);

            // Step 11: Verify old permissions
            // were removed from the principal.
            Assert.NotNull(context.Principal);

            Assert.Empty(
                context.Principal.FindAll("Permission"));

            // NEW:
            // SecurityStamp must still exist
            // after permissions are refreshed.
            Assert.Equal(
                account.SecurityStamp,
                context.Principal.FindFirst(
                    "SecurityStamp")?.Value);

            Assert.True(context.ShouldRenew);
        }
        finally
        {
            // Never persist the test role assignment.
            await transaction.RollbackAsync();
        }
    }

    // ==========================================
    // 2. Create Authentication Context
    // ==========================================

    private static CookieValidatePrincipalContext
        CreateCookieContext(
            IServiceProvider services,
            ClaimsPrincipal principal)
    {
        var httpContext = new DefaultHttpContext
        {
            RequestServices = services
        };

        httpContext.Request.Scheme = "https";
        httpContext.Request.Host =
            new HostString("localhost");

        var properties = new AuthenticationProperties
        {
            IssuedUtc = DateTimeOffset.UtcNow,
            ExpiresUtc =
                DateTimeOffset.UtcNow.AddMinutes(30)
        };

        var ticket = new AuthenticationTicket(
            principal,
            properties,
            Scheme);

        var authenticationScheme =
            new AuthenticationScheme(
                Scheme,
                Scheme,
                typeof(CookieAuthenticationHandler));

        return new CookieValidatePrincipalContext(
            httpContext,
            authenticationScheme,
            new CookieAuthenticationOptions(),
            ticket);
    }

    // ==========================================
    // 3. Create Service Provider
    // ==========================================

    private static ServiceProvider CreateServiceProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:SIMSConnection"] =
                        "Server=.\\SQLEXPRESS;" +
                        "Database=SIMSDB;" +
                        "Trusted_Connection=True;" +
                        "TrustServerCertificate=True;"
                })
            .Build();

        var services = new ServiceCollection();

        services.AddLogging();

        services.AddInfrastructure(configuration);

        services
            .AddAuthentication(Scheme)
            .AddCookie(Scheme);

        return services.BuildServiceProvider(
            validateScopes: true);
    }
}
