
using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces;
using SIMS.Application.Services;
using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;
using SIMS.Infrastructure.Transactions;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeServiceRealIntegrationTests
{
    private const string TestDatabase =
        "SIMS_Concurrency_Test";

    private const long TestEntryId = 1;
    private const int TestSheetId = 1;
    private const int TestUserId = 1;

    private sealed class TestUnitOfWork : IUnitOfWork
    {
        private readonly SIMSDbContext _context;

        public TestUnitOfWork(SIMSDbContext context)
        {
            _context = context;
        }

        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            return _context.SaveChangesAsync(
                cancellationToken);
        }
    }

    private static DbContextOptions<SIMSDbContext>
        GetOptions()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "SIMS_CONCURRENCY_TEST_CONNECTION");

        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            "Missing test connection string.");

        var builder =
            new SqlConnectionStringBuilder(
                connectionString);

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

    private static GradeService CreateService(
        SIMSDbContext context)
    {
        return new GradeService(
            new GradeRepository(context),
            new TestUnitOfWork(context),
            new GradeTransaction(context));
    }

    private static UpdateGradeEntryScoreRequest MakeRequest(
        decimal newScore,
        decimal? expectedScore,
        DateTime? expectedUpdatedAt)
    {
        return new UpdateGradeEntryScoreRequest
        {
            GradeEntryId = TestEntryId,
            Score = newScore,
            Reason = "Integration test grade update",
            ExpectedScore = expectedScore,
            ExpectedUpdatedAt = expectedUpdatedAt,
            HasExpectedSnapshot = true
        };
    }

    [Fact]
    public async Task RealGradeService_UpdateAndConcurrency()
    {
        var options = GetOptions();

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(90));

        var ct = timeout.Token;

        await using var verificationContext =
            new SIMSDbContext(options);

        var databaseName = await verificationContext.Database
            .SqlQueryRaw<string>(
                """
                SELECT CAST(DB_NAME() AS nvarchar(128))
                    AS Value
                """)
            .SingleAsync(ct);

        Assert.Equal(TestDatabase, databaseName);

        // Verify seeded test data before writing.
        var initialEntry = await verificationContext
            .GradeEntries
            .AsNoTracking()
            .SingleAsync(
                x => x.GradeEntryId == TestEntryId,
                ct);

        Assert.Equal(TestSheetId, initialEntry.GradeSheetId);
        Assert.Null(initialEntry.Score);
        Assert.Null(initialEntry.UpdatedAt);

        var sheet = await verificationContext
            .GradeSheets
            .AsNoTracking()
            .SingleAsync(
                x => x.GradeSheetId == TestSheetId,
                ct);

        Assert.Equal("Draft", sheet.Status);

        var initialHistoryCount = await verificationContext
            .GradeChangeHistories
            .AsNoTracking()
            .CountAsync(
                x => x.GradeEntryId == TestEntryId,
                ct);

        Assert.Equal(0, initialHistoryCount);

        try
        {
            // ==================================
            // TC01: First Score Entry
            // ==================================

            await using (var context =
                new SIMSDbContext(options))
            {
                var service = CreateService(context);

                var success = await service.UpdateScoreAsync(
                    MakeRequest(8.50m, null, null),
                    TestUserId,
                    ct);

                Assert.True(success);
            }

            var firstEntry = await verificationContext
                .GradeEntries
                .AsNoTracking()
                .SingleAsync(
                    x => x.GradeEntryId == TestEntryId,
                    ct);

            Assert.Equal(8.50m, firstEntry.Score);
            Assert.NotNull(firstEntry.UpdatedAt);

            var historyAfterFirst = await verificationContext
                .GradeChangeHistories
                .AsNoTracking()
                .Where(x => x.GradeEntryId == TestEntryId)
                .ToListAsync(ct);

            var firstHistory =
                Assert.Single(historyAfterFirst);

            Assert.Null(firstHistory.OldScore);
            Assert.Equal(8.50m, firstHistory.NewScore);
            Assert.Equal(TestUserId, firstHistory.ChangedBy);

            Console.WriteLine(
                "TC01 PASSED: Score and history saved.");

            // ==================================
            // TC02: Reject Stale Snapshot
            // ==================================

            await using (var context =
                new SIMSDbContext(options))
            {
                var service = CreateService(context);

                await Assert.ThrowsAsync<ValidationException>(
                    () => service.UpdateScoreAsync(
                        MakeRequest(7.00m, null, null),
                        TestUserId,
                        ct));
            }

            Console.WriteLine(
                "TC02 PASSED: Stale snapshot rejected.");

            // ==================================
            // TC03: Concurrent Score Updates
            // ==================================

            var gate = new TaskCompletionSource(
                TaskCreationOptions.RunContinuationsAsynchronously);

            async Task<bool> AttemptAsync(decimal score)
            {
                await using var context =
                    new SIMSDbContext(options);

                var service = CreateService(context);

                await gate.Task.WaitAsync(ct);

                try
                {
                    return await service.UpdateScoreAsync(
                        MakeRequest(
                            score,
                            firstEntry.Score,
                            firstEntry.UpdatedAt),
                        TestUserId,
                        ct);
                }
                catch (ValidationException)
                {
                    return false;
                }
            }

            var taskA = AttemptAsync(7.25m);
            var taskB = AttemptAsync(9.25m);

            gate.TrySetResult();

            var results = await Task.WhenAll(
                taskA, taskB).WaitAsync(ct);

            Assert.Equal(1, results.Count(x => x));
            Assert.Equal(1, results.Count(x => !x));

            var finalEntry = await verificationContext
                .GradeEntries
                .AsNoTracking()
                .SingleAsync(
                    x => x.GradeEntryId == TestEntryId,
                    ct);

            Assert.Contains(
                finalEntry.Score,
                new decimal?[] { 7.25m, 9.25m });

            var histories = await verificationContext
                .GradeChangeHistories
                .AsNoTracking()
                .Where(x => x.GradeEntryId == TestEntryId)
                .OrderBy(x => x.HistoryId)
                .ToListAsync(ct);

            Assert.Equal(2, histories.Count);

            Assert.Equal(8.50m, histories[1].OldScore);
            Assert.Equal(
                finalEntry.Score,
                histories[1].NewScore);

            Console.WriteLine(
                "TC03 PASSED: One concurrent update accepted.");

            Console.WriteLine(
                "Final verification: 2 history records.");
        }
        finally
        {
            // ==================================
            // Restore the dedicated test entry
            // ==================================
            //
            // This cleanup affects only the
            // pre-verified seeded test row.
            //
            // Keep the test database schema
            // and all other seeded records.

            await verificationContext.Database
                .ExecuteSqlInterpolatedAsync(
                    $"""
                    DELETE FROM dbo.GradeChangeHistory
                    WHERE GradeEntryId = {TestEntryId};
                    """);

            await verificationContext.Database
                .ExecuteSqlInterpolatedAsync(
                    $"""
                    UPDATE dbo.GradeEntry
                    SET Score = NULL,
                        UpdatedAt = NULL
                    WHERE GradeEntryId = {TestEntryId};
                    """);
        }
    }
}
