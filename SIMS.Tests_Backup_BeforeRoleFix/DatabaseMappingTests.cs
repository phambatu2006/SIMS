
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class DatabaseMappingTests
{
    [Fact]
    public async Task All24Entities_HaveValidTableMappings()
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
        // 3. Verify Database Connection
        // ==========================================

        Assert.True(
            await db.Database.CanConnectAsync());

        // ==========================================
        // 4. Verify All 24 Entity Mappings
        // ==========================================

        var expectedTables = new[]
        {
            "Faculty",
            "Major",
            "AdministrativeClass",
            "Student",
            "Lecturer",
            "UserAccount",

            "Course",
            "Semester",
            "RegistrationPeriod",
            "CourseSection",
            "ClassSchedule",
            "Enrollment",

            "GradeComponent",
            "GradeSheet",
            "GradeEntry",
            "ApprovalRecord",
            "GradeChangeHistory",

            "Role",
            "Permission",
            "RolePermission",
            "UserRoleAssignment",
            "UserScopeAssignment",
            "AuditLog",

            "Notification"
        };

        var entityTypes = db.Model.GetEntityTypes()
            .Where(e => e.GetTableName() != null)
            .ToList();

        Assert.Equal(24, entityTypes.Count);

        var mappedTables = entityTypes
            .Select(e => e.GetTableName()!)
            .ToArray();

        Assert.Equal(
            24,
            mappedTables.Distinct().Count());

        foreach (var table in expectedTables)
        {
            Assert.Contains(table, mappedTables);
        }

        // ==========================================
        // 5. Verify Schema and Primary Keys
        // ==========================================

        foreach (var entity in entityTypes)
        {
            Assert.Equal("dbo", entity.GetSchema());

            var primaryKey = entity.FindPrimaryKey();

            Assert.NotNull(primaryKey);
        }

        // ==========================================
        // 6. Verify RolePermission Composite Key
        // ==========================================

        var rolePermission = entityTypes.Single(
            e => e.GetTableName() == "RolePermission");

        var compositeKey =
            rolePermission.FindPrimaryKey();

        Assert.NotNull(compositeKey);

        Assert.Equal(
            new[] { "RoleId", "PermissionId" },
            compositeKey!.Properties
                .Select(p => p.Name)
                .ToArray());
    }
}
