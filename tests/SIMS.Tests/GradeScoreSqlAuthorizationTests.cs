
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
using SIMS.Infrastructure.Transactions;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeScoreSqlAuthorizationTests
{
    private const string DatabaseName =
        "SIMS_Concurrency_Test";

    private const long EntryId = 1;
    private const int SheetId = 1;
    private const int UserId = 1;

    // ==========================================
    // 1. TEST PROXY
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

    private static T Proxy<T>(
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
    // 2. TEST AUTHORIZATION PROVIDER
    // ==========================================

    private sealed class TestContextProvider
        : IGradeAuthorizationContextProvider
    {
        private readonly GradeAuthorizationContext
            _context;

        public TestContextProvider(
            GradeAuthorizationContext context)
        {
            _context = context;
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
    // 3. SQL CONNECTION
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

    private static async Task VerifyDatabaseAsync(
        SIMSDbContext db)
    {
        var name = await db.Database
            .SqlQueryRaw<string>(
                """
                SELECT CAST(DB_NAME() AS nvarchar(128))
                    AS Value
                """)
            .SingleAsync();

        Assert.Equal(DatabaseName, name);
    }

    // ==========================================
    // 4. DATABASE SNAPSHOT
    // ==========================================

    private sealed record Snapshot(
        decimal? Score,
        DateTime? UpdatedAt,
        int HistoryCount);

    private static async Task<Snapshot>
        ReadSnapshotAsync(
            DbContextOptions<SIMSDbContext> options)
    {
        await using var db =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(db);

        var entry = await db.GradeEntries
            .AsNoTracking()
            .SingleAsync(x =>
                x.GradeEntryId == EntryId);

        Assert.Equal(
            SheetId,
            entry.GradeSheetId);

        var historyCount =
            await db.GradeChangeHistories
                .AsNoTracking()
                .CountAsync(x =>
                    x.GradeEntryId == EntryId);

        return new Snapshot(
            entry.Score,
            entry.UpdatedAt,
            historyCount);
    }

    // ==========================================
    // 5. CREATE AUTHORIZED GRADE SERVICE
    // ==========================================

    private static GradeService CreateService(
        SIMSDbContext db,
        GradeAuthorizationContext context)
    {
        // Real EF Core repositories.

        var gradeRepository =
            new GradeRepository(db);

        var ownershipRepository =
            new GradeOwnershipRepository(db);

        var approvalRepository =
            new GradeApprovalRecordRepository(db);

        // Real SQL transaction, including
        // application lock and rollback.

        var transaction =
            new GradeTransaction(db);

        var authorization =
            new GradeOperationAuthorizationService(
                ownershipRepository);

        var provider =
            new TestContextProvider(context);

        // A denied request must never reach
        // SaveChangesAsync.

        var unitOfWork =
            Proxy<IUnitOfWork>((method, _) =>
            {
                throw new InvalidOperationException(
                    "Unauthorized request reached " +
                    method.Name);
            });

        // Score updates do not require the
        // submission-readiness repository.

        var readiness =
            Proxy<
                IGradeSheetSubmissionReadinessRepository>(
                (method, _) =>
                {
                    throw new InvalidOperationException(
                        "Unexpected readiness call: " +
                        method.Name);
                });

        // Use the production 7-dependency
        // constructor with Authorization.

        return new GradeService(
            gradeRepository,
            unitOfWork,
            transaction,
            readiness,
            approvalRepository,
            provider,
            authorization);
    }

    // ==========================================
    // 6. VERIFY DENIED UPDATE
    // ==========================================

    private static async Task VerifyDeniedAsync(
        GradeAuthorizationContext context,
        int performedByUserId)
    {
        var options = CreateOptions();

        // Baseline is read from real SQL.

        var before =
            await ReadSnapshotAsync(options);

        // Execute through the real GradeService
        // and real SQL GradeTransaction.

        await using (var db =
            new SIMSDbContext(options))
        {
            await VerifyDatabaseAsync(db);

            var service =
                CreateService(db, context);

            var request =
                new UpdateGradeEntryScoreRequest
                {
                    GradeEntryId = EntryId,

                    Score = before.Score == 8m
                        ? 9m
                        : 8m,

                    Reason =
                        "Authorization SQL integration test",

                    ExpectedScore =
                        before.Score,

                    ExpectedUpdatedAt =
                        before.UpdatedAt,

                    HasExpectedSnapshot = true
                };

            await Assert.ThrowsAsync<
                UnauthorizedAccessException>(
                () => service.UpdateScoreAsync(
                    request,
                    performedByUserId));
        }

        // Read persisted state using a fresh
        // context after transaction disposal.

        var after =
            await ReadSnapshotAsync(options);

        Assert.Equal(
            before.Score,
            after.Score);

        Assert.Equal(
            before.UpdatedAt,
            after.UpdatedAt);

        Assert.Equal(
            before.HistoryCount,
            after.HistoryCount);
    }

    // ==========================================
    // TC01: ANONYMOUS USER
    // ==========================================

    [Fact]
    public async Task AnonymousUser_CannotUpdateScore()
    {
        var context =
            new GradeAuthorizationContext(
                userId: 0,
                isAuthenticated: false,
                roles: new[] { "Administrator" },
                permissions: new[]
                {
                    GradePermissions.Enter
                });

        await VerifyDeniedAsync(
            context,
            UserId);
    }

    // ==========================================
    // TC02: FORGED ACTOR USER ID
    // ==========================================

    [Fact]
    public async Task ForgedActorId_CannotUpdateScore()
    {
        var context =
            new GradeAuthorizationContext(
                userId: UserId,
                isAuthenticated: true,
                roles: new[] { "Administrator" },
                permissions: new[]
                {
                    GradePermissions.Enter
                });

        await VerifyDeniedAsync(
            context,
            performedByUserId: 99);
    }

    // ==========================================
    // TC03: STUDENT WITH ENTER PERMISSION
    // ==========================================

    [Fact]
    public async Task Student_CannotUpdateScore()
    {
        var context =
            new GradeAuthorizationContext(
                userId: UserId,
                isAuthenticated: true,
                roles: new[] { "Student" },
                permissions: new[]
                {
                    GradePermissions.Enter
                });

        await VerifyDeniedAsync(
            context,
            UserId);
    }

    // ==========================================
    // TC04: ADMIN WITHOUT PERMISSION
    // ==========================================

    [Fact]
    public async Task AdminWithoutPermission_CannotUpdateScore()
    {
        var context =
            new GradeAuthorizationContext(
                userId: UserId,
                isAuthenticated: true,
                roles: new[] { "Administrator" },
                permissions: Array.Empty<string>());

        await VerifyDeniedAsync(
            context,
            UserId);
    }
}
