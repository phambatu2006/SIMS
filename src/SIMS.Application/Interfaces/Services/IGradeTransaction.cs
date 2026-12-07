
namespace SIMS.Application.Interfaces;

public interface IGradeTransaction
{
    // ==========================================
    // Execute a grade operation inside
    // a SQL Server transaction.
    //
    // All write operations for the same
    // GradeSheet must acquire the same lock.
    // ==========================================

    Task<T> ExecuteAsync<T>(
        int gradeSheetId,
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default);
}
