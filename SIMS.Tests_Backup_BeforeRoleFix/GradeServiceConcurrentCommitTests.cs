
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

public sealed class GradeServiceConcurrentCommitTests
{
    // ==========================================
    // 1. TEST CONFIGURATION
    // ==========================================

    private const string TestDatabase =
        "SIMS_Concurrency_Test";

    private const int ReferenceSectionId = 1;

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
                    "Test proxy is not configured.");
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

        Assert.Equal(TestDatabase, databaseName);
    }

    // ==========================================
    // 5. CREATE REAL GRADE SERVICE
    // ==========================================

    private static GradeService CreateService(
        SIMSDbContext context)
    {
        var gradeRepository =
            new GradeRepository(context);

        var approvalRepository =
            new GradeApprovalRecordRepository(context);

        // Real production transaction.

        var transaction =
            new GradeTransaction(context);

        // Delegate UnitOfWork to real EF Core.

        var unitOfWork =
            CreateProxy<IUnitOfWork>(
                (method, args) =>
                {
                    if (method.Name !=
                        "SaveChangesAsync")
                    {
                        throw new InvalidOperationException(
                            "Unexpected UnitOfWork call.");
                    }

                    var token = args?
                        .OfType<CancellationToken>()
                        .FirstOrDefault()
                        ?? CancellationToken.None;

                    var saveTask =
                        context.SaveChangesAsync(token);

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

        // Approval must not run another
        // submission-readiness check.

        var readiness =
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
            readiness,
            approvalRepository);
    }

    // ==========================================
    // 6. CREATE ISOLATED TEST DATA
    // ==========================================

    private static async Task<int>
        CreateTestGradeSheetAsync(
            SIMSDbContext context,
            string sectionCode)
    {
        // Reuse Course, Semester and Lecturer
        // references from the existing test
        // section, without modifying that section.

        var inserted = await context.Database
            .ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO dbo.CourseSection
                (
                    SectionCode,
                    CourseId,
                    SemesterId,
                    LecturerId,
                    Capacity,
                    Status
                )
                SELECT
                    {sectionCode},
                    CourseId,
                    SemesterId,
                    LecturerId,
                    30,
                    'Open'
                FROM dbo.CourseSection
                WHERE SectionId = {ReferenceSectionId};
                """);

        Assert.Equal(1, inserted);

        var sectionId =
            await context.CourseSections
                .AsNoTracking()
                .Where(x =>
                    x.SectionCode == sectionCode)
                .Select(x => x.SectionId)
                .SingleAsync();

        // Create a sheet directly in Submitted
        // state because submission-readiness
        // belongs to a separate workflow test.

        await context.Database
            .ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO dbo.GradeSheet
                (
                    SectionId,
                    Status,
                    SubmittedAt
                )
                VALUES
                (
                    {sectionId},
                    'Submitted',
                    SYSUTCDATETIME()
                );
                """);

        return await context.GradeSheets
            .AsNoTracking()
            .Where(x =>
                x.SectionId == sectionId)
            .Select(x => x.GradeSheetId)
            .SingleAsync();
    }

    // ==========================================
    // 7. CLEAN UP ISOLATED DATA
    // ==========================================

    private static async Task CleanupAsync(
        SIMSDbContext context,
        string sectionCode)
    {
        // Delete only the rows belonging to
        // this test's unique SectionCode.
        //
        // GradeSheetId = 1 is never targeted.

        await context.Database
            .ExecuteSqlInterpolatedAsync(
                $"""
                DELETE ar
                FROM dbo.ApprovalRecord AS ar
                INNER JOIN dbo.GradeSheet AS gs
                    ON gs.GradeSheetId =
                       ar.GradeSheetId
                INNER JOIN dbo.CourseSection AS cs
                    ON cs.SectionId = gs.SectionId
                WHERE cs.SectionCode = {sectionCode};

                DELETE ge
                FROM dbo.GradeEntry AS ge
                INNER JOIN dbo.GradeSheet AS gs
                    ON gs.GradeSheetId =
                       ge.GradeSheetId
                INNER JOIN dbo.CourseSection AS cs
                    ON cs.SectionId = gs.SectionId
                WHERE cs.SectionCode = {sectionCode};

                DELETE gs
                FROM dbo.GradeSheet AS gs
                INNER JOIN dbo.CourseSection AS cs
                    ON cs.SectionId = gs.SectionId
                WHERE cs.SectionCode = {sectionCode};

                DELETE FROM dbo.CourseSection
                WHERE SectionCode = {sectionCode};
                """);
    }

    // ==========================================
    // 8. EXECUTE ONE APPROVAL REQUEST
    // ==========================================

    private static async Task<string>
        ExecuteApprovalAsync(
            GradeService service,
            GradeApprovalDecisionRequest request,
            Task startSignal,
            CancellationToken cancellationToken)
    {
        await startSignal.WaitAsync(
            cancellationToken);

        try
        {
            var result =
                await service.DecideApprovalAsync(
                    request,
                    TestUserId,
                    cancellationToken);

            return result
                ? "Committed"
                : "NotFound";
        }
        catch (ValidationException)
        {
            // A stale RowVersion is expected
            // for the losing request.

            return "Rejected";
        }
    }

    // ==========================================
    // TC01: CONCURRENT APPROVAL COMMIT
    // ==========================================

    [Fact]
    public async Task TwoConcurrentDecisions_OnlyOneCommits()
    {
        var options = CreateOptions();

        var sectionCode =
            "GRC-" + Guid.NewGuid()
                .ToString("N")[..20];

        // ======================================
        // A. CREATE TEST DATABASE RECORDS
        // ======================================

        await using var setupContext =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(setupContext);

        try
        {
            var repository =
                new GradeRepository(setupContext);

            Assert.True(
                await repository
                    .UserAccountExistsAsync(TestUserId),
                "Test UserId = 1 must exist.");

            var gradeSheetId =
                await CreateTestGradeSheetAsync(
                    setupContext,
                    sectionCode);

            var originalSheet =
                await setupContext.GradeSheets
                    .AsNoTracking()
                    .SingleAsync(x =>
                        x.GradeSheetId ==
                        gradeSheetId);

            Assert.Equal(
                "Submitted",
                originalSheet.Status);

            Assert.Equal(
                8,
                originalSheet.RowVersion.Length);

            var originalVersion =
                originalSheet.RowVersion.ToArray();

            // ==================================
            // B. CREATE TWO INDEPENDENT CONTEXTS
            // ==================================

            await using var contextA =
                new SIMSDbContext(options);

            await using var contextB =
                new SIMSDbContext(options);

            var serviceA = CreateService(contextA);
            var serviceB = CreateService(contextB);

            // Both requests use the same
            // original RowVersion.

            var requestA =
                new GradeApprovalDecisionRequest
                {
                    GradeSheetId = gradeSheetId,
                    Decision = "Approved",
                    Reason = "Verified by reviewer A.",
                    RowVersion = originalVersion.ToArray()
                };

            var requestB =
                new GradeApprovalDecisionRequest
                {
                    GradeSheetId = gradeSheetId,
                    Decision = "Returned",
                    Reason = "Correction requested by B.",
                    RowVersion = originalVersion.ToArray()
                };

            // ==================================
            // C. START BOTH APPROVALS
            // ==================================

            var startSignal =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions
                        .RunContinuationsAsynchronously);

            using var timeout =
                new CancellationTokenSource(
                    TimeSpan.FromSeconds(40));

            var taskA = Task.Run(
                () => ExecuteApprovalAsync(
                    serviceA,
                    requestA,
                    startSignal.Task,
                    timeout.Token));

            var taskB = Task.Run(
                () => ExecuteApprovalAsync(
                    serviceB,
                    requestB,
                    startSignal.Task,
                    timeout.Token));

            startSignal.TrySetResult(true);

            var results = await Task.WhenAll(
                taskA,
                taskB);

            // ==================================
            // D. ASSERT ONE SUCCESS
            // ==================================

            Assert.Equal(
                1,
                results.Count(x =>
                    x == "Committed"));

            Assert.Equal(
                1,
                results.Count(x =>
                    x == "Rejected"));

            // ==================================
            // E. VERIFY DATABASE
            // ==================================

            await using var verifyContext =
                new SIMSDbContext(options);

            var savedSheet =
                await verifyContext.GradeSheets
                    .AsNoTracking()
                    .SingleAsync(x =>
                        x.GradeSheetId ==
                        gradeSheetId);

            var records =
                await verifyContext.ApprovalRecords
                    .AsNoTracking()
                    .Where(x =>
                        x.GradeSheetId ==
                        gradeSheetId)
                    .ToListAsync();

            var savedRecord =
                Assert.Single(records);

            Assert.Equal(
                savedSheet.Status,
                savedRecord.Decision);

            if (results[0] == "Committed")
            {
                Assert.Equal(
                    "Approved",
                    savedSheet.Status);
            }
            else
            {
                Assert.Equal(
                    "Returned",
                    savedSheet.Status);
            }

            Assert.False(
                originalVersion.SequenceEqual(
                    savedSheet.RowVersion));

            Assert.Equal(
                TestUserId,
                savedRecord.DecidedBy);

            Console.WriteLine(
                "PASS: Exactly one approval committed.");

            Console.WriteLine(
                "PASS: Competing request was rejected.");

            Console.WriteLine(
                "PASS: Exactly one ApprovalRecord exists.");
        }
        finally
        {
            // ==================================
            // F. CLEAN UP TEST RECORDS
            // ==================================

            await using var cleanupContext =
                new SIMSDbContext(options);

            await VerifyDatabaseAsync(cleanupContext);

            await CleanupAsync(
                cleanupContext,
                sectionCode);
        }

        // ======================================
        // G. VERIFY CLEANUP
        // ======================================

        await using var finalContext =
            new SIMSDbContext(options);

        var remaining =
            await finalContext.CourseSections
                .AsNoTracking()
                .CountAsync(x =>
                    x.SectionCode == sectionCode);

        Assert.Equal(0, remaining);

        Console.WriteLine(
            "PASS: Isolated test data was removed.");
    }
}
