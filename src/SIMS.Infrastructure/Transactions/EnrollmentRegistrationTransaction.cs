
using System.Data;

using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Transactions;

public sealed class EnrollmentRegistrationTransaction
    : IEnrollmentRegistrationTransaction
{
    private readonly SIMSDbContext _context;

    public EnrollmentRegistrationTransaction(
        SIMSDbContext context)
    {
        _context = context ??
            throw new ArgumentNullException(nameof(context));
    }

    public async Task<T> ExecuteAsync<T>(
        int sectionId,
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken = default)
    {
        if (sectionId <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(sectionId));

        ArgumentNullException.ThrowIfNull(operation);

        // A serializable transaction prevents
        // inconsistent concurrent registration reads.
        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        // Serialize requests for the same section.
        // UPDLOCK + HOLDLOCK are SQL Server hints.
        //
        // This lock is held until the transaction ends.
        var section = await _context.CourseSections
            .FromSqlInterpolated(
                $"SELECT * FROM dbo.CourseSection WITH (UPDLOCK, HOLDLOCK) WHERE SectionId = {sectionId}")
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        // The Service provides the appropriate
        // validation error for a missing section.
        if (section == null)
        {
            return await ExecuteMissingSectionAsync(
                operation,
                transaction,
                cancellationToken);
        }

        // Execute business checks and SaveChanges
        // within the same database transaction.
        var result = await operation(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return result;
    }

    private static async Task<T> ExecuteMissingSectionAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction
            transaction,
        CancellationToken cancellationToken)
    {
        var result = await operation(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return result;
    }
}
