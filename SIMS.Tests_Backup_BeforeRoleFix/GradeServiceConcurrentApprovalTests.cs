
using System;
using System.ComponentModel.DataAnnotations;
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
using SIMS.Infrastructure.Transactions;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeServiceConcurrentApprovalTests
{
    // ==========================================
    // 1. TEST CONFIGURATION
    // ==========================================

    private const string TestDatabase =
        "SIMS_Concurrency_Test";

    private const int TestGradeSheetId = 1;

    private const int TestUserId = 1;

    // ==========================================
    // 2. DEPENDENCY PROXY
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
    // 3. DATABASE OPTIONS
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
            "Only SIMS_Concurrency_Test is allowed.");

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
    // 5. DATABASE SNAPSHOT
    // ==========================================

    private sealed record SheetSnapshot(
        string Status,
        DateTime? SubmittedAt,
        DateTime? ApprovedAt,
        DateTime? PublishedAt,
        byte[] RowVersion,
        int ApprovalCount);

    private static async Task<SheetSnapshot>
        GetSnapshotAsync(SIMSDbContext context)
    {
        var sheet =
            await context.GradeSheets
                .AsNoTracking()
                .SingleAsync(x =>
                    x.GradeSheetId == TestGradeSheetId);

        var approvalCount =
            await context.ApprovalRecords
                .AsNoTracking()
                .CountAsync(x =>
                    x.GradeSheetId == TestGradeSheetId);

        return new SheetSnapshot(
            sheet.Status,
            sheet.SubmittedAt,
            sheet.ApprovedAt,
            sheet.PublishedAt,
            sheet.RowVersion.ToArray(),
            approvalCount);
    }

    private static void AssertSameSnapshot(
        SheetSnapshot expected,
        SheetSnapshot actual)
    {
        Assert.Equal(expected.Status, actual.Status);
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
    // 6. CREATE REAL SERVICE
    // ==========================================

    private static GradeService CreateService(
        SIMSDbContext context)
    {
        var gradeRepository =
            new GradeRepository(context);

        var approvalRepository =
            new GradeApprovalRecordRepository(
                context);

        var transaction =
            new GradeTransaction(context);

        // A stale request must be rejected
        // before SaveChanges is reached.

        var unitOfWork =
            CreateProxy<IUnitOfWork>(
                (method, args) =>
                {
                    throw new InvalidOperationException(
                        "SaveChanges must not be called " +
                        "for a stale approval request.");
                });

        // Approval decisions must not call
        // the submission-readiness repository.

        var readinessRepository =
            CreateProxy<
                IGradeSheetSubmissionReadinessRepository>(
                (method, args) =>
                {
                    throw new InvalidOperationException(
                        "Unexpected readiness check.");
                });

        return new GradeService(
            gradeRepository,
            unitOfWork,
            transaction,
            readinessRepository,
            approvalRepository);
    }

    // ==========================================
    // TC01: LOCK + STALE ROWVERSION
    // ==========================================

    [Fact]
    public async Task ConcurrentStaleApproval_IsRejectedAfterLockRelease()
    {
        var options = CreateOptions();

        // ======================================
        // A. VERIFY INITIAL DATABASE STATE
        // ======================================

        SheetSnapshot baseline;

        await using (var initialContext =
            new SIMSDbContext(options))
        {
            await VerifyDatabaseAsync(
                initialContext);

            baseline =
                await GetSnapshotAsync(
                    initialContext);

            Assert.Equal("Draft", baseline.Status);
            Assert.Equal(8, baseline.RowVersion.Length);
        }

        // ======================================
        // B. CREATE INDEPENDENT DB CONTEXTS
        // ======================================

        await using var contextA =
            new SIMSDbContext(options);

        await using var contextB =
            new SIMSDbContext(options);

        var transactionA =
            new GradeTransaction(contextA);

        var serviceB =
            CreateService(contextB);

        // ======================================
        // C. CREATE STALE REQUEST
        // ======================================

        var staleRowVersion =
            baseline.RowVersion.ToArray();

        // Guarantee that the version differs
        // from the database version.

        staleRowVersion[0] ^= 0xFF;

        var request =
            new GradeApprovalDecisionRequest
            {
                GradeSheetId = TestGradeSheetId,
                Decision = "Approved",
                Reason = "Concurrent test.",
                RowVersion = staleRowVersion
            };

        // ======================================
        // D. COORDINATION SIGNALS
        // ======================================

        var lockAAcquired =
            new TaskCompletionSource<bool>(
                TaskCreationOptions
                    .RunContinuationsAsynchronously);

        var releaseA =
            new TaskCompletionSource<bool>(
                TaskCreationOptions
                    .RunContinuationsAsynchronously);

        var requestBStarted =
            new TaskCompletionSource<bool>(
                TaskCreationOptions
                    .RunContinuationsAsynchronously);

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(25));

        var ct = timeout.Token;

        // ======================================
        // E. TRANSACTION A ACQUIRES LOCK
        // ======================================

        var taskA =
            transactionA.ExecuteAsync(
                TestGradeSheetId,
                async token =>
                {
                    // GradeTransaction has already
                    // acquired sp_getapplock.

                    lockAAcquired.TrySetResult(true);

                    // Keep A open until released.

                    await releaseA.Task.WaitAsync(
                        token);

                    return true;
                },
                ct);

        Task<bool>? taskB = null;

        // ======================================
        // F. START CONCURRENT APPROVAL
        // ======================================

        try
        {
            await lockAAcquired.Task.WaitAsync(
                TimeSpan.FromSeconds(15));

            taskB = Task.Run(
                async () =>
                {
                    requestBStarted.TrySetResult(true);

                    return await serviceB
                        .DecideApprovalAsync(
                            request,
                            TestUserId,
                            ct);
                });

            await requestBStarted.Task.WaitAsync(
                TimeSpan.FromSeconds(5));

            // Give SQL Server time to process
            // the second lock request.

            await Task.Delay(
                TimeSpan.FromMilliseconds(500),
                ct);

            // The approval request must not
            // complete while A holds the lock.

            Assert.False(
                taskB.IsCompleted,
                "Approval request B completed " +
                "while transaction A held the lock.");
        }
        finally
        {
            // Always release transaction A.

            releaseA.TrySetResult(true);
        }

        // ======================================
        // G. COMPLETE TRANSACTION A
        // ======================================

        var resultA =
            await taskA.WaitAsync(
                TimeSpan.FromSeconds(20));

        Assert.True(resultA);

        // ======================================
        // H. VERIFY B REJECTS ROWVERSION
        // ======================================

        Assert.NotNull(taskB);

        var exception =
            await Assert.ThrowsAsync<
                ValidationException>(
                async () =>
                    await taskB!.WaitAsync(
                        TimeSpan.FromSeconds(20)));

        Assert.Contains(
            "modified",
            exception.Message,
            StringComparison.OrdinalIgnoreCase);

        // ======================================
        // I. VERIFY DATABASE UNCHANGED
        // ======================================

        await using var verifyContext =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(verifyContext);

        var after =
            await GetSnapshotAsync(
                verifyContext);

        AssertSameSnapshot(baseline, after);

        Console.WriteLine(
            "PASS: Transaction A held the " +
            "production GradeSheet lock.");

        Console.WriteLine(
            "PASS: Approval request B waited " +
            "for the lock to be released.");

        Console.WriteLine(
            "PASS: GradeService rejected the " +
            "stale RowVersion.");

        Console.WriteLine(
            "PASS: GradeSheet and ApprovalRecord " +
            "remained unchanged.");
    }
}
