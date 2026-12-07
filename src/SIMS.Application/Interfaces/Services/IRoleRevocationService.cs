
using SIMS.Application.Contracts.Accounts;

namespace SIMS.Application.Interfaces.Services;

public interface IRoleRevocationService
{
    // ==========================================
    // Revoke Active Role Assignment
    // ==========================================

    Task RevokeRoleAsync(
        RevokeUserRoleRequest request,
        CancellationToken cancellationToken = default);
}
