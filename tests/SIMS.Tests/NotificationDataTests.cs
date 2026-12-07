
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class NotificationDataTests
{
    [Fact]
    public async Task Notification_CanReadDatabase_AndHasValidUsers()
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
        // 3. Read Notification Data
        // ==========================================

        // Truy vấn sẽ thành công ngay cả khi bảng trống.
        var notificationCount = await db.Notifications
            .AsNoTracking()
            .CountAsync();

        Assert.True(notificationCount >= 0);

        // Truy vấn tất cả các cột được ánh xạ.
        var notifications = await db.Notifications
            .AsNoTracking()
            .Select(n => new
            {
                n.NotificationId,
                n.UserId,
                n.Title,
                n.Message,
                n.CreatedAt,
                n.IsRead
            })
            .ToListAsync();

        Assert.Equal(notificationCount, notifications.Count);

        // ==========================================
        // 4. Check Notification -> UserAccount
        // ==========================================

        var invalidNotificationUsers = await db.Notifications
            .AsNoTracking()
            .CountAsync(n => !db.UserAccounts
                .Any(u => u.UserId == n.UserId));

        Assert.Equal(0, invalidNotificationUsers);

        // ==========================================
        // 5. Check EF Core Relationship Metadata
        // ==========================================

        var entityType = db.Model.FindEntityType(
            typeof(SIMS.Domain.Notifications.Notification));

        Assert.NotNull(entityType);

        var foreignKey = entityType!
            .GetForeignKeys()
            .SingleOrDefault(fk =>
                fk.Properties.Any(p => p.Name == "UserId") &&
                fk.PrincipalEntityType.ClrType ==
                    typeof(SIMS.Domain.IdentityAcademic.UserAccount));

        Assert.NotNull(foreignKey);
        Assert.True(foreignKey!.IsRequired);
    }
}
