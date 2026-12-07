
namespace SIMS.Application.Interfaces.Services;

public interface IUserAccountLockService
{
    Task LockAsync(
        int userId,
        CancellationToken cancellationToken = default);

    Task UnlockAsync(
        int userId,
        CancellationToken cancellationToken = default);
}
