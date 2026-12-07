
using System.Data;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using SIMS.Application.Interfaces;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Transactions;

public sealed class GradeTransaction
    : IGradeTransaction
{
    // ==========================================
    // 1. Dependency
    // ==========================================

    private readonly SIMSDbContext _context;

    public GradeTransaction(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 2. Execute Grade Transaction
    // ==========================================

    public async Task<T> ExecuteAsync<T>(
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

        // Repository, UnitOfWork and Transaction
        // must share the same scoped DbContext.

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        // Lock all writes belonging to
        // the same GradeSheet.

        await AcquireGradeSheetLockAsync(
            gradeSheetId,
            transaction,
            cancellationToken);

        // Run validation, update GradeEntry,
        // insert GradeChangeHistory and save
        // all changes before commit.

        var result = await action(
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return result;
    }

    // ==========================================
    // 3. Acquire SQL Application Lock
    // ==========================================

    private async Task AcquireGradeSheetLockAsync(
        int gradeSheetId,
        IDbContextTransaction transaction,
        CancellationToken cancellationToken)
    {
        var connection =
            _context.Database.GetDbConnection();

        await using var command =
            connection.CreateCommand();

        command.Transaction =
            transaction.GetDbTransaction();

        command.CommandTimeout = 30;

        command.CommandText =
            """
            DECLARE @result INT;

            EXEC @result = sys.sp_getapplock
                @Resource = @resource,
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = 15000;

            SELECT @result;
            """;

        // Always parameterize the lock resource.

        var resourceParameter =
            command.CreateParameter();

        resourceParameter.ParameterName =
            "@resource";

        resourceParameter.Value =
            $"SIMS:GradeSheet:{gradeSheetId}";

        command.Parameters.Add(
            resourceParameter);

        var result = await command.ExecuteScalarAsync(
            cancellationToken);

        if (result == null ||
            result == DBNull.Value)
        {
            throw new InvalidOperationException(
                "SQL Server did not return " +
                "an application lock result.");
        }

        var lockResult =
            Convert.ToInt32(result);

        // >= 0: lock acquired
        // <  0: timeout, cancellation,
        //       deadlock or SQL lock error

        if (lockResult < 0)
        {
            throw new InvalidOperationException(
                "Could not acquire the GradeSheet " +
                $"transaction lock. GradeSheetId=" +
                $"{gradeSheetId}, SQL result=" +
                $"{lockResult}.");
        }
    }
}
