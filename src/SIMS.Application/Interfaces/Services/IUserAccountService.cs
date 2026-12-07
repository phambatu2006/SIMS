
using SIMS.Application.Contracts.Accounts;

namespace SIMS.Application.Interfaces.Services;

public interface IUserAccountService
{
    // ==========================================
    // 1. Get All User Accounts
    // ==========================================

    Task<IReadOnlyList<UserAccountDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Get User Account By ID
    // ==========================================

    Task<UserAccountDto?> GetByIdAsync(
        int userId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Create User Account
    // ==========================================

    Task<UserAccountDto> CreateAsync(
        CreateUserAccountRequest request,
        CancellationToken cancellationToken = default);
}
