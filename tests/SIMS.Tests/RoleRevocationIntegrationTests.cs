
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using SIMS.Application.Interfaces;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

using Xunit;

namespace SIMS.Tests;

public sealed class RoleRevocationIntegrationTests
{
    // ==========================================
    // IT01 - Transaction Rollback
    // ==========================================

    [Fact]
    public async Task RevocationTransaction_Error_RollsBackChanges()
    {
        await using var provider = CreateServiceProvider();

        await using var scope =
            provider.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        var transactionService = scope.ServiceProvider
            .GetRequiredService<IRoleRevocationTransaction>();

        // Keep the same SQL connection open so that
        // the local temporary table remains available.
        await db.Database.OpenConnectionAsync();

        try
        {
            // Temporary table only, not a SIMSDB
            // business table.
            await db.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE #RoleRevocationRollbackProbe
                (
                    Id INT NOT NULL
                );
                """);

            // Simulate an operation that writes data
            // and then fails before commit.
            var exception =
                await Assert.ThrowsAsync<InvalidOperationException>(
                    () => transactionService.ExecuteAsync(
                        async cancellationToken =>
                        {
                            await db.Database.ExecuteSqlRawAsync(
                                """
                                INSERT INTO
                                    #RoleRevocationRollbackProbe (Id)
                                VALUES (1);
                                """,
                                Array.Empty<object>(),
                                cancellationToken);

                            throw new InvalidOperationException(
                                "Simulated transaction failure.");
                        }));

            Assert.Equal(
                "Simulated transaction failure.",
                exception.Message);

            // Verify that the transaction rollback
            // removed the inserted test row.
            var rowCount = await db.Database
    .SqlQueryRaw<int>(
        """
        SELECT COUNT(*) AS [Value]
        FROM #RoleRevocationRollbackProbe
        """)
    .SingleAsync();

            Assert.Equal(0, rowCount);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    // ==========================================
    // IT02 - Exclusive Application Lock
    // ==========================================

    [Fact]
    public async Task RevocationTransaction_ConcurrentLock_IsBlocked()
    {
        await using var provider = CreateServiceProvider();

        await using var firstScope =
            provider.CreateAsyncScope();

        var firstTransactionService = firstScope
            .ServiceProvider
            .GetRequiredService<IRoleRevocationTransaction>();

        // First transaction takes the exclusive
        // SIMS.RoleRevocation application lock.
        await firstTransactionService.ExecuteAsync(
            async cancellationToken =>
            {
                // Second context creates a separate
                // database transaction and connection.
                await using var secondScope =
                    provider.CreateAsyncScope();

                var secondDb = secondScope
                    .ServiceProvider
                    .GetRequiredService<SIMSDbContext>();

                await using var secondTransaction =
                    await secondDb.Database.BeginTransactionAsync(
                        IsolationLevel.ReadCommitted,
                        cancellationToken);

                // Try to acquire the same lock without
                // waiting. SQL Server must reject it.
                await using var command = secondDb.Database
                    .GetDbConnection()
                    .CreateCommand();

                command.Transaction =
                    secondTransaction.GetDbTransaction();

                command.CommandText =
                    """
                    DECLARE @lockResult INT;

                    EXEC @lockResult = sys.sp_getapplock
                        @Resource = N'SIMS.RoleRevocation',
                        @LockMode = N'Exclusive',
                        @LockOwner = N'Transaction',
                        @LockTimeout = 0;

                    SELECT @lockResult;
                    """;

                var result =
                    await command.ExecuteScalarAsync(
                        cancellationToken);

                Assert.NotNull(result);

                var lockResult = Convert.ToInt32(result);

                // Negative return value means the
                // second transaction did not acquire
                // the exclusive application lock.
                Assert.True(
                    lockResult < 0,
                    "The second transaction unexpectedly " +
                    "acquired the exclusive role lock.");

                await secondTransaction.RollbackAsync(
                    cancellationToken);
            });
    }

    // ==========================================
    // Test Infrastructure Setup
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

        return services.BuildServiceProvider(
            validateScopes: true);
    }
}
