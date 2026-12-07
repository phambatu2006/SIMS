
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Application.Interfaces.Repositories;

public interface IUserAccountRepository
{
    // ==========================================
    // 1. Find Account By Username
    // ==========================================

    Task<UserAccount?> GetByUsernameAsync(
        string username,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Find Account By ID
    // ==========================================

    Task<UserAccount?> GetByIdAsync(
        int userId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Get All User Accounts
    // ==========================================

    Task<IReadOnlyList<UserAccount>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Add New User Account
    // ==========================================

    Task AddAsync(
        UserAccount account,
        CancellationToken cancellationToken = default);
}
