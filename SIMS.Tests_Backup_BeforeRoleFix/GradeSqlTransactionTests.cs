
using System;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Infrastructure.Persistence;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeSqlTransactionTests
{
    // ==========================================
    // 1. Database Configuration
    // ==========================================

    private const string TestDatabase =
        "SIMS_Concurrency_Test";

    private const string EntryTable =
        "SIMS_TestGrade_Entry";

    private const string HistoryTable =
        "SIMS_TestGrade_History";

    private static async Task<SIMSDbContext>
        CreateContextAsync()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "SIMS_CONCURRENCY_TEST_CONNECTION");

        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            "SIMS_CONCURRENCY_TEST_CONNECTION " +
            "is missing.");

        var builder = new SqlConnectionStringBuilder(
            connectionString!);

        Assert.True(
            string.Equals(
                builder.InitialCatalog,
                TestDatabase,
                StringComparison.OrdinalIgnoreCase),
            "Only SIMS_Concurrency_Test is allowed.");

        var options =
            new DbContextOptionsBuilder<SIMSDbContext>()
                .UseSqlServer(connectionString)
                .Options;

        var context = new SIMSDbContext(options);

        try
        {
            var actualDatabase =
                await context.Database
                    .SqlQueryRaw<string>(
                        """
                        SELECT
                            CAST(DB_NAME() AS nvarchar(128))
                            AS Value
                        """)
                    .SingleAsync();

            Assert.True(
                string.Equals(
                    actualDatabase,
                    TestDatabase,
                    StringComparison.OrdinalIgnoreCase),
                "Connected to the wrong database.");

            return context;
        }
        catch
        {
            await context.DisposeAsync();
            throw;
        }
    }

    // ==========================================
    // 2. Main Integration Test
    // ==========================================

    [Fact]
    public async Task GradeUpdateAndHistory_AreAtomic()
    {
        await using var context =
            await CreateContextAsync();

        // Do not overwrite previous test data.

        var existingTables = await context.Database
            .SqlQueryRaw<int>(
                """
                SELECT COUNT(*) AS Value
                FROM sys.tables
                WHERE schema_id = SCHEMA_ID('dbo')
                  AND name IN
                  (
                      'SIMS_TestGrade_Entry',
                      'SIMS_TestGrade_History'
                  )
                """)
            .SingleAsync();

        Assert.Equal(
            0,
            existingTables);

        // Only clean up tables created by
        // this test after the safety check.

        var ownsTestTables = true;

        try
        {
            // ==================================
            // 3. Create Isolated Test Tables
            // ==================================

            await context.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE dbo.SIMS_TestGrade_Entry
                (
                    GradeEntryId INT NOT NULL
                        PRIMARY KEY,

                    Score DECIMAL(4,2) NULL
                );
                """);

            await context.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE dbo.SIMS_TestGrade_History
                (
                    HistoryId BIGINT IDENTITY(1,1)
                        NOT NULL PRIMARY KEY,

                    GradeEntryId INT NOT NULL,

                    OldScore DECIMAL(4,2) NULL,

                    NewScore DECIMAL(4,2) NOT NULL,

                    Reason NVARCHAR(600) NOT NULL,

                    CONSTRAINT FK_TestGrade_History
                        FOREIGN KEY (GradeEntryId)
                        REFERENCES
                            dbo.SIMS_TestGrade_Entry
                            (GradeEntryId)
                );
                """);

            await context.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO dbo.SIMS_TestGrade_Entry
                    (GradeEntryId, Score)
                VALUES (1, NULL);
                """);

            // ==================================
            // 4. TC01: Rollback On Failure
            // ==================================

            await TestRollbackAsync(context);

            // ==================================
            // 5. TC02: Commit Both Changes
            // ==================================

            await TestCommitAsync(context);
        }
        finally
        {
            if (ownsTestTables)
            {
                // Only run after the transactional
                // test methods have finished.

                await context.Database.ExecuteSqlRawAsync(
                    """
                    IF OBJECT_ID(
                        'dbo.SIMS_TestGrade_History',
                        'U'
                    ) IS NOT NULL
                    BEGIN
                        DROP TABLE
                            dbo.SIMS_TestGrade_History;
                    END;
                    """);

                await context.Database.ExecuteSqlRawAsync(
                    """
                    IF OBJECT_ID(
                        'dbo.SIMS_TestGrade_Entry',
                        'U'
                    ) IS NOT NULL
                    BEGIN
                        DROP TABLE
                            dbo.SIMS_TestGrade_Entry;
                    END;
                    """);
            }
        }
    }

    // ==========================================
    // 6. TC01: Transaction Rollback
    // ==========================================

    private static async Task TestRollbackAsync(
        SIMSDbContext context)
    {
        var failureSimulated = false;

        await using (var transaction =
            await context.Database.BeginTransactionAsync())
        {
            try
            {
                // Update the score.

                await context.Database.ExecuteSqlRawAsync(
                    """
                    UPDATE dbo.SIMS_TestGrade_Entry
                    SET Score = 7.50
                    WHERE GradeEntryId = 1;
                    """);

                // Add a history record.

                await context.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO dbo.SIMS_TestGrade_History
                    (
                        GradeEntryId,
                        OldScore,
                        NewScore,
                        Reason
                    )
                    VALUES
                    (
                        1,
                        NULL,
                        7.50,
                        N'Simulated update'
                    );
                    """);

                // Simulate a failure before Commit.

                throw new InvalidOperationException(
                    "Simulated transaction failure.");
            }
            catch (InvalidOperationException ex)
                when (
                    ex.Message ==
                    "Simulated transaction failure.")
            {
                failureSimulated = true;

                await transaction.RollbackAsync();
            }
        }

        Assert.True(failureSimulated);

        // ======================================
        // Verify Score Was Rolled Back
        // ======================================

        var score = await context.Database
            .SqlQueryRaw<decimal>(
                """
                SELECT
                    CAST(
                        COALESCE(Score, -1)
                        AS decimal(4,2)
                    ) AS Value
                FROM dbo.SIMS_TestGrade_Entry
                WHERE GradeEntryId = 1
                """)
            .SingleAsync();

        var historyCount = await context.Database
            .SqlQueryRaw<int>(
                """
                SELECT COUNT(*) AS Value
                FROM dbo.SIMS_TestGrade_History
                """)
            .SingleAsync();

        // -1 represents the original NULL score
        // for verification only.

        Assert.Equal(-1m, score);
        Assert.Equal(0, historyCount);

        Console.WriteLine(
            "TC01 PASSED: Score and history " +
            "were both rolled back.");
    }

    // ==========================================
    // 7. TC02: Successful Commit
    // ==========================================

    private static async Task TestCommitAsync(
        SIMSDbContext context)
    {
        await using (var transaction =
            await context.Database.BeginTransactionAsync())
        {
            var updatedRows =
                await context.Database.ExecuteSqlRawAsync(
                    """
                    UPDATE dbo.SIMS_TestGrade_Entry
                    SET Score = 8.50
                    WHERE GradeEntryId = 1;
                    """);

            Assert.Equal(1, updatedRows);

            var insertedRows =
                await context.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO dbo.SIMS_TestGrade_History
                    (
                        GradeEntryId,
                        OldScore,
                        NewScore,
                        Reason
                    )
                    VALUES
                    (
                        1,
                        NULL,
                        8.50,
                        N'First grade entry'
                    );
                    """);

            Assert.Equal(1, insertedRows);

            await transaction.CommitAsync();
        }

        // ======================================
        // Verify Both Changes Were Committed
        // ======================================

        var score = await context.Database
            .SqlQueryRaw<decimal>(
                """
                SELECT
                    CAST(Score AS decimal(4,2))
                    AS Value
                FROM dbo.SIMS_TestGrade_Entry
                WHERE GradeEntryId = 1
                """)
            .SingleAsync();

        var historyCount = await context.Database
            .SqlQueryRaw<int>(
                """
                SELECT COUNT(*) AS Value
                FROM dbo.SIMS_TestGrade_History
                WHERE GradeEntryId = 1
                  AND NewScore = 8.50
                """)
            .SingleAsync();

        Assert.Equal(8.50m, score);
        Assert.Equal(1, historyCount);

        Console.WriteLine(
            "TC02 PASSED: Score and history " +
            "were both committed.");
    }
}
