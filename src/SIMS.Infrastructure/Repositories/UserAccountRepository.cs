
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.IdentityAcademic;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class UserAccountRepository : IUserAccountRepository
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public UserAccountRepository(SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 3. Get Account By Username
    // ==========================================

    public async Task<UserAccount?> GetByUsernameAsync(
        string username,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return null;
        }

        var normalizedUsername = username.Trim();

        return await _context.UserAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(
                user => user.Username == normalizedUsername,
                cancellationToken);
    }

    // ==========================================
    // 4. Get Account By User ID
    // ==========================================

    public async Task<UserAccount?> GetByIdAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            return null;
        }

        return await _context.UserAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(
                user => user.UserId == userId,
                cancellationToken);
    }

    // ==========================================
    // 5. Get All User Accounts
    // ==========================================

    public async Task<IReadOnlyList<UserAccount>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.UserAccounts
            .AsNoTracking()
            .OrderBy(user => user.Username)
            .ThenBy(user => user.UserId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 6. Add New User Account
    // ==========================================

    public async Task AddAsync(
        UserAccount account,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);

        await _context.UserAccounts.AddAsync(
            account,
            cancellationToken);
    }
}
