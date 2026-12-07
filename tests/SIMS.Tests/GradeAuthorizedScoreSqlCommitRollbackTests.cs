
using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;

using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeAuthorizedScoreSqlCommitRollbackTests
{
    // ==========================================
    // 1. TEST DATABASE SETTINGS
    // ==========================================

    private const string TestDatabase =
        "SIMS_Concurrency_Test";

    private const long EntryId = 1;

    private const int SheetId = 1;

    private const int UserId = 1;

    // ==========================================
    // 2. REAL EF CORE UNIT OF WORK
    // ==========================================

    private sealed class TestUnitOfWork : IUnitOfWork
    {
        private readonly SIMSDbContext _db;

        public TestUnitOfWork(SIMSDbContext db)
        {
            _db = db ??
                throw new ArgumentNullException(
                    nameof(db));
        }

        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            return _db.SaveChangesAsync(
                cancellationToken);
        }
    }

    // ==========================================
    // 3. EXTERNAL TEST TRANSACTION
    // ==========================================

    // This adapter runs GradeService's callback
    // inside the SQL transaction opened by
    // the integration test.
    //
    // It does NOT replace the production
    // GradeTransaction implementation.
    //
    // It allows the test to perform a real
    // database update and then roll it back.

    private sealed class ExternalTestTransaction
        : IGradeTransaction
    {
        public Task<T> ExecuteAsync<T>(
            int gradeSheetId,
            Func<CancellationToken, Task<T>> action,
            CancellationToken cancellationToken = default)
        {
            if (gradeSheetId <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(gradeSheetId));
            }

            ArgumentNullException.ThrowIfNull(action);

            return action(cancellationToken);
        }
    }

    // ==========================================
    // 4. AUTHORIZATION CONTEXT PROVIDER
    // ==========================================

    private sealed class TestContextProvider
        : IGradeAuthorizationContextProvider
    {
        public Task<GradeAuthorizationContext>
            GetCurrentAsync(
                CancellationToken cancellationToken = default)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            var context =
                new GradeAuthorizationContext(
                    userId: UserId,
                    isAuthenticated: true,
                    roles: new[]
                    {
                        "Administrator"
                    },
                    permissions: new[]
                    {
                        GradePermissions.Enter
                    });

            return Task.FromResult(context);
        }
    }

    // ==========================================
    // 5. TEST INTERFACE PROXY
    // ==========================================

    // The submission-readiness repository
    // must not be called during score updates.

    public class TestProxy : DispatchProxy
    {
        protected override object? Invoke(
            MethodInfo? method,
            object?[]? args)
        {
            throw new InvalidOperationException(
                "Unexpected repository call: " +
                method?.Name);
        }
    }

    // ==========================================
    // 6. CREATE SQL CONNECTION OPTIONS
    // ==========================================

    private static DbContextOptions<SIMSDbContext>
        CreateOptions()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "SIMS_CONCURRENCY_TEST_CONNECTION");

        Assert.False(
            string.IsNullOrWhiteSpace(
                connectionString),
            "Missing SIMS_CONCURRENCY_TEST_CONNECTION.");

        var builder =
            new SqlConnectionStringBuilder(
                connectionString!);

        Assert.True(
            string.Equals(
                builder.InitialCatalog,
                TestDatabase,
                StringComparison.OrdinalIgnoreCase),
            "Only SIMS_Concurrency_Test is allowed.");

        return new DbContextOptionsBuilder<SIMSDbContext>()
            .UseSqlServer(connectionString)
            .Options;
    }

    // ==========================================
    // 7. VERIFY ACTUAL SQL DATABASE
    // ==========================================

    private static async Task VerifyDatabaseAsync(
        SIMSDbContext db)
    {
        var databaseName =
            await db.Database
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
    // 8. CREATE AUTHORIZED GRADE SERVICE
    // ==========================================

    private static GradeService CreateService(
        SIMSDbContext db)
    {
        // A. REAL GRADE REPOSITORY

        var gradeRepository =
            new GradeRepository(db);

        // B. REAL OWNERSHIP REPOSITORY

        var ownershipRepository =
            new GradeOwnershipRepository(db);

        // C. REAL APPROVAL RECORD REPOSITORY

        var approvalRepository =
            new GradeApprovalRecordRepository(db);

        // D. REAL AUTHORIZATION SERVICE

        var authorization =
            new GradeOperationAuthorizationService(
                ownershipRepository);

        // E. TEST AUTHORIZATION PROVIDER

        var contextProvider =
            new TestContextProvider();

        // F. REAL EF CORE UNIT OF WORK

        var unitOfWork =
            new TestUnitOfWork(db);

        // G. EXTERNAL TRANSACTION ADAPTER

        var transaction =
            new ExternalTestTransaction();

        // H. READINESS REPOSITORY

        var readinessRepository =
            DispatchProxy.Create<
                IGradeSheetSubmissionReadinessRepository,
                TestProxy>();

        // I. CREATE SERVICE USING THE
        //    AUTHORIZED 7-DEPENDENCY CONSTRUCTOR

        return new GradeService(
            gradeRepository,
            unitOfWork,
            transaction,
            readinessRepository,
            approvalRepository,
            contextProvider,
            authorization);
    }

    // ==========================================
    // TC01: AUTHORIZED SCORE UPDATE
    //       + SQL PERSISTENCE
    //       + CHANGE HISTORY
    //       + SQL ROLLBACK
    // ==========================================

    [Fact]
    public async Task AuthorizedAdmin_UpdatesScoreAndHistory_ThenSqlRollbackRestoresOriginalData()
    {
        // ======================================
        // A. CREATE DATABASE OPTIONS
        // ======================================

        var options = CreateOptions();

        // ======================================
        // B. READ ORIGINAL DATABASE STATE
        // ======================================

        decimal? originalScore;

        DateTime? originalUpdatedAt;

        int originalHistoryCount;

        await using (
            var baselineDb =
                new SIMSDbContext(options))
        {
            // Ensure this is the test DB.

            await VerifyDatabaseAsync(
                baselineDb);

            // Read the original GradeEntry.

            var entry =
                await baselineDb.GradeEntries
                    .AsNoTracking()
                    .SingleAsync(x =>
                        x.GradeEntryId == EntryId);

            // Ensure the entry belongs to
            // the expected GradeSheet.

            Assert.Equal(
                SheetId,
                entry.GradeSheetId);

            originalScore =
                entry.Score;

            originalUpdatedAt =
                entry.UpdatedAt;

            // Count the original history rows.

            originalHistoryCount =
                await baselineDb
                    .GradeChangeHistories
                    .AsNoTracking()
                    .CountAsync(x =>
                        x.GradeEntryId == EntryId);

            // The test uses an editable
            // Draft GradeSheet.

            var sheet =
                await baselineDb.GradeSheets
                    .AsNoTracking()
                    .SingleAsync(x =>
                        x.GradeSheetId == SheetId);

            Assert.Equal(
                GradeSheetWorkflow.Draft,
                sheet.Status);
        }

        // ======================================
        // C. PREPARE A DIFFERENT SCORE
        // ======================================

        // The new score must differ from
        // the original score so that the
        // service creates a history record.

        decimal newScore =
            originalScore == 8.50m
                ? 9.00m
                : 8.50m;

        // ======================================
        // D. OPEN SQL TEST TRANSACTION
        // ======================================

        await using (
            var db = new SIMSDbContext(options))
        {
            // Verify the database again before
            // opening any write transaction.

            await VerifyDatabaseAsync(db);

            await using var transaction =
                await db.Database
                    .BeginTransactionAsync();

            try
            {
                // ==================================
                // E. CREATE AUTHORIZED GRADE SERVICE
                // ==================================

                var service =
                    CreateService(db);

                // ==================================
                // F. CREATE SCORE UPDATE REQUEST
                // ==================================

                var request =
                    new UpdateGradeEntryScoreRequest
                    {
                        GradeEntryId = EntryId,

                        Score = newScore,

                        Reason =
                            "Authorized SQL integration test",

                        ExpectedScore =
                            originalScore,

                        ExpectedUpdatedAt =
                            originalUpdatedAt,

                        HasExpectedSnapshot =
                            true
                    };

                // ==================================
                // G. EXECUTE AUTHORIZED UPDATE
                // ==================================

                var updated =
                    await service.UpdateScoreAsync(
                        request,
                        UserId);

                Assert.True(
                    updated,
                    "Authorized score update failed.");

                // ==================================
                // H. VERIFY DATABASE SCORE
                // ==================================

                // Clear tracked entities so
                // the next query retrieves
                // the persisted SQL values.

                db.ChangeTracker.Clear();

                var savedEntry =
                    await db.GradeEntries
                        .AsNoTracking()
                        .SingleAsync(x =>
                            x.GradeEntryId == EntryId);

                Assert.Equal(
                    newScore,
                    savedEntry.Score);

                Assert.NotNull(
                    savedEntry.UpdatedAt);

                // ==================================
                // I. VERIFY CHANGE HISTORY
                // ==================================

                var histories =
                    await db.GradeChangeHistories
                        .AsNoTracking()
                        .Where(x =>
                            x.GradeEntryId == EntryId)
                        .OrderByDescending(x =>
                            x.HistoryId)
                        .ToListAsync();

                // Updating the score must
                // create exactly one new row.

                Assert.Equal(
                    originalHistoryCount + 1,
                    histories.Count);

                var latestHistory =
                    histories[0];

                // Verify previous score.

                Assert.Equal(
                    originalScore,
                    latestHistory.OldScore);

                // Verify updated score.

                Assert.Equal(
                    newScore,
                    latestHistory.NewScore);

                // Verify authenticated actor.

                Assert.Equal(
                    UserId,
                    latestHistory.ChangedBy);

                // Verify reason.

                Assert.Equal(
                    "Authorized SQL integration test",
                    latestHistory.Reason);
            }
            finally
            {
                // ==================================
                // J. ALWAYS ROLLBACK
                // ==================================

                // This test must NEVER commit.
                //
                // Even if an assertion fails,
                // the finally block rolls back
                // every change in this SQL
                // transaction.

                await transaction.RollbackAsync();
            }
        }

        // ======================================
        // K. VERIFY DATABASE AFTER ROLLBACK
        // ======================================

        // Use a new DbContext to avoid
        // reading any cached/tracked entities.

        await using var verifyDb =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(
            verifyDb);

        // ======================================
        // L. VERIFY RESTORED GRADE ENTRY
        // ======================================

        var restoredEntry =
            await verifyDb.GradeEntries
                .AsNoTracking()
                .SingleAsync(x =>
                    x.GradeEntryId == EntryId);

        // Original score must remain unchanged.

        Assert.Equal(
            originalScore,
            restoredEntry.Score);

        // Original timestamp must be restored.

        Assert.Equal(
            originalUpdatedAt,
            restoredEntry.UpdatedAt);

        // ======================================
        // M. VERIFY RESTORED HISTORY COUNT
        // ======================================

        var restoredHistoryCount =
            await verifyDb.GradeChangeHistories
                .AsNoTracking()
                .CountAsync(x =>
                    x.GradeEntryId == EntryId);

        Assert.Equal(
            originalHistoryCount,
            restoredHistoryCount);

        // ======================================
        // N. TEST COMPLETED
        // ======================================

        Console.WriteLine(
            "PASS: Authorized GradeService " +
            "updated GradeEntry and ChangeHistory " +
            "inside the SQL transaction. " +
            "Rollback restored the original data.");
    }
}
