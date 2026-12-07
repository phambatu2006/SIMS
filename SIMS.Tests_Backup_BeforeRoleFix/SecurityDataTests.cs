
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class SecurityDataTests
{
    [Fact]
    public async Task SecurityEntities_CanReadDatabase()
    {
        // 1. Cấu hình kết nối SQL Server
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

        // 2. Đăng ký Dependency Injection
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddInfrastructure(configuration);

        await using var provider =
            services.BuildServiceProvider();

        await using var scope =
            provider.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        // 3. Đọc dữ liệu từ 6 bảng Security
        var roleCount = await db.Roles
            .AsNoTracking()
            .CountAsync();

        var permissionCount = await db.Permissions
            .AsNoTracking()
            .CountAsync();

        var rolePermissionCount = await db.RolePermissions
            .AsNoTracking()
            .CountAsync();

        var userRoleCount = await db.UserRoleAssignments
            .AsNoTracking()
            .CountAsync();

        var userScopeCount = await db.UserScopeAssignments
            .AsNoTracking()
            .CountAsync();

        var auditCount = await db.AuditLogs
            .AsNoTracking()
            .CountAsync();

        // 4. Kiểm tra dữ liệu vai trò và quyền
        Assert.True(roleCount > 0);
        Assert.True(permissionCount > 0);

        // 5. Kiểm tra các bảng liên kết và lịch sử
        // Có thể đang trống trong dữ liệu mẫu.
        Assert.True(rolePermissionCount >= 0);
        Assert.True(userRoleCount >= 0);
        Assert.True(userScopeCount >= 0);
        Assert.True(auditCount >= 0);

        // 6. Kiểm tra RolePermission có composite key
        var rolePermissionEntity = db.Model.FindEntityType(
            typeof(SIMS.Domain.Security.RolePermission));

        Assert.NotNull(rolePermissionEntity);

        var primaryKey = rolePermissionEntity!.FindPrimaryKey();

        Assert.NotNull(primaryKey);
        Assert.Equal(2, primaryKey!.Properties.Count);

        Assert.Contains(
            primaryKey.Properties,
            p => p.Name == "RoleId");

        Assert.Contains(
            primaryKey.Properties,
            p => p.Name == "PermissionId");
    }
}
