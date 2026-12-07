
namespace SIMS.Application.Interfaces;

public interface IEnrollmentRegistrationTransaction
{
    Task<T> ExecuteAsync<T>(
        int sectionId,
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken = default);
}
