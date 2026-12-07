
namespace SIMS.Application.Interfaces;

public interface IRoleRevocationTransaction
{
    // Execute the revocation operation inside
    // an exclusive database transaction.
    Task ExecuteAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken = default);
}
