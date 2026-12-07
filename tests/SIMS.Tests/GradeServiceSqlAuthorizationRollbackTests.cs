
using System;
using System.ComponentModel.DataAnnotations;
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

using SIMS.Domain.Grading;

using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;
using SIMS.Infrastructure.Transactions;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeServiceSqlAuthorizationRollbackTests
{
    // ==========================================
    // 1. SQL TEST SETTINGS
    // ==========================================

    private const string TestDatabase =
        "SIMS_Concurrency_Test";

    private const int TestGradeSheetId = 1;
    private const int TestUserId = 1;

    // ==========================================
    // 2. GENERIC TEST PROXY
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
        var instance =
            DispatchProxy.Create<T, TestProxy>();

        ((TestProxy)(object)instance).Handler =
            handler;

        return instance;
    }

    // ==========================================
    // 3. AUTHORIZATION CONTEXT PROVIDER
    // ==========================================

    // This test provider supplies a controlled
    // authorization context.
    //
    // It replaces HTTP authentication only
    // for this integration test.
    //
    // GradeRepository, GradeTransaction
    // and database access remain real.

    private sealed class TestAuthorizationProvider
        : IGradeAuthorizationContextProvider
    {
        private readonly GradeAuthorizationContext
            _context;

        public TestAuthorizationProvider(
            GradeAuthorizationContext context)
        {
            _context = context
                ?? throw new ArgumentNullException(
                    nameof(context));
        }

        public Task<GradeAuthorizationContext>
            GetCurrentAsync(
                CancellationToken cancellationToken =
                    default)
        {
            cancellationToken
                .ThrowIfCancellationRequested();

            return Task.FromResult(_context);
        }
    }

    // ==========================================
    // 4. CREATE DATABASE OPTIONS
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
            "Only SIMS_Concurrency_Test is permitted.");

        return new DbContextOptionsBuilder<SIMSDbContext>()
            .UseSqlServer(connectionString)
            .Options;
    }

    // ==========================================
    // 5. VERIFY DATABASE IDENTITY
    // ==========================================

    private static async Task VerifyDatabaseAsync(
        SIMSDbContext context)
    {
        var name =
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
            name);
    }

    // ==========================================
    // 6. DATABASE SNAPSHOT
    // ==========================================

    private sealed record DatabaseSnapshot(
        string Status,
        DateTime? SubmittedAt,
        DateTime? ApprovedAt,
        DateTime? PublishedAt,
        byte[] RowVersion,
        int ApprovalCount,
        int ChangeHistoryCount);

    private static async Task<DatabaseSnapshot>
        ReadSnapshotAsync(
            DbContextOptions<SIMSDbContext> options)
    {
        await using var context =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(context);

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

        var historyCount =
            await context.Set<GradeChangeHistory>()
                .AsNoTracking()
                .CountAsync();

        return new DatabaseSnapshot(
            sheet.Status,
            sheet.SubmittedAt,
            sheet.ApprovedAt,
            sheet.PublishedAt,
            sheet.RowVersion.ToArray(),
            approvalCount,
            historyCount);
    }

    // ==========================================
    // 7. COMPARE DATABASE SNAPSHOTS
    // ==========================================

    private static void AssertUnchanged(
        DatabaseSnapshot before,
        DatabaseSnapshot after)
    {
        Assert.Equal(
            before.Status,
            after.Status);

        Assert.Equal(
            before.SubmittedAt,
            after.SubmittedAt);

        Assert.Equal(
            before.ApprovedAt,
            after.ApprovedAt);

        Assert.Equal(
            before.PublishedAt,
            after.PublishedAt);

        Assert.True(
            before.RowVersion.SequenceEqual(
                after.RowVersion),
            "GradeSheet RowVersion changed.");

        Assert.Equal(
            before.ApprovalCount,
            after.ApprovalCount);

        Assert.Equal(
            before.ChangeHistoryCount,
            after.ChangeHistoryCount);
    }

    // ==========================================
    // 8. CREATE REAL GRADE SERVICE
    // ==========================================

    private static GradeService CreateService(
        SIMSDbContext context,
        GradeAuthorizationContext authContext)
    {
        // Real SQL-backed repositories.

        var gradeRepository =
            new GradeRepository(context);

        var approvalRepository =
            new GradeApprovalRecordRepository(context);

        var ownershipRepository =
            new GradeOwnershipRepository(context);

        // Real SQL Server transaction.
        //
        // The transaction manages its own
        // commit/rollback lifecycle.

        var gradeTransaction =
            new GradeTransaction(context);

        // Authorization uses the real
        // operation policy and ownership
        // repository.

        var operationAuthorization =
            new GradeOperationAuthorizationService(
                ownershipRepository);

        var contextProvider =
            new TestAuthorizationProvider(
                authContext);

        // Fail immediately if unauthorized
        // execution reaches SaveChangesAsync.

        var unitOfWork =
            CreateProxy<IUnitOfWork>(
                (method, args) =>
                {
                    throw new InvalidOperationException(
                        "Unauthorized operation reached " +
                        "UnitOfWork." + method.Name);
                });

        // Submission readiness must not
        // be required to reject a user who
        // fails authorization.

        var readinessRepository =
            CreateProxy<
                IGradeSheetSubmissionReadinessRepository>(
                (method, args) =>
                {
                    throw new InvalidOperationException(
                        "Readiness repository was called " +
                        "before authorization completed.");
                });

        return new GradeService(
            gradeRepository,
            unitOfWork,
            gradeTransaction,
            readinessRepository,
            approvalRepository,
            contextProvider,
            operationAuthorization);
    }

    // ==========================================
    // 9. ASSERT AUTHORIZATION DENIED
    // ==========================================

    private static async Task
        VerifyDeniedSubmissionAsync(
            GradeAuthorizationContext authContext,
            int performedByUserId)
    {
        var options = CreateOptions();

        // Read a baseline using a separate
        // database context.

        var before =
            await ReadSnapshotAsync(options);

        // This test uses the existing
        // GradeSheet in the isolated database.

        Assert.Equal(
            GradeSheetWorkflow.Draft,
            before.Status);

        await using (
            var context = new SIMSDbContext(options))
        {
            await VerifyDatabaseAsync(context);

            var service =
                CreateService(
                    context,
                    authContext);

            var request =
                new ChangeGradeSheetStatusRequest
                {
                    GradeSheetId =
                        TestGradeSheetId,

                    Status =
                        GradeSheetWorkflow.Submitted,

                    RowVersion =
                        before.RowVersion.ToArray()
                };

            // Authorization must reject
            // the operation before any
            // database changes can be saved.

            await Assert.ThrowsAsync<
                UnauthorizedAccessException>(
                () =>
                    service.ChangeSheetStatusAsync(
                        request,
                        performedByUserId));
        }

        // The service context and SQL
        // transaction have been disposed.
        //
        // Verify persisted database state
        // using a fresh context.

        var after =
            await ReadSnapshotAsync(options);

        AssertUnchanged(before, after);
    }

    // ==========================================
    // TC01: ANONYMOUS USER
    // ==========================================

    [Fact]
    public async Task AnonymousUser_CannotSubmitToSql()
    {
        var context =
            new GradeAuthorizationContext(
                userId: 0,
                isAuthenticated: false,
                roles: new[] { "Administrator" },
                permissions: new[]
                {
                    GradePermissions.Submit
                });

        await VerifyDeniedSubmissionAsync(
            context,
            performedByUserId: TestUserId);
    }

    // ==========================================
    // TC02: FORGED USER ID
    // ==========================================

    [Fact]
    public async Task ForgedUserId_CannotSubmitToSql()
    {
        var context =
            new GradeAuthorizationContext(
                userId: TestUserId,
                isAuthenticated: true,
                roles: new[] { "Administrator" },
                permissions: new[]
                {
                    GradePermissions.Submit
                });

        await VerifyDeniedSubmissionAsync(
            context,
            performedByUserId: 99);
    }

    // ==========================================
    // TC03: STUDENT CANNOT SUBMIT
    // ==========================================

    [Fact]
    public async Task Student_CannotSubmitToSql()
    {
        var context =
            new GradeAuthorizationContext(
                userId: TestUserId,
                isAuthenticated: true,
                roles: new[] { "Student" },
                permissions: new[]
                {
                    GradePermissions.Submit
                });

        await VerifyDeniedSubmissionAsync(
            context,
            performedByUserId: TestUserId);
    }

    // ==========================================
    // TC04: ADMIN WITHOUT PERMISSION
    // ==========================================

    [Fact]
    public async Task AdminWithoutPermission_CannotSubmitToSql()
    {
        var context =
            new GradeAuthorizationContext(
                userId: TestUserId,
                isAuthenticated: true,
                roles: new[] { "Administrator" },
                permissions: Array.Empty<string>());

        await VerifyDeniedSubmissionAsync(
            context,
            performedByUserId: TestUserId);
    }
}
