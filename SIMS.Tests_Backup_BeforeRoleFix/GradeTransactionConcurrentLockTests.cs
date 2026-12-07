
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Transactions;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeTransactionConcurrentLockTests
{
    // ==========================================
    // 1. TEST DATABASE CONFIGURATION
    // ==========================================

    private const string DatabaseName =
        "SIMS_Concurrency_Test";

    private const int TestGradeSheetId = 1;

    // ==========================================
    // 2. CREATE DATABASE OPTIONS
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
    // 3. VERIFY ACTUAL DATABASE
    // ==========================================

    private static async Task VerifyDatabaseAsync(
        SIMSDbContext context)
    {
        var database =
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
            database);
    }

    // ==========================================
    // 4. TEST DATA SNAPSHOT
    // ==========================================

    private sealed record TestSnapshot(
        string Status,
        byte[] RowVersion,
        int ApprovalCount);

    private static async Task<TestSnapshot>
        GetSnapshotAsync(
            SIMSDbContext context)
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

        return new TestSnapshot(
            sheet.Status,
            sheet.RowVersion.ToArray(),
            approvalCount);
    }

    // ==========================================
    // 5. CONCURRENT TRANSACTION TEST
    // ==========================================

    [Fact]
    public async Task SameGradeSheetTransactions_AreSerialized()
    {
        var options = CreateOptions();

        // ======================================
        // A. VERIFY DATABASE AND BASELINE
        // ======================================

        TestSnapshot baseline;

        await using (var verifyContext =
            new SIMSDbContext(options))
        {
            await VerifyDatabaseAsync(
                verifyContext);

            baseline =
                await GetSnapshotAsync(
                    verifyContext);

            Assert.Equal(
                "Draft",
                baseline.Status);
        }

        // ======================================
        // B. CREATE TWO INDEPENDENT CONTEXTS
        // ======================================

        await using var contextA =
            new SIMSDbContext(options);

        await using var contextB =
            new SIMSDbContext(options);

        var transactionA =
            new GradeTransaction(contextA);

        var transactionB =
            new GradeTransaction(contextB);

        // ======================================
        // C. COORDINATION SIGNALS
        // ======================================

        // Signals when transaction A has
        // acquired the SQL application lock.

        var lockAAcquired =
            new TaskCompletionSource<bool>(
                TaskCreationOptions
                    .RunContinuationsAsynchronously);

        // Allows transaction A to complete.

        var releaseA =
            new TaskCompletionSource<bool>(
                TaskCreationOptions
                    .RunContinuationsAsynchronously);

        // Signals that transaction B has
        // started trying to execute.

        var transactionBStarted =
            new TaskCompletionSource<bool>(
                TaskCreationOptions
                    .RunContinuationsAsynchronously);

        // Signals when transaction B enters
        // its callback after acquiring the lock.

        var transactionBEntered =
            new TaskCompletionSource<bool>(
                TaskCreationOptions
                    .RunContinuationsAsynchronously);

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(25));

        var ct = timeout.Token;

        // ======================================
        // D. START TRANSACTION A
        // ======================================

        var taskA =
            transactionA.ExecuteAsync(
                TestGradeSheetId,
                async token =>
                {
                    // Reaching this callback means
                    // GradeTransaction has acquired
                    // the application lock.

                    lockAAcquired.TrySetResult(true);

                    // Keep the transaction open
                    // until the test releases it.

                    await releaseA.Task.WaitAsync(
                        token);

                    return true;
                },
                ct);

        Task<bool>? taskB = null;

        try
        {
            // ==================================
            // E. WAIT FOR LOCK A
            // ==================================

            await lockAAcquired.Task.WaitAsync(
                TimeSpan.FromSeconds(15));

            // ==================================
            // F. START TRANSACTION B
            // ==================================

            taskB = Task.Run(
                async () =>
                {
                    transactionBStarted
                        .TrySetResult(true);

                    return await transactionB
                        .ExecuteAsync(
                            TestGradeSheetId,
                            token =>
                            {
                                // This callback must
                                // NOT start while A
                                // still holds the lock.

                                transactionBEntered
                                    .TrySetResult(true);

                                return Task.FromResult(true);
                            },
                            ct);
                });

            // ==================================
            // G. WAIT FOR SECOND ATTEMPT
            // ==================================

            await transactionBStarted.Task.WaitAsync(
                TimeSpan.FromSeconds(5));

            // Give SQL Server an opportunity
            // to process the second request.

            await Task.Delay(
                TimeSpan.FromMilliseconds(500),
                ct);

            // ==================================
            // H. VERIFY B IS BLOCKED
            // ==================================

            Assert.False(
                transactionBEntered.Task.IsCompleted,
                "Transaction B entered its callback " +
                "while transaction A held the same " +
                "GradeSheet application lock.");
        }
        finally
        {
            // ==================================
            // I. RELEASE TRANSACTION A
            // ==================================

            // Always release A, even when an
            // assertion fails, so the test
            // cannot leave A waiting indefinitely.

            releaseA.TrySetResult(true);
        }

        // ======================================
        // J. WAIT FOR BOTH TRANSACTIONS
        // ======================================

        Assert.NotNull(taskB);

        var results =
            await Task.WhenAll(
                taskA,
                taskB!).WaitAsync(
                    TimeSpan.FromSeconds(20));

        Assert.All(
            results,
            result => Assert.True(result));

        // ======================================
        // K. VERIFY B EXECUTED
        // ======================================

        Assert.True(
            transactionBEntered.Task.IsCompletedSuccessfully,
            "Transaction B should enter its callback " +
            "after A releases the application lock.");

        // ======================================
        // L. VERIFY DATABASE UNCHANGED
        // ======================================

        await using var finalContext =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(
            finalContext);

        var after =
            await GetSnapshotAsync(
                finalContext);

        Assert.Equal(
            baseline.Status,
            after.Status);

        Assert.Equal(
            baseline.RowVersion,
            after.RowVersion);

        Assert.Equal(
            baseline.ApprovalCount,
            after.ApprovalCount);

        Console.WriteLine(
            "PASS: Transaction A acquired " +
            "the GradeSheet lock.");

        Console.WriteLine(
            "PASS: Transaction B did not enter " +
            "its callback while A held the lock.");

        Console.WriteLine(
            "PASS: Transaction B completed " +
            "after A released the lock.");

        Console.WriteLine(
            "PASS: GradeSheet and ApprovalRecord " +
            "data remained unchanged.");
    }
}
