
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Application.Services;

public sealed class UserAccountActivationService
    : IUserAccountActivationService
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

    public UserAccountActivationService(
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
    // 3. Activate Account
    // ==========================================

    public async Task ActivateAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            throw new ValidationException(
                "Invalid User ID.");
        }

        // Use the existing transaction and
        // exclusive role-revocation application lock.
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

                // No update is needed.
                if (account.Status == "Active")
                {
                    return;
                }

                // Reject unexpected database values.
                if (account.Status != "Inactive")
                {
                    throw new ValidationException(
                        "Invalid account status.");
                }

                // Activate without changing lock state
                // or assigned roles.
                account.Status = "Active";

                await _unitOfWork.SaveChangesAsync(ct);
            },
            cancellationToken);
    }

    // ==========================================
    // 4. Deactivate Account
    // ==========================================

    public async Task DeactivateAsync(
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

                // Already inactive: no update required.
                if (account.Status == "Inactive")
                {
                    return;
                }

                if (account.Status != "Active")
                {
                    throw new ValidationException(
                        "Invalid account status.");
                }

                // ==================================
                // Protect Last Administrator
                // ==================================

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
                            "Cannot deactivate the last active Administrator.");
                    }
                }

                // ==================================
                // Deactivate Account
                // ==================================

                account.Status = "Inactive";

                await _unitOfWork.SaveChangesAsync(ct);
            },
            cancellationToken);
    }
}
