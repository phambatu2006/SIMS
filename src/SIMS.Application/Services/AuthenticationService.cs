
using SIMS.Application.Contracts.Authentication;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Security;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Application.Services;

public sealed class AuthenticationService
    : IAuthenticationService
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IUserAccountRepository
        _userAccountRepository;

    private readonly IUserPermissionRepository
        _userPermissionRepository;

    private readonly IPasswordHasher
        _passwordHasher;

    private readonly ILoginAttemptRepository
        _loginAttemptRepository;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public AuthenticationService(
        IUserAccountRepository userAccountRepository,
        IUserPermissionRepository userPermissionRepository,
        IPasswordHasher passwordHasher,
        ILoginAttemptRepository loginAttemptRepository)
    {
        _userAccountRepository = userAccountRepository
            ?? throw new ArgumentNullException(
                nameof(userAccountRepository));

        _userPermissionRepository = userPermissionRepository
            ?? throw new ArgumentNullException(
                nameof(userPermissionRepository));

        _passwordHasher = passwordHasher
            ?? throw new ArgumentNullException(
                nameof(passwordHasher));

        _loginAttemptRepository = loginAttemptRepository
            ?? throw new ArgumentNullException(
                nameof(loginAttemptRepository));
    }

    // ==========================================
    // 3. Login
    // ==========================================

    public async Task<AuthenticationResult> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Validate input.
        if (string.IsNullOrWhiteSpace(request.Username) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return LoginFailed();
        }

        // Step 2: Normalize username.
        var username = request.Username.Trim();

        // Step 3: Find user account.
        var account = await _userAccountRepository
            .GetByUsernameAsync(
                username,
                cancellationToken);

        if (account == null)
        {
            return LoginFailed();
        }

        // Step 4: Check manual account lock.
        if (account.IsLocked)
        {
            return LoginFailed();
        }

        // Step 5: Check account status.
        if (!string.Equals(
                account.Status,
                "Active",
                StringComparison.OrdinalIgnoreCase))
        {
            return LoginFailed();
        }

        // Step 6: Check automatic lockout.
        var utcNow = DateTime.UtcNow;

        if (account.LockoutEndUtc.HasValue &&
            account.LockoutEndUtc.Value > utcNow)
        {
            return LoginFailed();
        }

        // Step 7: Verify password.
        bool passwordIsValid;

        try
        {
            passwordIsValid = _passwordHasher
                .VerifyPassword(
                    request.Password,
                    account.PasswordHash);
        }
        catch (FormatException)
        {
            return LoginFailed();
        }

        // Step 8: Register failed attempt.
        if (!passwordIsValid)
        {
            await _loginAttemptRepository
                .RecordFailedAttemptAsync(
                    account.UserId,
                    utcNow,
                    cancellationToken);

            return LoginFailed();
        }

        // Step 9: Re-check account state.
        // Avoid authenticating an account that
        // became locked during password verification.
        var currentAccount = await _userAccountRepository
            .GetByIdAsync(
                account.UserId,
                cancellationToken);

        if (currentAccount == null ||
            currentAccount.IsLocked ||
            !string.Equals(
                currentAccount.Status,
                "Active",
                StringComparison.OrdinalIgnoreCase) ||
            (currentAccount.LockoutEndUtc.HasValue &&
             currentAccount.LockoutEndUtc.Value >
                DateTime.UtcNow))
        {
            return LoginFailed();
        }

        // Step 10: Reset failed attempts.
        await _loginAttemptRepository
            .ResetFailedAttemptsAsync(
                account.UserId,
                cancellationToken);

        // Step 11: Get current permissions.
        var permissions = await _userPermissionRepository
            .GetPermissionsByUserIdAsync(
                account.UserId,
                cancellationToken);

        // Step 12: Return success.
        return new AuthenticationResult
        {
            IsSuccess = true,

            UserId = account.UserId,

            Username = account.Username,

            Permissions = permissions
                .Distinct(StringComparer.Ordinal)
                .ToArray(),

            SecurityStamp = currentAccount.SecurityStamp,

            Message = "Authentication successful."
        };
    }

    // ==========================================
    // 4. Generic Login Failure
    // ==========================================

    private static AuthenticationResult LoginFailed()
    {
        return new AuthenticationResult
        {
            IsSuccess = false,

            UserId = null,

            Username = null,

            Permissions = Array.Empty<string>(),

            SecurityStamp = null,

            Message = "Invalid username or password."
        };
    }
}
