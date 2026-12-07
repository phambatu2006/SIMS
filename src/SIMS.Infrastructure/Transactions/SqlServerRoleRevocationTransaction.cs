
using System.Data;

using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Transactions;

public sealed class SqlServerRoleRevocationTransaction
    : IRoleRevocationTransaction
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public SqlServerRoleRevocationTransaction(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 3. Execute Protected Transaction
    // ==========================================

    public async Task ExecuteAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        // Step 1: Begin transaction.
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        // Step 2: Acquire SQL Server application lock.
        // All Revoke Role operations must use
        // the same lock resource.
        const string lockSql = """
            DECLARE @lockResult INT;

            EXEC @lockResult = sys.sp_getapplock
                @Resource = N'SIMS.RoleRevocation',
                @LockMode = N'Exclusive',
                @LockOwner = N'Transaction',
                @LockTimeout = 10000;

            IF @lockResult < 0
            BEGIN
                THROW 51000,
                    'Unable to acquire role revocation lock.',
                    1;
            END
            """;

        await _context.Database.ExecuteSqlRawAsync(
            lockSql,
            Array.Empty<object>(),
            cancellationToken);

        // Step 3: Perform the business operation.
        // Any exception prevents the commit.
        await operation(cancellationToken);

        // Step 4: Commit.
        await transaction.CommitAsync(
            cancellationToken);
    }
}
