
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Accounts;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Application.Services;

public sealed class UserAccountEditService
    : IUserAccountEditService
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IUserAccountRepository
        _accountRepository;

    private readonly IUserAccountStatusRepository
        _accountStatusRepository;

    private readonly IUnitOfWork
        _unitOfWork;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public UserAccountEditService(
        IUserAccountRepository accountRepository,
        IUserAccountStatusRepository accountStatusRepository,
        IUnitOfWork unitOfWork)
    {
        _accountRepository = accountRepository
            ?? throw new ArgumentNullException(
                nameof(accountRepository));

        _accountStatusRepository = accountStatusRepository
            ?? throw new ArgumentNullException(
                nameof(accountStatusRepository));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(
                nameof(unitOfWork));
    }

    // ==========================================
    // 3. Update Account Username
    // ==========================================

    public async Task UpdateAsync(
        EditUserAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate request.
        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);

        if (request.UserId <= 0)
        {
            throw new ValidationException(
                "Invalid User ID.");
        }

        // Step 2: Normalize username.
        var username = request.Username?.Trim();

        if (string.IsNullOrWhiteSpace(username))
        {
            throw new ValidationException(
                "Username is required.");
        }

        if (username.Length > 100)
        {
            throw new ValidationException(
                "Username cannot exceed 100 characters.");
        }

        // Step 3: Get the account with EF Core tracking.
        var account = await _accountStatusRepository
            .GetTrackedByIdAsync(
                request.UserId,
                cancellationToken);

        if (account == null)
        {
            throw new ValidationException(
                "User account does not exist.");
        }

        // Step 4: Skip update if username is unchanged.
        if (string.Equals(
                account.Username,
                username,
                StringComparison.Ordinal))
        {
            return;
        }

        // Step 5: Check whether another account
        // already uses the requested username.
        var existingAccount = await _accountRepository
            .GetByUsernameAsync(
                username,
                cancellationToken);

        if (existingAccount != null &&
            existingAccount.UserId != account.UserId)
        {
            throw new ValidationException(
                "Username already exists.");
        }

        // Step 6: Update Username only.
        account.Username = username;

        // Step 7: Save changes.
        await _unitOfWork.SaveChangesAsync(
            cancellationToken);
    }
}
