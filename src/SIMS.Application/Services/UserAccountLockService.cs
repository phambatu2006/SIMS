
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Application.Services;

public sealed class UserAccountLockService
    : IUserAccountLockService
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IUserAccountStatusRepository
        _accountStatusRepository;

    private readonly IRoleRevocationTransaction
        _transaction;

    private readonly IUnitOfWork
        _unitOfWork;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public UserAccountLockService(
        IUserAccountStatusRepository accountStatusRepository,
        IRoleRevocationTransaction transaction,
        IUnitOfWork unitOfWork)
    {
        _accountStatusRepository =
            accountStatusRepository
            ?? throw new ArgumentNullException(
                nameof(accountStatusRepository));

        _transaction = transaction
            ?? throw new ArgumentNullException(
                nameof(transaction));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(
                nameof(unitOfWork));
    }

    // ==========================================
    // 3. Lock Account
    // ==========================================

    public async Task LockAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            throw new ValidationException(
                "Invalid User ID.");
        }

        // Use the same exclusive application lock
        // as role revocation operations.
        await _transaction.ExecuteAsync(
            async ct =>
            {
                var account =
                    await _accountStatusRepository
                        .GetTrackedByIdAsync(userId, ct);

                if (account == null)
                {
                    throw new ValidationException(
                        "User account does not exist.");
                }

                // Already locked: no update required.
                if (account.IsLocked)
                {
                    return;
                }

                // Prevent locking the last
                // active Administrator.
                var isAdministrator =
                    await _accountStatusRepository
                        .IsActiveAdministratorAsync(
                            userId, ct);

                if (isAdministrator)
                {
                    var administratorCount =
                        await _accountStatusRepository
                            .CountActiveAdministratorsAsync(ct);

                    if (administratorCount <= 1)
                    {
                        throw new ValidationException(
                            "Cannot lock the last active Administrator.");
                    }
                }

                account.IsLocked = true;

                await _unitOfWork.SaveChangesAsync(ct);
            },
            cancellationToken);
    }

    // ==========================================
    // 4. Unlock Account
    // ==========================================

    public async Task UnlockAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            throw new ValidationException(
                "Invalid User ID.");
        }

        await _transaction.ExecuteAsync(
            async ct =>
            {
                var account =
                    await _accountStatusRepository
                        .GetTrackedByIdAsync(userId, ct);

                if (account == null)
                {
                    throw new ValidationException(
                        "User account does not exist.");
                }

                // Already unlocked.
                if (!account.IsLocked)
                {
                    return;
                }

                account.IsLocked = false;

                await _unitOfWork.SaveChangesAsync(ct);
            },
            cancellationToken);
    }
}
