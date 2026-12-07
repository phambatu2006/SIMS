
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Transactions;

using Xunit;

namespace SIMS.Tests;

public sealed class EnrollmentTransactionSqlServerTests
{
    // ==========================================
    // 1. Test Configuration
    // ==========================================

    private const string DatabaseName =
        "SIMS_Enrollment_Test";

    private const int SectionId = 901;

    private const int SectionCapacity = 2;

    // ==========================================
    // 2. Main Test
    // ==========================================

    [Fact]
    public async Task TwoConcurrentRegistrations_DoNotExceedCapacity()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "SIMS_ENROLLMENT_TEST_CONNECTION");

        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            "SIMS_ENROLLMENT_TEST_CONNECTION " +
            "environment variable is missing.");

        var connectionBuilder =
            new SqlConnectionStringBuilder(connectionString);

        // Protect SIMSDB from accidental modification.
        Assert.True(
            string.Equals(
                connectionBuilder.InitialCatalog,
                DatabaseName,
                StringComparison.OrdinalIgnoreCase),
            "Only SIMS_Enrollment_Test is allowed.");

        var options =
            new DbContextOptionsBuilder<SIMSDbContext>()
                .UseSqlServer(connectionString)
                .Options;

        await using var setupContext =
            new SIMSDbContext(options);

        // ======================================
        // 3. Verify Actual Database
        // ======================================

        // FIX: No semicolon in SqlQueryRaw
        // because EF Core composes SingleAsync.
        var actualDatabase =
            await setupContext.Database
                .SqlQueryRaw<string>(
                    """
                    SELECT CAST(DB_NAME() AS nvarchar(128))
                        AS Value
                    """)
                .SingleAsync();

        Assert.True(
            string.Equals(
                actualDatabase,
                DatabaseName,
                StringComparison.OrdinalIgnoreCase),
            "Connected to the wrong SQL database.");

        // ======================================
        // 4. Protect Existing Tables
        // ======================================

        // FIX: No trailing semicolon.
        var existingTables =
            await setupContext.Database
                .SqlQueryRaw<int>(
                    """
                    SELECT COUNT(*) AS Value
                    FROM sys.tables
                    WHERE schema_id = SCHEMA_ID('dbo')
                      AND name IN
                          ('CourseSection', 'Enrollment')
                    """)
                .SingleAsync();

        Assert.True(
            existingTables == 0,
            "Test tables already exist. " +
            "Inspect SIMS_Enrollment_Test " +
            "before removing them.");

        // ======================================
        // 5. Prepare Test Database
        // ======================================

        // Set before preparation so partial
        // creation is also cleaned up.
        var cleanupRequired = true;

        try
        {
            await PrepareTestDataAsync(setupContext);

            // ==================================
            // 6. Independent EF Core Contexts
            // ==================================

            await using var contextA =
                new SIMSDbContext(options);

            await using var contextB =
                new SIMSDbContext(options);

            var transactionA =
                new EnrollmentRegistrationTransaction(
                    contextA);

            var transactionB =
                new EnrollmentRegistrationTransaction(
                    contextB);

            // ==================================
            // 7. Coordination
            // ==================================

            var firstHasRegistered =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions
                        .RunContinuationsAsynchronously);

            using var cancellation =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(90));

            // ==================================
            // 8. Session A
            // ==================================

            var taskA = Task.Run(
                async () =>
                {
                    return await transactionA.ExecuteAsync(
                        SectionId,
                        async ct =>
                        {
                            var count = await CountAsync(
                                contextA, ct);

                            if (count >= SectionCapacity)
                            {
                                firstHasRegistered
                                    .TrySetResult(false);

                                return false;
                            }

                            await contextA.Database
                                .ExecuteSqlRawAsync(
                                    """
                                    INSERT INTO dbo.Enrollment
                                        (
                                            StudentId,
                                            SectionId,
                                            RegistrationStatus
                                        )
                                    VALUES
                                        (
                                            902,
                                            901,
                                            'Registered'
                                        );
                                    """,
                                    ct);

                            // Notify Session B that A
                            // inserted but has not committed.
                            firstHasRegistered
                                .TrySetResult(true);

                            // Hold SQL transaction open.
                            await Task.Delay(
                                TimeSpan.FromSeconds(3),
                                ct);

                            return true;
                        },
                        cancellation.Token);
                },
                cancellation.Token);

            // ==================================
            // 9. Wait for Session A Signal
            // ==================================

            var signalTask = firstHasRegistered.Task;

            var timeoutTask = Task.Delay(
                TimeSpan.FromSeconds(20));

            var firstCompleted =
                await Task.WhenAny(
                    signalTask,
                    taskA,
                    timeoutTask);

            if (firstCompleted == taskA)
            {
                // Surface the original error.
                await taskA;

                throw new InvalidOperationException(
                    "Session A ended before signaling.");
            }

            if (firstCompleted == timeoutTask)
            {
                cancellation.Cancel();

                try
                {
                    await taskA.WaitAsync(
                        TimeSpan.FromSeconds(15));
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        "Session A failed or timed out " +
                        "before registration signaling.",
                        ex);
                }

                throw new TimeoutException(
                    "Session A did not signal within " +
                    "20 seconds.");
            }

            var firstRegistered = await signalTask;

            Assert.True(
                firstRegistered,
                "Session A could not register student 902.");

            // ==================================
            // 10. Session B
            // ==================================

            var stopwatch = Stopwatch.StartNew();

            var taskB = Task.Run(
                async () =>
                {
                    return await transactionB.ExecuteAsync(
                        SectionId,
                        async ct =>
                        {
                            var count = await CountAsync(
                                contextB, ct);

                            if (count >= SectionCapacity)
                                return false;

                            await contextB.Database
                                .ExecuteSqlRawAsync(
                                    """
                                    INSERT INTO dbo.Enrollment
                                        (
                                            StudentId,
                                            SectionId,
                                            RegistrationStatus
                                        )
                                    VALUES
                                        (
                                            903,
                                            901,
                                            'Registered'
                                        );
                                    """,
                                    ct);

                            return true;
                        },
                        cancellation.Token);
                },
                cancellation.Token);

            // ==================================
            // 11. Await Both Sessions
            // ==================================

            var results = await Task.WhenAll(
                    taskA,
                    taskB)
                .WaitAsync(
                    TimeSpan.FromSeconds(60));

            stopwatch.Stop();

            Assert.True(
                results[0],
                "Session A must accept student 902.");

            Assert.False(
                results[1],
                "Session B must reject student 903.");

            Assert.True(
                stopwatch.ElapsedMilliseconds >= 500,
                "Session B did not wait long enough " +
                "for Session A's transaction. " +
                $"Elapsed: {stopwatch.ElapsedMilliseconds} ms.");

            // ==================================
            // 12. Verify Database State
            // ==================================

            await using var verificationContext =
                new SIMSDbContext(options);

            var registeredCount =
                await CountAsync(verificationContext);

            Assert.Equal(
                SectionCapacity,
                registeredCount);

            // FIX: No trailing semicolon.
            var student902Count =
                await verificationContext.Database
                    .SqlQueryRaw<int>(
                        """
                        SELECT COUNT(*) AS Value
                        FROM dbo.Enrollment
                        WHERE SectionId = 901
                          AND StudentId = 902
                          AND RegistrationStatus = 'Registered'
                        """)
                    .SingleAsync();

            Assert.Equal(1, student902Count);

            // FIX: No trailing semicolon.
            var student903Count =
                await verificationContext.Database
                    .SqlQueryRaw<int>(
                        """
                        SELECT COUNT(*) AS Value
                        FROM dbo.Enrollment
                        WHERE SectionId = 901
                          AND StudentId = 903
                        """)
                    .SingleAsync();

            Assert.Equal(0, student903Count);
        }
        finally
        {
            // Drop only the tables created by this test.
            if (cleanupRequired)
            {
                await CleanupAsync(setupContext);
            }
        }
    }

    // ==========================================
    // 13. Count Registered Enrollments
    // ==========================================

    private static Task<int> CountAsync(
        SIMSDbContext context,
        CancellationToken cancellationToken = default)
    {
        // FIX: No trailing semicolon.
        return context.Database
            .SqlQueryRaw<int>(
                """
                SELECT COUNT(*) AS Value
                FROM dbo.Enrollment
                WHERE SectionId = 901
                  AND RegistrationStatus = 'Registered'
                """)
            .SingleAsync(cancellationToken);
    }

    // ==========================================
    // 14. Create Test Tables
    // ==========================================

    private static async Task PrepareTestDataAsync(
        SIMSDbContext context)
    {
        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE dbo.CourseSection
            (
                SectionId INT NOT NULL PRIMARY KEY,
                SectionCode VARCHAR(45) NOT NULL,
                CourseId INT NOT NULL,
                SemesterId INT NOT NULL,
                LecturerId INT NOT NULL,
                Capacity INT NOT NULL,
                Status VARCHAR(24) NOT NULL
            );
            """);

        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE dbo.Enrollment
            (
                EnrollmentId BIGINT IDENTITY(1,1)
                    NOT NULL PRIMARY KEY,

                StudentId INT NOT NULL,

                SectionId INT NOT NULL,

                RegistrationStatus VARCHAR(24)
                    NOT NULL
            );
            """);

        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE UNIQUE INDEX
                UX_Enrollment_StudentSection_Active
            ON dbo.Enrollment
                (StudentId, SectionId)
            WHERE RegistrationStatus IN
                ('Registered', 'Completed');
            """);

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO dbo.CourseSection
                (
                    SectionId,
                    SectionCode,
                    CourseId,
                    SemesterId,
                    LecturerId,
                    Capacity,
                    Status
                )
            VALUES
                (
                    901,
                    'TEST-901',
                    1,
                    1,
                    1,
                    2,
                    'Open'
                );
            """);

        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO dbo.Enrollment
                (
                    StudentId,
                    SectionId,
                    RegistrationStatus
                )
            VALUES
                (
                    901,
                    901,
                    'Registered'
                );
            """);
    }

    // ==========================================
    // 15. Cleanup Test Tables
    // ==========================================

    private static async Task CleanupAsync(
        SIMSDbContext context)
    {
        await context.Database.ExecuteSqlRawAsync(
            """
            DROP TABLE IF EXISTS dbo.Enrollment;
            """);

        await context.Database.ExecuteSqlRawAsync(
            """
            DROP TABLE IF EXISTS dbo.CourseSection;
            """);
    }
}
