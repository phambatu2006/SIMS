
namespace SIMS.Application.Interfaces;

public interface IRegistrationPeriodTransaction
{
    // ==========================================
    // 1. Execute With One Semester Lock
    // ==========================================

    Task<T> ExecuteAsync<T>(
        int semesterId,
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Execute With Multiple Semester Locks
    // ==========================================

    Task<T> ExecuteAsync<T>(
        IReadOnlyCollection<int> semesterIds,
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default);
}
