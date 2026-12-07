
using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;

using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeServiceApprovalSqlIntegrationTests
{
    // ==========================================
    // 1. TEST DATABASE SETTINGS
    // ==========================================

    private const string DatabaseName =
        "SIMS_Concurrency_Test";

    private const int GradeSheetId = 1;

    private const int UserId = 1;

    // ==========================================
    // 2. TEST PROXY
    // ==========================================

    public class TestProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?>?
            Handler
        { get; set; }

        protected override object? Invoke(
            MethodInfo? method,
            object?[]? args)
        {
            if (method == null || Handler == null)
            {
                throw new InvalidOperationException(
                    "Test proxy is not configured.");
            }

            return Handler(method, args);
        }
    }

    private static T CreateProxy<T>(
        Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        var proxy =
            DispatchProxy.Create<T, TestProxy>();

        ((TestProxy)(object)proxy).Handler =
            handler;

        return proxy;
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
                DatabaseName,
                StringComparison.OrdinalIgnoreCase),
            "Only SIMS_Concurrency_Test is allowed.");

        return new DbContextOptionsBuilder<SIMSDbContext>()
            .UseSqlServer(connectionString)
            .Options;
    }

    // ==========================================
    // 4. VERIFY ACTUAL DATABASE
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
            DatabaseName,
            actualDatabase);
    }

    // ==========================================
    // 5. CREATE REAL GRADE SERVICE
    // ==========================================

    private static GradeService CreateService(
        SIMSDbContext context)
    {
        // Real EF Core GradeRepository.

        var gradeRepository =
            new GradeRepository(context);

        // Real ApprovalRecord Repository.

        var approvalRepository =
            new GradeApprovalRecordRepository(context);

        // ======================================
        // UNIT OF WORK PROXY
        // ======================================

        // This proxy calls the real EF Core
        // SaveChangesAsync method.

        var unitOfWork =
            CreateProxy<IUnitOfWork>(
                (method, args) =>
                {
                    if (method.Name !=
                        "SaveChangesAsync")
                    {
                        throw new InvalidOperationException(
                            "Unexpected UnitOfWork call: " +
                            method.Name);
                    }

                    var cancellationToken =
                        args?
                            .OfType<CancellationToken>()
                            .FirstOrDefault()
                        ?? CancellationToken.None;

                    var saveTask =
                        context.SaveChangesAsync(
                            cancellationToken);

                    if (method.ReturnType ==
                        typeof(Task<int>))
                    {
                        return saveTask;
                    }

                    if (method.ReturnType ==
                        typeof(Task))
                    {
                        return (Task)saveTask;
                    }

                    throw new InvalidOperationException(
                        "Unexpected SaveChanges return type.");
                });

        // ======================================
        // TEST TRANSACTION PROXY
        // ======================================

        // The external SQL transaction is
        // created by the integration test.
        //
        // The callback executes within
        // that existing transaction.
        //
        // This does not test the production
        // GradeTransaction implementation.

        var transaction =
            CreateProxy<IGradeTransaction>(
                (method, args) =>
                {
                    if (method.Name != "ExecuteAsync")
                    {
                        throw new InvalidOperationException(
                            "Unexpected transaction call.");
                    }

                    var callback = args?
                        .OfType<Delegate>()
                        .FirstOrDefault();

                    if (callback == null)
                    {
                        throw new InvalidOperationException(
                            "Transaction callback missing.");
                    }

                    var cancellationToken =
                        args?
                            .OfType<CancellationToken>()
                            .FirstOrDefault()
                        ?? CancellationToken.None;

                    return callback.DynamicInvoke(
                        cancellationToken);
                });

        // ======================================
        // READINESS REPOSITORY PROXY
        // ======================================

        // Approval must not perform
        // submission-readiness checks again.

        var readinessRepository =
            CreateProxy<
                IGradeSheetSubmissionReadinessRepository>(
                (method, args) =>
                {
                    throw new InvalidOperationException(
                        "Readiness check is not expected " +
                        "during approval.");
                });

        // ======================================
        // CREATE GRADE SERVICE
        // ======================================

        return new GradeService(
            gradeRepository,
            unitOfWork,
            transaction,
            readinessRepository,
            approvalRepository);
    }

    // ==========================================
    // 6. APPROVAL SQL INTEGRATION TESTS
    // ==========================================

    [Theory]
    [InlineData(
        "Approved",
        "Grades verified successfully.")]
    [InlineData(
        "Returned",
        "Please correct the final exam scores.")]
    public async Task ApprovalDecisionPersistsInsideTransactionAndRollsBack(
        string decision,
        string reason)
    {
        // ======================================
        // A. CREATE DATABASE CONTEXT
        // ======================================

        var options = CreateOptions();

        await using var context =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(context);

        // ======================================
        // B. READ BASELINE GRADE SHEET
        // ======================================

        var baselineSheet =
            await context.GradeSheets
                .AsNoTracking()
                .SingleAsync(x =>
                    x.GradeSheetId == GradeSheetId);

        Assert.Equal(
            "Draft",
            baselineSheet.Status);

        var originalStatus =
            baselineSheet.Status;

        var originalSubmittedAt =
            baselineSheet.SubmittedAt;

        var originalApprovedAt =
            baselineSheet.ApprovedAt;

        var originalPublishedAt =
            baselineSheet.PublishedAt;

        var originalRowVersion =
            baselineSheet.RowVersion.ToArray();

        // ======================================
        // C. COUNT ORIGINAL APPROVAL RECORDS
        // ======================================

        var originalRecordCount =
            await context.ApprovalRecords
                .AsNoTracking()
                .CountAsync(x =>
                    x.GradeSheetId == GradeSheetId);

        // ======================================
        // D. VERIFY TEST USER EXISTS
        // ======================================

        // FIX CS1061:
        //
        // Do not access UserAccount.UserAccountId.
        //
        // Use the existing GradeRepository
        // method instead.

        var gradeRepository =
            new GradeRepository(context);

        var userExists =
            await gradeRepository
                .UserAccountExistsAsync(
                    UserId);

        Assert.True(
            userExists,
            "The test user ID must exist " +
            "in SIMS_Concurrency_Test.");

        // ======================================
        // E. BEGIN EXTERNAL SQL TRANSACTION
        // ======================================

        await using (
            var sqlTransaction =
                await context.Database
                    .BeginTransactionAsync())
        {
            try
            {
                // ==============================
                // F. PREPARE SUBMITTED SHEET
                // ==============================

                var sheet =
                    await context.GradeSheets
                        .SingleAsync(x =>
                            x.GradeSheetId ==
                            GradeSheetId);

                sheet.Status = "Submitted";

                sheet.SubmittedAt =
                    DateTime.UtcNow;

                await context.SaveChangesAsync();

                // Remove tracked instances to
                // avoid entity tracking conflicts.

                context.ChangeTracker.Clear();

                // ==============================
                // G. RELOAD SUBMITTED SHEET
                // ==============================

                var submittedSheet =
                    await context.GradeSheets
                        .AsNoTracking()
                        .SingleAsync(x =>
                            x.GradeSheetId ==
                            GradeSheetId);

                Assert.Equal(
                    "Submitted",
                    submittedSheet.Status);

                // ==============================
                // H. CREATE REAL SERVICE
                // ==============================

                var service =
                    CreateService(context);

                var request =
                    new GradeApprovalDecisionRequest
                    {
                        GradeSheetId =
                            GradeSheetId,

                        Decision =
                            decision,

                        Reason =
                            reason,

                        RowVersion =
                            submittedSheet
                                .RowVersion
                                .ToArray()
                    };

                // ==============================
                // I. CALL GRADE SERVICE
                // ==============================

                var result =
                    await service.DecideApprovalAsync(
                        request,
                        UserId);

                Assert.True(result);

                // ==============================
                // J. VERIFY GRADE SHEET
                // ==============================

                context.ChangeTracker.Clear();

                var savedSheet =
                    await context.GradeSheets
                        .AsNoTracking()
                        .SingleAsync(x =>
                            x.GradeSheetId ==
                            GradeSheetId);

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

                // ==============================
                // K. VERIFY APPROVAL RECORD
                // ==============================

                var history =
                    await context.ApprovalRecords
                        .AsNoTracking()
                        .Where(x =>
                            x.GradeSheetId ==
                            GradeSheetId)
                        .OrderByDescending(x =>
                            x.ApprovalRecordId)
                        .ToListAsync();

                Assert.Equal(
                    originalRecordCount + 1,
                    history.Count);

                var savedRecord =
                    history[0];

                Assert.Equal(
                    decision,
                    savedRecord.Decision);

                Assert.Equal(
                    reason,
                    savedRecord.Reason);

                Assert.Equal(
                    UserId,
                    savedRecord.DecidedBy);

                Assert.Equal(
                    GradeSheetId,
                    savedRecord.GradeSheetId);

                // ==============================
                // L. VERIFY TIMESTAMP
                // ==============================

                Assert.True(
                    savedRecord.DecidedAt >
                    DateTime.MinValue);

                if (decision == "Approved")
                {
                    Assert.Equal(
                        savedSheet.ApprovedAt,
                        (DateTime?)savedRecord.DecidedAt);
                }
            }
            finally
            {
                // ==============================
                // M. ROLLBACK ALL CHANGES
                // ==============================

                await sqlTransaction.RollbackAsync();
            }
        }

        // ======================================
        // N. VERIFY DATABASE RESTORATION
        // ======================================

        await using var verifyContext =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(verifyContext);

        var restoredSheet =
            await verifyContext.GradeSheets
                .AsNoTracking()
                .SingleAsync(x =>
                    x.GradeSheetId == GradeSheetId);

        Assert.Equal(
            originalStatus,
            restoredSheet.Status);

        Assert.Equal(
            originalSubmittedAt,
            restoredSheet.SubmittedAt);

        Assert.Equal(
            originalApprovedAt,
            restoredSheet.ApprovedAt);

        Assert.Equal(
            originalPublishedAt,
            restoredSheet.PublishedAt);

        Assert.True(
            originalRowVersion.SequenceEqual(
                restoredSheet.RowVersion));

        // ======================================
        // O. VERIFY APPROVAL HISTORY ROLLBACK
        // ======================================

        var restoredRecordCount =
            await verifyContext.ApprovalRecords
                .AsNoTracking()
                .CountAsync(x =>
                    x.GradeSheetId ==
                    GradeSheetId);

        Assert.Equal(
            originalRecordCount,
            restoredRecordCount);

        Console.WriteLine(
            $"PASS: GradeService {decision} " +
            "updated GradeSheet and ApprovalRecord. " +
            "SQL transaction rolled back.");
    }
}
