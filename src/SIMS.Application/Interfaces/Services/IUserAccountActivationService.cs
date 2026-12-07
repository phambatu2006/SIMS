
namespace SIMS.Application.Interfaces.Services;

public interface IUserAccountActivationService
{
    // Activate an inactive account.
    Task ActivateAsync(
        int userId,
        CancellationToken cancellationToken = default);

    // Deactivate an active account.
    Task DeactivateAsync(
        int userId,
        CancellationToken cancellationToken = default);
}
