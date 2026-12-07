
using System;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeUserRoleRepositoryIntegrationTests
{
    // ==========================================
    // 1. TEST DATABASE CONFIGURATION
    // ==========================================

    private const string TestDatabase =
        "SIMS_Concurrency_Test";

    // ==========================================
    // 2. CREATE DATABASE OPTIONS
    // ==========================================

    private static DbContextOptions<SIMSDbContext>
        CreateOptions()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "SIMS_CONCURRENCY_TEST_CONNECTION");

        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            "Missing SIMS_CONCURRENCY_TEST_CONNECTION.");

        var builder =
            new SqlConnectionStringBuilder(
                connectionString!);

        Assert.True(
            string.Equals(
                builder.InitialCatalog,
                TestDatabase,
                StringComparison.OrdinalIgnoreCase),
            "Only SIMS_Concurrency_Test is permitted.");

        return new DbContextOptionsBuilder<SIMSDbContext>()
            .UseSqlServer(connectionString)
            .Options;
    }

    // ==========================================
    // 3. VERIFY ACTUAL DATABASE
    // ==========================================

    private static async Task VerifyDatabaseAsync(
        SIMSDbContext context)
    {
        var databaseName =
            await context.Database
                .SqlQueryRaw<string>(
                    """
                    SELECT CAST(
                        DB_NAME() AS nvarchar(128)
                    ) AS Value
                    """)
                .SingleAsync();

        Assert.Equal(
            TestDatabase,
            databaseName);
    }

    // ==========================================
    // TC01: INVALID USER IDS
    // ==========================================

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public async Task InvalidUserId_ReturnsEmpty(
        int userId)
    {
        var options = CreateOptions();

        await using var context =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(context);

        var repository =
            new GradeUserRoleRepository(context);

        var roles =
            await repository.GetActiveRoleNamesAsync(
                userId);

        Assert.Empty(roles);
    }

    // ==========================================
    // TC02: NONEXISTENT USER
    // ==========================================

    [Fact]
    public async Task NonexistentUser_ReturnsEmpty()
    {
        var options = CreateOptions();

        await using var context =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(context);

        var nonexistentId = int.MaxValue;

        var userExists =
            await context.UserAccounts
                .AsNoTracking()
                .AnyAsync(x =>
                    x.UserId == nonexistentId);

        Assert.False(
            userExists,
            "Test identifier unexpectedly exists.");

        var repository =
            new GradeUserRoleRepository(context);

        var roles =
            await repository.GetActiveRoleNamesAsync(
                nonexistentId);

        Assert.Empty(roles);
    }

    // ==========================================
    // TC03: ACTIVE ROLES MATCH DATABASE
    // ==========================================

    [Fact]
    public async Task ActiveRoles_MatchDatabaseAssignments()
    {
        var options = CreateOptions();

        await using var context =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(context);

        // Read current users from the
        // isolated SQL test database.

        var userIds =
            await context.UserAccounts
                .AsNoTracking()
                .Select(x => x.UserId)
                .ToListAsync();

        Assert.NotEmpty(
            userIds);

        var repository =
            new GradeUserRoleRepository(context);

        foreach (var userId in userIds)
        {
            // Independently build the expected
            // role list using the existing
            // RBAC tables.

            var expectedRoles =
                await (
                    from assignment
                        in context.UserRoleAssignments
                            .AsNoTracking()

                    join role
                        in context.Roles
                            .AsNoTracking()

                        on assignment.RoleId
                        equals role.RoleId

                    where assignment.UserId == userId
                        && assignment.Status == "Active"

                    select role.RoleName
                )
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync();

            var expected =
                expectedRoles
                    .Where(x =>
                        !string.IsNullOrWhiteSpace(x))
                    .ToArray();

            var actual =
                await repository
                    .GetActiveRoleNamesAsync(
                        userId);

            Assert.Equal(
                expected,
                actual);

            Console.WriteLine(
                $"PASS: UserId={userId}, " +
                $"ActiveRoles={actual.Count}");
        }
    }

    // ==========================================
    // TC04: RESULT QUALITY
    // ==========================================

    [Fact]
    public async Task ReturnedRoles_AreUniqueAndNotBlank()
    {
        var options = CreateOptions();

        await using var context =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(context);

        var repository =
            new GradeUserRoleRepository(context);

        var userIds =
            await context.UserAccounts
                .AsNoTracking()
                .Select(x => x.UserId)
                .ToListAsync();

        Assert.NotEmpty(userIds);

        foreach (var userId in userIds)
        {
            var roles =
                await repository
                    .GetActiveRoleNamesAsync(
                        userId);

            // Reject duplicate role names.

            Assert.Equal(
                roles.Count,
                roles.Distinct(
                    StringComparer.Ordinal).Count());

            // Reject null, empty or whitespace.

            Assert.All(
                roles,
                role =>
                {
                    Assert.False(
                        string.IsNullOrWhiteSpace(
                            role));
                });

            // Repository sorts role names.

            var sortedRoles =
                roles.OrderBy(x => x).ToArray();

            Assert.Equal(
                sortedRoles,
                roles);
        }
    }
}
