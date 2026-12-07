
namespace SIMS.Application.Interfaces.Repositories;

public interface ILoginAttemptRepository
{
    // Register a failed login attempt.
    // Returns the number of accounts updated.
    Task<int> RecordFailedAttemptAsync(
        int userId,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    // Reset the failure counter after successful
    // authentication.
    Task<int> ResetFailedAttemptsAsync(
        int userId,
        CancellationToken cancellationToken = default);
}
