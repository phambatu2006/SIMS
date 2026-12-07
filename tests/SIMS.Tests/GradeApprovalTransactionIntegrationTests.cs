
using System;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Domain.Grading;
using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeApprovalTransactionIntegrationTests
{
    // ==========================================
    // 1. TEST DATABASE CONFIGURATION
    // ==========================================

    private const string TestDatabase =
        "SIMS_Concurrency_Test";

    private const int TestGradeSheetId = 1;

    private const int TestUserId = 1;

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
            "This test can only use SIMS_Concurrency_Test.");

        return new DbContextOptionsBuilder<SIMSDbContext>()
            .UseSqlServer(connectionString)
            .Options;
    }

    // ==========================================
    // 2. VERIFY DATABASE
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
    // 3. APPROVAL TRANSACTION TESTS
    // ==========================================

    [Theory]
    [InlineData(
        "Approved",
        "Grades have been verified.")]
    [InlineData(
        "Returned",
        "Some scores require correction.")]
    public async Task ApprovalDecisionAndHistoryRollbackTogether(
        string decision,
        string reason)
    {
        // ======================================
        // A. CREATE OPTIONS
        // ======================================

        var options = CreateOptions();

        string originalStatus;

        DateTime? originalSubmittedAt;

        DateTime? originalApprovedAt;

        byte[] originalRowVersion;

        int originalHistoryCount;

        // ======================================
        // B. READ ORIGINAL DATABASE STATE
        // ======================================

        await using (var baselineContext =
            new SIMSDbContext(options))
        {
            await VerifyDatabaseAsync(
                baselineContext);

            var sheet =
                await baselineContext.GradeSheets
                    .AsNoTracking()
                    .SingleAsync(x =>
                        x.GradeSheetId ==
                        TestGradeSheetId);

            originalStatus = sheet.Status;

            originalSubmittedAt =
                sheet.SubmittedAt;

            originalApprovedAt =
                sheet.ApprovedAt;

            originalRowVersion =
                sheet.RowVersion.ToArray();

            originalHistoryCount =
                await baselineContext.ApprovalRecords
                    .AsNoTracking()
                    .CountAsync(x =>
                        x.GradeSheetId ==
                        TestGradeSheetId);
        }

        // Do not modify unexpected test data.

        Assert.Equal(
            "Draft",
            originalStatus);

        // ======================================
        // C. BEGIN SQL TRANSACTION
        // ======================================

        await using (var context =
            new SIMSDbContext(options))
        {
            await VerifyDatabaseAsync(context);

            await using var transaction =
                await context.Database
                    .BeginTransactionAsync();

            var sheet =
                await context.GradeSheets
                    .SingleAsync(x =>
                        x.GradeSheetId ==
                        TestGradeSheetId);

            // ==================================
            // D. SIMULATE SUBMISSION
            // ==================================

            sheet.Status = "Submitted";

            sheet.SubmittedAt =
                DateTime.UtcNow;

            await context.SaveChangesAsync();

            Assert.Equal(
                "Submitted",
                sheet.Status);

            // ==================================
            // E. APPLY APPROVAL DECISION
            // ==================================

            var decidedAt = DateTime.UtcNow;

            sheet.Status = decision;

            if (decision == "Approved")
            {
                sheet.ApprovedAt = decidedAt;
            }
            else
            {
                sheet.ApprovedAt = null;
            }

            // ==================================
            // F. CREATE APPROVAL REPOSITORY
            // ==================================

            var repository =
                new GradeApprovalRecordRepository(
                    context);

            // ==================================
            // G. CREATE APPROVAL RECORD
            // ==================================

            var record = new ApprovalRecord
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

            await repository.AddAsync(record);

            // ==================================
            // H. SAVE CHANGES
            // ==================================

            await context.SaveChangesAsync();

            // ==================================
            // I. VERIFY GRADE SHEET
            // ==================================

            var savedSheet =
                await context.GradeSheets
                    .AsNoTracking()
                    .SingleAsync(x =>
                        x.GradeSheetId ==
                        TestGradeSheetId);

            Assert.Equal(
                decision,
                savedSheet.Status);

            if (decision == "Approved")
            {
                Assert.NotNull(
                    savedSheet.ApprovedAt);
            }
            else
            {
                Assert.Null(
                    savedSheet.ApprovedAt);
            }

            // ==================================
            // J. VERIFY APPROVAL HISTORY
            // ==================================

            var history =
                await repository
                    .GetByGradeSheetIdAsync(
                        TestGradeSheetId);

            Assert.Equal(
                originalHistoryCount + 1,
                history.Count);

            var savedRecord =
                Assert.Single(
                    history,
                    x => x.ApprovalRecordId ==
                        record.ApprovalRecordId);

            Assert.Equal(
                decision,
                savedRecord.Decision);

            Assert.Equal(
                reason,
                savedRecord.Reason);

            Assert.Equal(
                TestUserId,
                savedRecord.DecidedBy);

            // ==================================
            // K. ROLLBACK TRANSACTION
            // ==================================

            await transaction.RollbackAsync();

            // If an assertion fails earlier,
            // disposing an uncommitted transaction
            // also rolls back the changes.
        }

        // ======================================
        // L. VERIFY DATABASE AFTER ROLLBACK
        // ======================================

        await using (var verifyContext =
            new SIMSDbContext(options))
        {
            await VerifyDatabaseAsync(
                verifyContext);

            var restoredSheet =
                await verifyContext.GradeSheets
                    .AsNoTracking()
                    .SingleAsync(x =>
                        x.GradeSheetId ==
                        TestGradeSheetId);

            Assert.Equal(
                originalStatus,
                restoredSheet.Status);

            Assert.Equal(
                originalSubmittedAt,
                restoredSheet.SubmittedAt);

            Assert.Equal(
                originalApprovedAt,
                restoredSheet.ApprovedAt);

            Assert.True(
                originalRowVersion.SequenceEqual(
                    restoredSheet.RowVersion));

            var restoredHistoryCount =
                await verifyContext.ApprovalRecords
                    .AsNoTracking()
                    .CountAsync(x =>
                        x.GradeSheetId ==
                        TestGradeSheetId);

            Assert.Equal(
                originalHistoryCount,
                restoredHistoryCount);
        }

        Console.WriteLine(
            $"PASSED: {decision} and ApprovalRecord " +
            "rolled back together.");
    }
}
