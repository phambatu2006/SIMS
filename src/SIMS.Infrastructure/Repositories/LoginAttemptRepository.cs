
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class LoginAttemptRepository
    : ILoginAttemptRepository
{
    // ==========================================
    // 1. Configuration
    // ==========================================

    private const int MaxFailedAttempts = 5;

    private static readonly TimeSpan LockoutDuration =
        TimeSpan.FromMinutes(15);

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public LoginAttemptRepository(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 3. Register Failed Login Attempt
    // ==========================================

    public async Task<int> RecordFailedAttemptAsync(
        int userId,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            return 0;
        }

        var lockoutEnd = utcNow.Add(LockoutDuration);

        return await _context.UserAccounts
            .Where(user =>
                user.UserId == userId &&
                !user.IsLocked &&
                user.Status == "Active" &&
                (
                    user.LockoutEndUtc == null ||
                    user.LockoutEndUtc <= utcNow
                ))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    user => user.LockoutEndUtc,
                    user =>
                        user.LockoutEndUtc != null &&
                        user.LockoutEndUtc <= utcNow
                            ? (DateTime?)null
                            : user.FailedLoginAttempts >=
                              MaxFailedAttempts - 1
                                ? (DateTime?)lockoutEnd
                                : user.LockoutEndUtc)
                .SetProperty(
                    user => user.FailedLoginAttempts,
                    user =>
                        user.LockoutEndUtc != null &&
                        user.LockoutEndUtc <= utcNow
                            ? 1
                            : user.FailedLoginAttempts <
                              MaxFailedAttempts
                                ? user.FailedLoginAttempts + 1
                                : MaxFailedAttempts),
                cancellationToken);
    }

    // ==========================================
    // 4. Reset Failed Login Attempts
    // ==========================================

    public async Task<int> ResetFailedAttemptsAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            return 0;
        }

        return await _context.UserAccounts
            .Where(user =>
                user.UserId == userId &&
                !user.IsLocked &&
                user.Status == "Active" &&
                (
                    user.FailedLoginAttempts != 0 ||
                    user.LockoutEndUtc != null
                ))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    user => user.FailedLoginAttempts,
                    0)
                .SetProperty(
                    user => user.LockoutEndUtc,
                    (DateTime?)null),
                cancellationToken);
    }
}
