
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Application.Interfaces.Repositories;

public interface IUserAccountStatusRepository
{
    Task<UserAccount?> GetTrackedByIdAsync(
        int userId,
        CancellationToken cancellationToken = default);

    Task<bool> IsActiveAdministratorAsync(
        int userId,
        CancellationToken cancellationToken = default);

    Task<int> CountActiveAdministratorsAsync(
        CancellationToken cancellationToken = default);
}
