
using SIMS.Application.Contracts.Accounts;

namespace SIMS.Application.Interfaces.Services;

public interface IUserAccountPasswordResetService
{
    Task ResetPasswordAsync(
        ResetUserAccountPasswordRequest request,
        CancellationToken cancellationToken = default);
}
