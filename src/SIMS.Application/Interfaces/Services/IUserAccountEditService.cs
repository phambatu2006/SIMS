
using SIMS.Application.Contracts.Accounts;

namespace SIMS.Application.Interfaces.Services;

public interface IUserAccountEditService
{
    // Update the username of an existing account.
    Task UpdateAsync(
        EditUserAccountRequest request,
        CancellationToken cancellationToken = default);
}
