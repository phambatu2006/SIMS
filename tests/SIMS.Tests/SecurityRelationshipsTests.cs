
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class SecurityRelationshipsTests
{
    [Fact]
    public async Task SecurityEntities_HaveValidRelationships()
    {
        // ==========================================
        // 1. Database Configuration
        // ==========================================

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

        // ==========================================
        // 2. Dependency Injection
        // ==========================================

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddInfrastructure(configuration);

        await using var provider =
            services.BuildServiceProvider();

        await using var scope =
            provider.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        // ==========================================
        // 3. RolePermission -> Role
        // ==========================================

        var invalidRolePermissions = await db.RolePermissions
            .AsNoTracking()
            .CountAsync(rp => !db.Roles
                .Any(r => r.RoleId == rp.RoleId));

        // ==========================================
        // 4. RolePermission -> Permission
        // ==========================================

        var invalidPermissions = await db.RolePermissions
            .AsNoTracking()
            .CountAsync(rp => !db.Permissions
                .Any(p => p.PermissionId == rp.PermissionId));

        // ==========================================
        // 5. UserRoleAssignment -> UserAccount
        // ==========================================

        var invalidUserRoles = await db.UserRoleAssignments
            .AsNoTracking()
            .CountAsync(a => !db.UserAccounts
                .Any(u => u.UserId == a.UserId));

        // ==========================================
        // 6. UserRoleAssignment -> Role
        // ==========================================

        var invalidAssignedRoles = await db.UserRoleAssignments
            .AsNoTracking()
            .CountAsync(a => !db.Roles
                .Any(r => r.RoleId == a.RoleId));

        // ==========================================
        // 7. UserScopeAssignment -> UserAccount
        // ==========================================

        var invalidUserScopes = await db.UserScopeAssignments
            .AsNoTracking()
            .CountAsync(s => !db.UserAccounts
                .Any(u => u.UserId == s.UserId));

        // ==========================================
        // 8. AuditLog -> UserAccount
        // NULL UserId is allowed.
        // ==========================================

        var invalidAuditUsers = await db.AuditLogs
            .AsNoTracking()
            .CountAsync(a =>
                a.UserId.HasValue &&
                !db.UserAccounts.Any(
                    u => u.UserId == a.UserId));

        // ==========================================
        // 9. Assertions
        // ==========================================

        Assert.Equal(0, invalidRolePermissions);
        Assert.Equal(0, invalidPermissions);
        Assert.Equal(0, invalidUserRoles);
        Assert.Equal(0, invalidAssignedRoles);
        Assert.Equal(0, invalidUserScopes);
        Assert.Equal(0, invalidAuditUsers);
    }
}
