
using System;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using SIMS.Infrastructure.Persistence;

using Xunit;

namespace SIMS.Tests;

public sealed class RegistrationPeriodEfConcurrencyTests
{
    // ==========================================
    // 1. Test Configuration
    // ==========================================

    private const string TestDatabase =
        "SIMS_Concurrency_Test";

    private const string TestTable =
        "dbo.SIMS_TestRP_EFPeriod";

    private const string SemesterLock =
        "SIMS:RP:Semester:1:EFTest";

    private static readonly TimeSpan TestTimeout =
        TimeSpan.FromSeconds(45);

    // ==========================================
    // 2. Main Concurrency Test
    // ==========================================

    [Fact]
    public async Task TwoConcurrentOpenRequests_OnlyOneSucceeds()
    {
        var connectionString = Environment.GetEnvironmentVariable(
            "SIMS_CONCURRENCY_TEST_CONNECTION");

        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            "SIMS_CONCURRENCY_TEST_CONNECTION is missing.");

        var builder = new SqlConnectionStringBuilder(
            connectionString);

        Assert.True(
            string.Equals(
                builder.InitialCatalog,
                TestDatabase,
                StringComparison.OrdinalIgnoreCase),
            "Only SIMS_Concurrency_Test is allowed.");

        var options = new DbContextOptionsBuilder<SIMSDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        await using var setupContext =
            new SIMSDbContext(options);

        var databaseName = await setupContext.Database
            .SqlQueryRaw<string>(
                "SELECT CAST(DB_NAME() AS nvarchar(128)) AS Value")
            .SingleAsync();

        Assert.Equal(TestDatabase, databaseName);

        // ======================================
        // 3. Refuse Existing Test Table
        // ======================================

        var existingTables = await setupContext.Database
            .SqlQueryRaw<int>(
                """
                SELECT COUNT(*) AS Value
                FROM sys.tables
                WHERE name = 'SIMS_TestRP_EFPeriod'
                  AND schema_id = SCHEMA_ID('dbo')
                """)
            .SingleAsync();

        Assert.Equal(
            0,
            existingTables);

        // ======================================
        // 4. Create Isolated Test Data
        // ======================================

