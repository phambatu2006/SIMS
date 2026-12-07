
using System.Data;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using SIMS.Application.Interfaces;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Transactions;

public sealed class RegistrationPeriodTransaction
    : IRegistrationPeriodTransaction
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly SIMSDbContext _context;

    public RegistrationPeriodTransaction(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 2. Execute With One Semester
    // ==========================================

    public Task<T> ExecuteAsync<T>(
        int semesterId,
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            new[] { semesterId },
            action,
            cancellationToken);
    }

    // ==========================================
    // 3. Execute With Multiple Semesters
    // ==========================================

    public async Task<T> ExecuteAsync<T>(
        IReadOnlyCollection<int> semesterIds,
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(
            semesterIds);

        ArgumentNullException.ThrowIfNull(
            action);

        if (semesterIds.Count == 0 ||
            semesterIds.Any(x => x <= 0))
        {
            throw new ArgumentException(
                "Semester IDs must be positive.",
                nameof(semesterIds));
        }

        // Always lock in ascending order.
        // This reduces deadlock risk when two
        // operations involve the same semesters.

        var orderedSemesterIds = semesterIds
            .Distinct()
            .OrderBy(x => x)
            .ToArray();

        // Repository, UnitOfWork and Transaction
        // must share the SAME scoped DbContext.

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        foreach (var semesterId in orderedSemesterIds)
        {
            await AcquireSemesterLockAsync(
                semesterId,
                transaction,
                cancellationToken);
        }

        // Run validation and persistence
        // while all required locks are held.

        var result = await action(
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return result;
    }

    // ==========================================
    // 4. Acquire Application Lock
    // ==========================================

    private async Task AcquireSemesterLockAsync(
        int semesterId,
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

        var parameter =
            command.CreateParameter();

        parameter.ParameterName =
            "@resource";

        parameter.Value =
            $"SIMS:RegistrationPeriod:Semester:{semesterId}";

        command.Parameters.Add(parameter);

        var result = await command.ExecuteScalarAsync(
            cancellationToken);

        if (result == null ||
            result == DBNull.Value)
        {
            throw new InvalidOperationException(
                "SQL Server did not return " +
                "a lock acquisition result.");
        }

        var lockResult = Convert.ToInt32(
            result);

        if (lockResult < 0)
        {
            throw new InvalidOperationException(
                "Could not acquire RegistrationPeriod " +
                $"lock for SemesterId={semesterId}. " +
                $"SQL result={lockResult}.");
        }
    }
}
