
namespace SIMS.Application.Interfaces.Repositories;

public interface IUserPermissionRepository
{
    // ==========================================
    // 1. Get User Permissions
    // ==========================================

    Task<IReadOnlyList<string>> GetPermissionsByUserIdAsync(
        int userId,
        CancellationToken cancellationToken = default);
}
