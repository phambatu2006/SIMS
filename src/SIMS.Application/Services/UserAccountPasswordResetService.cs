
using System.ComponentModel.DataAnnotations;

using SIMS.Application.Contracts.Accounts;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Security;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Application.Services;

public sealed class UserAccountPasswordResetService
    : IUserAccountPasswordResetService
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IUserAccountStatusRepository
        _accountStatusRepository;

    private readonly IPasswordHasher
        _passwordHasher;

    private readonly IUnitOfWork
        _unitOfWork;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public UserAccountPasswordResetService(
        IUserAccountStatusRepository accountStatusRepository,
        IPasswordHasher passwordHasher,
        IUnitOfWork unitOfWork)
    {
        _accountStatusRepository =
            accountStatusRepository
            ?? throw new ArgumentNullException(
                nameof(accountStatusRepository));

        _passwordHasher = passwordHasher
            ?? throw new ArgumentNullException(
                nameof(passwordHasher));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(
                nameof(unitOfWork));
    }

    // ==========================================
    // 3. Reset Account Password
    // ==========================================

    public async Task ResetPasswordAsync(
        ResetUserAccountPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // ======================================
        // Step 1: Validate Request
        // ======================================

        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);

        if (request.UserId <= 0)
        {
            throw new ValidationException(
                "Invalid User ID.");
        }

        // ======================================
        // Step 2: Validate New Password
        // ======================================

        if (string.IsNullOrWhiteSpace(
                request.NewPassword))
        {
            throw new ValidationException(
                "New password is required.");
        }

        if (request.NewPassword.Length < 8 ||
            request.NewPassword.Length > 128)
        {
            throw new ValidationException(
                "Password must contain between 8 and 128 characters.");
        }

        if (request.NewPassword !=
            request.ConfirmPassword)
        {
            throw new ValidationException(
                "Passwords do not match.");
        }

        // ======================================
        // Step 3: Get Tracked Account
        // ======================================

        var account = await _accountStatusRepository
            .GetTrackedByIdAsync(
                request.UserId,
                cancellationToken);

        if (account == null)
        {
            throw new ValidationException(
                "User account does not exist.");
        }

        // ======================================
        // Step 4: Generate New Password Hash
        // ======================================

        var newPasswordHash = _passwordHasher
            .HashPassword(request.NewPassword);

        // ======================================
        // Step 5: Rotate SecurityStamp
        // ======================================

        // A new GUID makes previously issued
        // authentication cookies invalid.
        var newSecurityStamp =
            Guid.NewGuid().ToString("D");

        // ======================================
        // Step 6: Update Account
        // ======================================

        account.PasswordHash = newPasswordHash;

        account.SecurityStamp = newSecurityStamp;

        // ======================================
        // Step 7: Save Both Changes Together
        // ======================================

        await _unitOfWork.SaveChangesAsync(
            cancellationToken);
    }
}
