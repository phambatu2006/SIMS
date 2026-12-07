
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

using Xunit;

namespace SIMS.Tests;

public sealed class GradeServiceApprovalConcurrencyTests
{
    // ==========================================
    // 1. TEST DATABASE SETTINGS
    // ==========================================

    private const string DatabaseName =
        "SIMS_Concurrency_Test";

    private const int TestGradeSheetId = 1;

    private const int TestUserId = 1;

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
                    "Unexpected dependency call.");
            }

            return Handler(method, args);
        }
    }

    private static T CreateProxy<T>(
        Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        var proxy = DispatchProxy.Create<T, TestProxy>();

        ((TestProxy)(object)proxy).Handler =
            handler;

        return proxy;
    }

    // ==========================================
    // 3. DATABASE CONFIGURATION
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
            "Only SIMS_Concurrency_Test is permitted.");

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
        var databaseName =
            await context.Database
                .SqlQueryRaw<string>(
                    """
                    SELECT CAST(
                        DB_NAME() AS nvarchar(128)
                    ) AS Value
                    """)
                .SingleAsync();

        Assert.Equal(DatabaseName, databaseName);
    }

    // ==========================================
    // 5. CREATE SERVICE WITH REAL REPOSITORIES
    // ==========================================

    private static GradeService CreateService(
        SIMSDbContext context)
    {
        var gradeRepository =
            new GradeRepository(context);

        var approvalRepository =
            new GradeApprovalRecordRepository(context);

        // These tests must reject the operation
        // before any database write.

        var unitOfWork =
            CreateProxy<IUnitOfWork>(
                (method, args) =>
                {
                    throw new InvalidOperationException(
                        "SaveChanges must not be called " +
                        "for a rejected approval.");
                });

        // Execute the GradeService callback.
        // No SQL transaction is needed here
        // because both tests are read-only.

        var transaction =
            CreateProxy<IGradeTransaction>(
                (method, args) =>
                {
                    if (method.Name != "ExecuteAsync")
                    {
                        throw new InvalidOperationException(
                            "Unexpected transaction method.");
                    }

                    var callback = args?
                        .OfType<Delegate>()
                        .FirstOrDefault();

                    if (callback == null)
                    {
                        throw new InvalidOperationException(
                            "Missing transaction callback.");
                    }

                    var cancellationToken = args?
                        .OfType<CancellationToken>()
                        .FirstOrDefault()
                        ?? CancellationToken.None;

                    return callback.DynamicInvoke(
                        cancellationToken);
                });

        var readinessRepository =
            CreateProxy<
                IGradeSheetSubmissionReadinessRepository>(
                (method, args) =>
                {
                    throw new InvalidOperationException(
                        "Readiness repository must not " +
                        "be called for approval.");
                });

        return new GradeService(
            gradeRepository,
            unitOfWork,
            transaction,
            readinessRepository,
            approvalRepository);
    }

    // ==========================================
    // 6. SHARED TEST EXECUTION
    // ==========================================

    private static async Task
        RunRejectedApprovalTestAsync(
            bool useInvalidRowVersion)
    {
        var options = CreateOptions();

        await using var context =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(context);

        // Read the real GradeSheet snapshot.

        var originalSheet =
            await context.GradeSheets
                .AsNoTracking()
                .SingleAsync(x =>
                    x.GradeSheetId == TestGradeSheetId);

        Assert.Equal("Draft", originalSheet.Status);

        Assert.NotNull(originalSheet.RowVersion);

        Assert.Equal(8, originalSheet.RowVersion.Length);

        var originalRowVersion =
            originalSheet.RowVersion.ToArray();

        var originalStatus =
            originalSheet.Status;

        var originalSubmittedAt =
            originalSheet.SubmittedAt;

        var originalApprovedAt =
            originalSheet.ApprovedAt;

        var originalRecordCount =
            await context.ApprovalRecords
                .AsNoTracking()
                .CountAsync(x =>
                    x.GradeSheetId == TestGradeSheetId);

        // Prepare the request version.

        var requestRowVersion =
            originalRowVersion.ToArray();

        if (useInvalidRowVersion)
        {
            // Change one byte to guarantee that
            // the submitted snapshot differs.

            requestRowVersion[0] ^= 0xFF;
        }

        var request =
            new GradeApprovalDecisionRequest
            {
                GradeSheetId = TestGradeSheetId,
                Decision = "Approved",
                Reason = "Verification test.",
                RowVersion = requestRowVersion
            };

        var service = CreateService(context);

        // Expect a validation error:
        //
        // TC01: RowVersion mismatch.
        // TC02: Invalid Draft -> Approved transition.

        var exception =
            await Assert.ThrowsAsync<
                ValidationException>(
                () => service.DecideApprovalAsync(
                    request,
                    TestUserId));

        if (useInvalidRowVersion)
        {
            Assert.Contains(
                "modified",
                exception.Message,
                StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            Assert.Contains(
                "transition",
                exception.Message,
                StringComparison.OrdinalIgnoreCase);
        }

        // ======================================
        // VERIFY NO DATABASE CHANGES
        // ======================================

        await using var verifyContext =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(verifyContext);

        var currentSheet =
            await verifyContext.GradeSheets
                .AsNoTracking()
                .SingleAsync(x =>
                    x.GradeSheetId == TestGradeSheetId);

        Assert.Equal(
            originalStatus,
            currentSheet.Status);

        Assert.Equal(
            originalSubmittedAt,
            currentSheet.SubmittedAt);

        Assert.Equal(
            originalApprovedAt,
            currentSheet.ApprovedAt);

        Assert.True(
            originalRowVersion.SequenceEqual(
                currentSheet.RowVersion));

        var currentRecordCount =
            await verifyContext.ApprovalRecords
                .AsNoTracking()
                .CountAsync(x =>
                    x.GradeSheetId == TestGradeSheetId);

        Assert.Equal(
            originalRecordCount,
            currentRecordCount);
    }

    // ==========================================
    // TC01: STALE ROWVERSION
    // ==========================================

    [Fact]
    public async Task StaleRowVersion_IsRejectedByService()
    {
        await RunRejectedApprovalTestAsync(
            useInvalidRowVersion: true);
    }

    // ==========================================
    // TC02: INVALID WORKFLOW TRANSITION
    // ==========================================

    [Fact]
    public async Task DraftSheet_ApprovalIsRejectedByService()
    {
        await RunRejectedApprovalTestAsync(
            useInvalidRowVersion: false);
    }
}