        await setupContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE dbo.SIMS_TestRP_EFPeriod
            (
                RegistrationPeriodId INT NOT NULL
                    PRIMARY KEY,

                SemesterId INT NOT NULL,

                PeriodName NVARCHAR(100) NOT NULL,

                StartAt DATETIME2 NOT NULL,

                EndAt DATETIME2 NOT NULL,

                Status VARCHAR(24) NOT NULL
                    CHECK (Status IN
                        ('Planned', 'Open', 'Closed'))
            );
            """);

        var releaseA = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var aHasLock = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var bAttemptingLock = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        Task? taskA = null;
        Task<(bool Opened, long WaitMs)>? taskB = null;

        try
        {
            await setupContext.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO dbo.SIMS_TestRP_EFPeriod
                (
                    RegistrationPeriodId,
                    SemesterId,
                    PeriodName,
                    StartAt,
                    EndAt,
                    Status
                )
                VALUES
                (
                    1,
                    1,
                    N'Test Period A',
                    '2027-01-01T08:00:00',
                    '2027-01-05T17:00:00',
                    'Planned'
                ),
                (
                    2,
                    1,
                    N'Test Period B',
                    '2027-01-06T08:00:00',
                    '2027-01-10T17:00:00',
                    'Planned'
                );
                """);

            using var cancellation =
                new CancellationTokenSource(TestTimeout);

            var ct = cancellation.Token;

            // ==================================
            // 5. Task A: Open First Period
            // ==================================

            taskA = Task.Run(async () =>
            {
                try
                {
                    await using var context =
                        new SIMSDbContext(options);

                    await using var transaction =
                        await context.Database.BeginTransactionAsync(
                            IsolationLevel.ReadCommitted,
                            ct);

                    await AcquireSemesterLockAsync(
                        context,
                        transaction,
                        ct);

                    var changed =
                        await context.Database.ExecuteSqlRawAsync(
                            """
                            UPDATE dbo.SIMS_TestRP_EFPeriod
                            SET Status = 'Open'
                            WHERE RegistrationPeriodId = 1
                              AND SemesterId = 1
                              AND Status = 'Planned';
                            """,
                            ct);

                    Assert.Equal(1, changed);

                    // Notify the test coordinator:
                    // Task A now holds the lock.
                    aHasLock.TrySetResult();

                    // Keep transaction open until
                    // Task B has attempted the lock.
                    await releaseA.Task.WaitAsync(ct);

                    await transaction.CommitAsync(ct);
                }
                catch (Exception ex)
                {
                    aHasLock.TrySetException(ex);
                    throw;
                }
            }, ct);

            // Ensure A acquired the lock first.
            await aHasLock.Task.WaitAsync(
                TimeSpan.FromSeconds(15));

            // ==================================
            // 6. Task B: Attempt Second Period
            // ==================================

            taskB = Task.Run(async () =>
            {
                await using var context =
                    new SIMSDbContext(options);

                await using var transaction =
                    await context.Database.BeginTransactionAsync(
                        IsolationLevel.ReadCommitted,
                        ct);

                bAttemptingLock.TrySetResult();

                var stopwatch = Stopwatch.StartNew();

                // This should block while
                // Task A holds the same lock.
                await AcquireSemesterLockAsync(
                    context,
                    transaction,
                    ct);

                stopwatch.Stop();

                // Important:
                // Read AFTER acquiring the lock.
                var openCount = await context.Database
                    .SqlQueryRaw<int>(
                        """
                        SELECT COUNT(*) AS Value
                        FROM dbo.SIMS_TestRP_EFPeriod
                        WHERE SemesterId = 1
                          AND Status = 'Open'
                        """)
                    .SingleAsync(ct);

                if (openCount > 0)
                {
                    await transaction.CommitAsync(ct);

                    return (
                        Opened: false,
                        WaitMs: stopwatch.ElapsedMilliseconds);
                }

                var changed =
                    await context.Database.ExecuteSqlRawAsync(
                        """
                        UPDATE dbo.SIMS_TestRP_EFPeriod
                        SET Status = 'Open'
                        WHERE RegistrationPeriodId = 2
                          AND SemesterId = 1
                          AND Status = 'Planned';
                        """,
                        ct);

                await transaction.CommitAsync(ct);

                return (
                    Opened: changed == 1,
                    WaitMs: stopwatch.ElapsedMilliseconds);
            }, ct);

            // Ensure B has reached the point
            // immediately before lock acquisition.
            await bAttemptingLock.Task.WaitAsync(
                TimeSpan.FromSeconds(15));

            // Give B time to attempt the lock
            // while A is still holding it.
            await Task.Delay(
                TimeSpan.FromMilliseconds(1100),
                ct);

            Assert.False(
                taskB.IsCompleted,
                "Task B finished before Task A released the lock.");

            // ==================================
            // 7. Release Task A and Finish
            // ==================================

            releaseA.TrySetResult();

            await taskA.WaitAsync(TestTimeout);

            var resultB = await taskB.WaitAsync(TestTimeout);

            Assert.False(
                resultB.Opened,
                "Task B must reject the second Open period.");

            Assert.True(
                resultB.WaitMs >= 500,
                $"Expected lock wait >= 500 ms, " +
                $"actual: {resultB.WaitMs} ms.");

            // ==================================
            // 8. Final Database Assertions
            // ==================================

            var openPeriods = await setupContext.Database
                .SqlQueryRaw<int>(
                    """
                    SELECT COUNT(*) AS Value
                    FROM dbo.SIMS_TestRP_EFPeriod
                    WHERE SemesterId = 1
                      AND Status = 'Open'
                    """)
                .SingleAsync();

            var periodOneOpen = await setupContext.Database
                .SqlQueryRaw<int>(
                    """
                    SELECT COUNT(*) AS Value
                    FROM dbo.SIMS_TestRP_EFPeriod
                    WHERE RegistrationPeriodId = 1
                      AND Status = 'Open'
                    """)
                .SingleAsync();

            var periodTwoPlanned = await setupContext.Database
                .SqlQueryRaw<int>(
                    """
                    SELECT COUNT(*) AS Value
                    FROM dbo.SIMS_TestRP_EFPeriod
                    WHERE RegistrationPeriodId = 2
                      AND Status = 'Planned'
                    """)
                .SingleAsync();

            Assert.Equal(1, openPeriods);
            Assert.Equal(1, periodOneOpen);
            Assert.Equal(1, periodTwoPlanned);

            // Show measured wait in test output.
            Console.WriteLine(
                $"Task B lock wait: {resultB.WaitMs} ms");

            Console.WriteLine(
                "Result: 1 Open, 1 Planned.");
        }
        finally
        {
            // Never leave Task A waiting
            // if an assertion fails.
            releaseA.TrySetResult();

            // Finish active tasks before cleanup.
            // A timeout here signals an unresolved
            // test transaction; do not force a DROP.
            if (taskA != null)
            {
                await taskA.WaitAsync(TestTimeout);
            }

            if (taskB != null)
            {
                await taskB.WaitAsync(TestTimeout);
            }

            await setupContext.Database.ExecuteSqlRawAsync(
                """
                DROP TABLE dbo.SIMS_TestRP_EFPeriod;
                """);
        }
    }

    // ==========================================
    // 9. Acquire SQL Server Application Lock
    // ==========================================

    private static async Task AcquireSemesterLockAsync(
        SIMSDbContext context,
        IDbContextTransaction transaction,
        CancellationToken cancellationToken)
    {
        var connection = context.Database.GetDbConnection();

        await using var command = connection.CreateCommand();

        command.Transaction = transaction.GetDbTransaction();

        command.CommandText =
            """
            DECLARE @lockResult INT;

            EXEC @lockResult = sys.sp_getapplock
                @Resource = N'SIMS:RP:Semester:1:EFTest',
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = 20000;

            SELECT @lockResult;
            """;

        var result = await command.ExecuteScalarAsync(
            cancellationToken);

        var lockCode = Convert.ToInt32(result);

        if (lockCode < 0)
        {
            throw new InvalidOperationException(
                $"Could not acquire semester lock. " +
                $"SQL result: {lockCode}");
        }
    }
}
