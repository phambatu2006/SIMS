
using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Contracts.RegistrationPeriods;
using SIMS.Application.Services;
using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;
using SIMS.Infrastructure.Transactions;
using SIMS.Infrastructure.UnitOfWork;

using Xunit;

namespace SIMS.Tests;

public sealed class RegistrationPeriodRealConcurrencyTests
{
    // ==========================================
    // 1. Configuration
    // ==========================================

    private const string TestDatabase =
        "SIMS_RegistrationPeriod_Test";

    private static DbContextOptions<SIMSDbContext>
        CreateOptions(string connectionString)
    {
        return new DbContextOptionsBuilder<SIMSDbContext>()
            .UseSqlServer(connectionString)
            .Options;
    }

    private static RegistrationPeriodService CreateService(
        SIMSDbContext context)
    {
        return new RegistrationPeriodService(
            new RegistrationPeriodRepository(context),
            new UnitOfWork(context),
            new RegistrationPeriodTransaction(context));
    }

    // ==========================================
    // 2. Main Integration Test
    // ==========================================

    [Fact]
    public async Task ConcurrentOperations_PreserveBusinessRules()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "SIMS_REGISTRATIONPERIOD_TEST_CONNECTION");

        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            "SIMS_REGISTRATIONPERIOD_TEST_CONNECTION is missing.");

        var connectionBuilder =
            new SqlConnectionStringBuilder(connectionString);

        Assert.True(
            string.Equals(
                connectionBuilder.InitialCatalog,
                TestDatabase,
                StringComparison.OrdinalIgnoreCase),
            "Only SIMS_RegistrationPeriod_Test is permitted.");

        var options = CreateOptions(connectionString);

        await using var setupContext =
            new SIMSDbContext(options);

        var actualDatabase = await setupContext.Database
            .SqlQueryRaw<string>(
                "SELECT CAST(DB_NAME() AS nvarchar(128)) AS Value")
            .SingleAsync();

        Assert.Equal(TestDatabase, actualDatabase);

        // ======================================
        // 3. Protect Existing Tables
        // ======================================

        var existingTables = await setupContext.Database
            .SqlQueryRaw<int>(
                """
                SELECT COUNT(*) AS Value
                FROM sys.tables
                WHERE schema_id = SCHEMA_ID('dbo')
                  AND name IN ('Semester', 'RegistrationPeriod')
                """)
            .SingleAsync();

        Assert.Equal(
            0,
            existingTables);

        var tablesCreated = false;

        try
        {
            // ==================================
            // 4. Create Isolated Test Schema
            // ==================================

            await setupContext.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE dbo.Semester
                (
                    SemesterId INT IDENTITY(1,1) NOT NULL
                        CONSTRAINT PK_TestSemester PRIMARY KEY,

                    SemesterName NVARCHAR(90) NOT NULL,

                    StartDate DATE NOT NULL,

                    EndDate DATE NOT NULL
                );
                """);

            // RegistrationPeriod might not exist yet.
            // The finally block checks each table
            // independently before cleanup.

            tablesCreated = true;

            await setupContext.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE dbo.RegistrationPeriod
                (
                    RegistrationPeriodId INT
                        IDENTITY(1,1) NOT NULL
                        CONSTRAINT PK_TestRegistrationPeriod
                        PRIMARY KEY,

                    SemesterId INT NOT NULL,

                    PeriodName NVARCHAR(100) NOT NULL,

                    StartAt DATETIME2 NOT NULL,

                    EndAt DATETIME2 NOT NULL,

                    Status VARCHAR(24) NOT NULL
                        CONSTRAINT DF_TestRP_Status
                        DEFAULT 'Planned',

                    CONSTRAINT FK_TestRP_Semester
                        FOREIGN KEY (SemesterId)
                        REFERENCES dbo.Semester(SemesterId),

                    CONSTRAINT CK_TestRP_Date
                        CHECK (StartAt < EndAt),

                    CONSTRAINT CK_TestRP_Status
                        CHECK (
                            Status IN
                            ('Planned', 'Open', 'Closed')
                        )
                );
                """);

            await setupContext.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO dbo.Semester
                    (SemesterName, StartDate, EndDate)
                VALUES
                    (N'Test Semester',
                     '2026-01-01',
                     '2028-12-31');
                """);

            // ==================================
            // 5. Test Concurrent Create
            // ==================================

            await TestConcurrentCreateAsync(
                options,
                setupContext);

            // Reset the registration periods.
            // The Create tasks have finished.

            await setupContext.Database.ExecuteSqlRawAsync(
                "DELETE FROM dbo.RegistrationPeriod;");

            // ==================================
            // 6. Test Concurrent Open
            // ==================================

            await TestConcurrentOpenAsync(
                options,
                setupContext);
        }
        finally
        {
            if (tablesCreated)
            {
                // Only cleanup in the verified
                // isolated test database.

                await setupContext.Database.ExecuteSqlRawAsync(
                    """
                    IF OBJECT_ID(
                        'dbo.RegistrationPeriod',
                        'U'
                    ) IS NOT NULL
                    BEGIN
                        DROP TABLE dbo.RegistrationPeriod;
                    END;
                    """);

                await setupContext.Database.ExecuteSqlRawAsync(
                    """
                    IF OBJECT_ID(
                        'dbo.Semester',
                        'U'
                    ) IS NOT NULL
                    BEGIN
                        DROP TABLE dbo.Semester;
                    END;
                    """);
            }
        }
    }

    // ==========================================
    // 7. TC01: Concurrent Create
    // ==========================================

    private static async Task TestConcurrentCreateAsync(
        DbContextOptions<SIMSDbContext> options,
        SIMSDbContext verificationContext)
    {
        using var cancellation =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(60));

        var ct = cancellation.Token;

        var startAt = new DateTime(
            2027, 2, 1, 8, 0, 0);

        var endAt = new DateTime(
            2027, 2, 10, 17, 0, 0);

        var gate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<bool> AttemptCreateAsync(string name)
        {
            await using var context =
                new SIMSDbContext(options);

            var service = CreateService(context);

            // Both tasks wait for the same signal.
            await gate.Task.WaitAsync(ct);

            try
            {
                await service.CreateAsync(
                    new CreateRegistrationPeriodRequest
                    {
                        SemesterId = 1,
                        PeriodName = name,
                        StartAt = startAt,
                        EndAt = endAt
                    },
                    ct);

                return true;
            }
            catch (ValidationException)
            {
                // Overlap rejection is expected
                // for exactly one request.
                return false;
            }
        }

        var taskA = AttemptCreateAsync("Concurrent A");
        var taskB = AttemptCreateAsync("Concurrent B");

        gate.TrySetResult();

        var results = await Task.WhenAll(
            taskA,
            taskB).WaitAsync(ct);

        Assert.Equal(1, results.Count(x => x));
        Assert.Equal(1, results.Count(x => !x));

        var total = await verificationContext.Database
            .SqlQueryRaw<int>(
                """
                SELECT COUNT(*) AS Value
                FROM dbo.RegistrationPeriod
                WHERE SemesterId = 1
                """)
            .SingleAsync(ct);

        Assert.Equal(1, total);

        Console.WriteLine(
            "TC01 PASSED: Exactly one overlapping " +
            "registration period was created.");
    }

    // ==========================================
    // 8. TC02: Concurrent Open
    // ==========================================

    private static async Task TestConcurrentOpenAsync(
        DbContextOptions<SIMSDbContext> options,
        SIMSDbContext verificationContext)
    {
        // Two deliberately overlapping Planned
        // rows are seeded directly using SQL.
        //
        // This isolates the rule preventing
        // multiple Open periods per semester.

        var now = DateTime.UtcNow.AddHours(7);

        var startAt = now.AddDays(-1);
        var endAt = now.AddDays(1);

        await verificationContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO dbo.RegistrationPeriod
                (SemesterId, PeriodName, StartAt, EndAt, Status)
            VALUES
                (1, N'Open Test A', {startAt}, {endAt}, 'Planned'),
                (1, N'Open Test B', {startAt}, {endAt}, 'Planned');
            """);

        var periodIds = await verificationContext
            .RegistrationPeriods
            .AsNoTracking()
            .OrderBy(x => x.RegistrationPeriodId)
            .Select(x => x.RegistrationPeriodId)
            .ToArrayAsync();

        Assert.Equal(2, periodIds.Length);

        using var cancellation =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(60));

        var ct = cancellation.Token;

        var gate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<bool> AttemptOpenAsync(int periodId)
        {
            await using var context =
                new SIMSDbContext(options);

            var service = CreateService(context);

            await gate.Task.WaitAsync(ct);

            try
            {
                return await service.UpdateStatusAsync(
                    new UpdateRegistrationPeriodStatusRequest
                    {
                        RegistrationPeriodId = periodId,
                        Status = "Open"
                    },
                    ct);
            }
            catch (ValidationException)
            {
                // The second Open is forbidden.
                return false;
            }
        }

        var taskA = AttemptOpenAsync(periodIds[0]);
        var taskB = AttemptOpenAsync(periodIds[1]);

        gate.TrySetResult();

        var results = await Task.WhenAll(
            taskA,
            taskB).WaitAsync(ct);

        Assert.Equal(1, results.Count(x => x));
        Assert.Equal(1, results.Count(x => !x));

        var openCount = await verificationContext.Database
            .SqlQueryRaw<int>(
                """
                SELECT COUNT(*) AS Value
                FROM dbo.RegistrationPeriod
                WHERE SemesterId = 1
                  AND Status = 'Open'
                """)
            .SingleAsync(ct);

        var plannedCount = await verificationContext.Database
            .SqlQueryRaw<int>(
                """
                SELECT COUNT(*) AS Value
                FROM dbo.RegistrationPeriod
                WHERE SemesterId = 1
                  AND Status = 'Planned'
                """)
            .SingleAsync(ct);

        Assert.Equal(1, openCount);
        Assert.Equal(1, plannedCount);

        Console.WriteLine(
            "TC02 PASSED: Exactly one registration " +
            "period was opened.");
    }
}
