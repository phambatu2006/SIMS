
using SIMS.Application.Contracts.Authentication;

namespace SIMS.Application.Interfaces.Services;

public interface IAuthenticationService
{
    // ==========================================
    // 1. Authenticate User
    // ==========================================

    Task<AuthenticationResult> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default);
}
