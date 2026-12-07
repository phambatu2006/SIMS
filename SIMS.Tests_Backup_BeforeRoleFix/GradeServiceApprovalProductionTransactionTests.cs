
using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Domain.Grading;
using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;
using SIMS.Infrastructure.Transactions;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeServiceApprovalProductionTransactionTests
{
    // ==========================================
    // 1. TEST CONFIGURATION
    // ==========================================

    private const string TestDatabase =
        "SIMS_Concurrency_Test";

    private const int TestGradeSheetId = 1;

    private const int TestUserId = 1;

    // ==========================================
    // 2. CUSTOM ROLLBACK EXCEPTION
    // ==========================================

    private sealed class ForcedRollbackException
        : Exception
    {
        public ForcedRollbackException()
            : base("Forced rollback for testing.")
        {
        }
    }

    // ==========================================
    // 3. CREATE DATABASE OPTIONS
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
    // 4. VERIFY DATABASE
    // ==========================================

    private static async Task VerifyDatabaseAsync(
        SIMSDbContext context)
    {
        var actualDatabase =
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
            actualDatabase);
    }

    // ==========================================
    // 5. BASELINE SNAPSHOT
    // ==========================================

    private sealed record GradeSheetSnapshot(
        string Status,
        DateTime? SubmittedAt,
        DateTime? ApprovedAt,
        DateTime? PublishedAt,
        byte[] RowVersion,
        int ApprovalCount);

    private static async Task<GradeSheetSnapshot>
        GetSnapshotAsync(
            SIMSDbContext context)
    {
        var sheet =
            await context.GradeSheets
                .AsNoTracking()
                .SingleAsync(x =>
                    x.GradeSheetId ==
                    TestGradeSheetId);

        var approvalCount =
            await context.ApprovalRecords
                .AsNoTracking()
                .CountAsync(x =>
                    x.GradeSheetId ==
                    TestGradeSheetId);

        return new GradeSheetSnapshot(
            sheet.Status,
            sheet.SubmittedAt,
            sheet.ApprovedAt,
            sheet.PublishedAt,
            sheet.RowVersion.ToArray(),
            approvalCount);
    }

    // ==========================================
    // 6. COMPARE DATABASE SNAPSHOTS
    // ==========================================

    private static void AssertSameSnapshot(
        GradeSheetSnapshot expected,
        GradeSheetSnapshot actual)
    {
        Assert.Equal(
            expected.Status,
            actual.Status);

        Assert.Equal(
            expected.SubmittedAt,
            actual.SubmittedAt);

        Assert.Equal(
            expected.ApprovedAt,
            actual.ApprovedAt);

        Assert.Equal(
            expected.PublishedAt,
            actual.PublishedAt);

        Assert.Equal(
            expected.RowVersion,
            actual.RowVersion);

        Assert.Equal(
            expected.ApprovalCount,
            actual.ApprovalCount);
    }

    // ==========================================
    // TC01 + TC02
    //
    // PRODUCTION TRANSACTION ROLLBACK
    // ==========================================

    [Theory]
    [InlineData(
        "Approved",
        "Grades verified successfully.")]
    [InlineData(
        "Returned",
        "Please correct the final exam scores.")]
    public async Task ApprovalFailureRollsBackAllChanges(
        string decision,
        string reason)
    {
        // ======================================
        // A. CREATE DATABASE OPTIONS
        // ======================================

        var options = CreateOptions();

        // ======================================
        // B. READ BASELINE
        // ======================================

        GradeSheetSnapshot baseline;

        await using (var baselineContext =
            new SIMSDbContext(options))
        {
            await VerifyDatabaseAsync(
                baselineContext);

            baseline =
                await GetSnapshotAsync(
                    baselineContext);

            Assert.Equal(
                "Draft",
                baseline.Status);

            // Verify that the test user exists.

            var gradeRepository =
                new GradeRepository(
                    baselineContext);

            var userExists =
                await gradeRepository
                    .UserAccountExistsAsync(
                        TestUserId);

            Assert.True(
                userExists,
                "Test user must exist.");
        }

        // ======================================
        // C. CREATE PRODUCTION TRANSACTION
        // ======================================

        await using (var context =
            new SIMSDbContext(options))
        {
            await VerifyDatabaseAsync(context);

            // This is the REAL production class,
            // not a mock or DispatchProxy.

            var gradeTransaction =
                new GradeTransaction(context);

            var approvalRepository =
                new GradeApprovalRecordRepository(
                    context);

            // ==================================
            // D. EXECUTE REAL TRANSACTION
            // ==================================

            var exception =
                await Assert.ThrowsAsync<
                    ForcedRollbackException>(
                    () => gradeTransaction.ExecuteAsync(
                        TestGradeSheetId,
                        async ct =>
                        {
                            // ==================
                            // 1. LOAD GRADE SHEET
                            // ==================

                            var sheet =
                                await context.GradeSheets
                                    .SingleAsync(
                                        x => x.GradeSheetId ==
                                            TestGradeSheetId,
                                        ct);

                            Assert.Equal(
                                "Draft",
                                sheet.Status);

                            // ==================
                            // 2. SIMULATE SUBMIT
                            // ==================

                            sheet.Status =
                                "Submitted";

                            sheet.SubmittedAt =
                                DateTime.UtcNow;

                            await context
                                .SaveChangesAsync(ct);

                            // ==================
                            // 3. APPLY DECISION
                            // ==================

                            var decidedAt =
                                DateTime.UtcNow;

                            sheet.Status = decision;

                            if (decision == "Approved")
                            {
                                sheet.ApprovedAt =
                                    decidedAt;
                            }
                            else
                            {
                                sheet.ApprovedAt =
                                    null;
                            }

                            // ==================
                            // 4. ADD APPROVAL
                            // ==================

                            var approvalRecord =
                                new ApprovalRecord
                                {
                                    GradeSheetId =
                                        TestGradeSheetId,

                                    DecidedBy =
                                        TestUserId,

                                    Decision =
                                        decision,

                                    Reason =
                                        reason,

                                    DecidedAt =
                                        decidedAt
                                };

                            await approvalRepository
                                .AddAsync(
                                    approvalRecord,
                                    ct);

                            // ==================
                            // 5. SAVE TO SQL
                            // ==================

                            await context
                                .SaveChangesAsync(ct);

                            // ==================
                            // 6. VERIFY SQL DATA
                            // ==================

                            context.ChangeTracker.Clear();

                            var storedSheet =
                                await context.GradeSheets
                                    .AsNoTracking()
                                    .SingleAsync(
                                        x => x.GradeSheetId ==
                                            TestGradeSheetId,
                                        ct);

                            Assert.Equal(
                                decision,
                                storedSheet.Status);

                            var records =
                                await approvalRepository
                                    .GetByGradeSheetIdAsync(
                                        TestGradeSheetId,
                                        ct);

                            Assert.Equal(
                                baseline.ApprovalCount + 1,
                                records.Count);

                            var storedRecord =
                                Assert.Single(
                                    records,
                                    x => x.ApprovalRecordId ==
                                        approvalRecord
                                            .ApprovalRecordId);

                            Assert.Equal(
                                decision,
                                storedRecord.Decision);

                            Assert.Equal(
                                reason,
                                storedRecord.Reason);

                            Assert.Equal(
                                TestUserId,
                                storedRecord.DecidedBy);

                            // ==================
                            // 7. FORCE FAILURE
                            // ==================

                            // This exception happens
                            // after SQL SaveChanges,
                            // but before transaction
                            // CommitAsync.

                            bool forceRollback = true;

                            if (forceRollback)
                            {
                                throw new
                                    ForcedRollbackException();
                            }

                            return true;
                        }));

            Assert.Equal(
                "Forced rollback for testing.",
                exception.Message);
        }

        // ======================================
        // E. VERIFY AUTOMATIC ROLLBACK
        // ======================================

        await using (var verifyContext =
            new SIMSDbContext(options))
        {
            await VerifyDatabaseAsync(
                verifyContext);

            var restoredSnapshot =
                await GetSnapshotAsync(
                    verifyContext);

            AssertSameSnapshot(
                baseline,
                restoredSnapshot);
        }

        Console.WriteLine(
            $"PASS: Production GradeTransaction " +
            $"rolled back {decision} and " +
            "ApprovalRecord together.");
    }

    // ==========================================
    // TC03: SUCCESSFUL READ-ONLY COMMIT
    // ==========================================

    [Fact]
    public async Task SuccessfulTransactionCompletesNormally()
    {
        var options = CreateOptions();

        await using var context =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(context);

        var baseline =
            await GetSnapshotAsync(context);

        var gradeTransaction =
            new GradeTransaction(context);

        // The callback only reads data.
        // The production transaction commits
        // without changing test records.

        var result =
            await gradeTransaction.ExecuteAsync(
                TestGradeSheetId,
                async ct =>
                {
                    var sheet =
                        await context.GradeSheets
                            .AsNoTracking()
                            .SingleAsync(
                                x => x.GradeSheetId ==
                                    TestGradeSheetId,
                                ct);

                    return sheet.Status == "Draft";
                });

        Assert.True(result);

        var after =
            await GetSnapshotAsync(context);

        AssertSameSnapshot(
            baseline,
            after);

        Console.WriteLine(
            "PASS: Production GradeTransaction " +
            "completed successfully.");
    }
}
