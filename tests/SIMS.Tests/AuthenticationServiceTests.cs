
using SIMS.Application.Contracts.Authentication;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;
using SIMS.Domain.IdentityAcademic;
using SIMS.Infrastructure.Security;

namespace SIMS.Tests;

public sealed class AuthenticationServiceTests
{
    // ==========================================
    // 1. Test Helpers
    // ==========================================

    private const string CorrectPassword =
        "SecurePassword123!";

    private const string WrongPassword =
        "WrongPassword123!";

    private static UserAccount CreateAccount(
        string password,
        bool isLocked = false,
        string status = "Active")
    {
        var hasher = new PasswordHasherService();

        return new UserAccount
        {
            UserId = 1,
            Username = "admin",
            PasswordHash = hasher.HashPassword(password),
            IsLocked = isLocked,
            Status = status,
            SecurityStamp = Guid.NewGuid().ToString(),

            // Automatic Account Lockout
            FailedLoginAttempts = 0,
            LockoutEndUtc = null
        };
    }

    private static LoginRequest CreateLoginRequest(
        string username = "admin",
        string password = CorrectPassword)
    {
        return new LoginRequest
        {
            Username = username,
            Password = password
        };
    }

    private static AuthenticationService CreateService(
        FakeUserAccountRepository accountRepository,
        FakeUserPermissionRepository permissionRepository)
    {
        return new AuthenticationService(
            accountRepository,
            permissionRepository,
            new PasswordHasherService(),
            new FakeLoginAttemptRepository(
                accountRepository));
    }

    // ==========================================
    // 2. Successful Login
    // ==========================================

    [Fact]
    public async Task LoginAsync_ValidCredentials_ReturnsSuccess()
    {
        var accounts = new FakeUserAccountRepository();
        var permissions = new FakeUserPermissionRepository();

        accounts.Accounts.Add(
            CreateAccount(CorrectPassword));

        permissions.PermissionCodes.Add("Students.View");
        permissions.PermissionCodes.Add("Students.Create");

        var service = CreateService(accounts, permissions);

        var result = await service.LoginAsync(
            CreateLoginRequest());

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.UserId);
        Assert.Equal("admin", result.Username);

        Assert.Contains(
            "Students.View",
            result.Permissions);

        Assert.Contains(
            "Students.Create",
            result.Permissions);

        Assert.Equal(1, permissions.QueryCount);

        Assert.Equal(
            "Authentication successful.",
            result.Message);

        Assert.False(
            string.IsNullOrWhiteSpace(result.SecurityStamp));
    }

    // ==========================================
    // 3. Incorrect Password
    // ==========================================

    [Fact]
    public async Task LoginAsync_WrongPassword_ReturnsFailure()
    {
        var accounts = new FakeUserAccountRepository();
        var permissions = new FakeUserPermissionRepository();

        accounts.Accounts.Add(
            CreateAccount(CorrectPassword));

        var service = CreateService(accounts, permissions);

        var result = await service.LoginAsync(
            CreateLoginRequest(
                password: WrongPassword));

        Assert.False(result.IsSuccess);
        Assert.Null(result.UserId);
        Assert.Null(result.Username);
        Assert.Empty(result.Permissions);
        Assert.Null(result.SecurityStamp);

        Assert.Equal(0, permissions.QueryCount);

        Assert.Equal(
            "Invalid username or password.",
            result.Message);
    }

    // ==========================================
    // 4. Unknown Account
    // ==========================================

    [Fact]
    public async Task LoginAsync_UnknownUsername_ReturnsFailure()
    {
        var accounts = new FakeUserAccountRepository();
        var permissions = new FakeUserPermissionRepository();

        var service = CreateService(accounts, permissions);

        var result = await service.LoginAsync(
            CreateLoginRequest(username: "unknown"));

        Assert.False(result.IsSuccess);
        Assert.Null(result.UserId);
        Assert.Empty(result.Permissions);
        Assert.Equal(0, permissions.QueryCount);
    }

    // ==========================================
    // 5. Manually Locked Account
    // ==========================================

    [Fact]
    public async Task LoginAsync_LockedAccount_ReturnsFailure()
    {
        var accounts = new FakeUserAccountRepository();
        var permissions = new FakeUserPermissionRepository();

        accounts.Accounts.Add(
            CreateAccount(
                CorrectPassword,
                isLocked: true));

        var service = CreateService(accounts, permissions);

        var result = await service.LoginAsync(
            CreateLoginRequest());

        Assert.False(result.IsSuccess);
        Assert.Empty(result.Permissions);
        Assert.Equal(0, permissions.QueryCount);
    }

    // ==========================================
    // 6. Inactive Account
    // ==========================================

    [Fact]
    public async Task LoginAsync_InactiveAccount_ReturnsFailure()
    {
        var accounts = new FakeUserAccountRepository();
        var permissions = new FakeUserPermissionRepository();

        accounts.Accounts.Add(
            CreateAccount(
                CorrectPassword,
                status: "Inactive"));

        var service = CreateService(accounts, permissions);

        var result = await service.LoginAsync(
            CreateLoginRequest());

        Assert.False(result.IsSuccess);
        Assert.Empty(result.Permissions);
        Assert.Equal(0, permissions.QueryCount);
    }

    // ==========================================
    // 7. Empty Username
    // ==========================================

    [Fact]
    public async Task LoginAsync_EmptyUsername_ReturnsFailure()
    {
        var accounts = new FakeUserAccountRepository();
        var permissions = new FakeUserPermissionRepository();

        var service = CreateService(accounts, permissions);

        var result = await service.LoginAsync(
            CreateLoginRequest(username: ""));

        Assert.False(result.IsSuccess);
        Assert.Empty(result.Permissions);
        Assert.Equal(0, permissions.QueryCount);
    }

    // ==========================================
    // 8. Empty Password
    // ==========================================

    [Fact]
    public async Task LoginAsync_EmptyPassword_ReturnsFailure()
    {
        var accounts = new FakeUserAccountRepository();
        var permissions = new FakeUserPermissionRepository();

        var service = CreateService(accounts, permissions);

        var result = await service.LoginAsync(
            CreateLoginRequest(password: ""));

        Assert.False(result.IsSuccess);
        Assert.Empty(result.Permissions);
        Assert.Equal(0, permissions.QueryCount);
    }

    // ==========================================
    // 9. User Without Permissions
    // ==========================================

    [Fact]
    public async Task LoginAsync_UserWithoutPermissions_ReturnsEmptyPermissions()
    {
        var accounts = new FakeUserAccountRepository();
        var permissions = new FakeUserPermissionRepository();

        accounts.Accounts.Add(
            CreateAccount(CorrectPassword));

        var service = CreateService(accounts, permissions);

        var result = await service.LoginAsync(
            CreateLoginRequest());

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Permissions);
        Assert.Equal(1, permissions.QueryCount);
    }

    // ==========================================
    // 10. Duplicate Permissions
    // ==========================================

    [Fact]
    public async Task LoginAsync_DuplicatePermissions_ReturnsDistinctPermissions()
    {
        var accounts = new FakeUserAccountRepository();
        var permissions = new FakeUserPermissionRepository();

        accounts.Accounts.Add(
            CreateAccount(CorrectPassword));

        permissions.PermissionCodes.Add("Students.View");
        permissions.PermissionCodes.Add("Students.View");
        permissions.PermissionCodes.Add("Students.Create");

        var service = CreateService(accounts, permissions);

        var result = await service.LoginAsync(
            CreateLoginRequest());

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Permissions.Count);

        Assert.Equal(
            1,
            result.Permissions.Count(
                p => p == "Students.View"));
    }

    // ==========================================
    // 11. Automatic Lockout - Wrong Password
    // ==========================================

    [Fact]
    public async Task LoginAsync_WrongPassword_IncrementsFailedAttempts()
    {
        var accounts = new FakeUserAccountRepository();
        var permissions = new FakeUserPermissionRepository();

        var account = CreateAccount(CorrectPassword);

        accounts.Accounts.Add(account);

        var service = CreateService(accounts, permissions);

        var result = await service.LoginAsync(
            CreateLoginRequest(
                password: WrongPassword));

        Assert.False(result.IsSuccess);

        Assert.Equal(
            1,
            account.FailedLoginAttempts);

        Assert.Null(account.LockoutEndUtc);
    }

    // ==========================================
    // 12. Automatic Lockout - Five Attempts
    // ==========================================

    [Fact]
    public async Task LoginAsync_FiveWrongPasswords_LocksAccount()
    {
        var accounts = new FakeUserAccountRepository();
        var permissions = new FakeUserPermissionRepository();

        var account = CreateAccount(CorrectPassword);

        accounts.Accounts.Add(account);

        var service = CreateService(accounts, permissions);

        for (int i = 0; i < 5; i++)
        {
            var result = await service.LoginAsync(
                CreateLoginRequest(
                    password: WrongPassword));

            Assert.False(result.IsSuccess);
        }

        Assert.Equal(
            5,
            account.FailedLoginAttempts);

        Assert.NotNull(account.LockoutEndUtc);

        Assert.True(
            account.LockoutEndUtc > DateTime.UtcNow);

        // Manual lock must remain unchanged.
        Assert.False(account.IsLocked);
    }

    // ==========================================
    // 13. Automatic Lockout - Block Login
    // ==========================================

    [Fact]
    public async Task LoginAsync_LockoutActive_RejectsCorrectPassword()
    {
        var accounts = new FakeUserAccountRepository();
        var permissions = new FakeUserPermissionRepository();

        var account = CreateAccount(CorrectPassword);

        account.FailedLoginAttempts = 5;
        account.LockoutEndUtc =
            DateTime.UtcNow.AddMinutes(15);

        accounts.Accounts.Add(account);

        var service = CreateService(accounts, permissions);

        var result = await service.LoginAsync(
            CreateLoginRequest());

        Assert.False(result.IsSuccess);
        Assert.Empty(result.Permissions);
        Assert.Equal(0, permissions.QueryCount);

        Assert.Equal(
            5,
            account.FailedLoginAttempts);
    }

    // ==========================================
    // 14. Automatic Lockout - Reset
    // ==========================================

    [Fact]
    public async Task LoginAsync_ValidPassword_ResetsFailedAttempts()
    {
        var accounts = new FakeUserAccountRepository();
        var permissions = new FakeUserPermissionRepository();

        var account = CreateAccount(CorrectPassword);

        account.FailedLoginAttempts = 3;

        accounts.Accounts.Add(account);

        var service = CreateService(accounts, permissions);

        var result = await service.LoginAsync(
            CreateLoginRequest());

        Assert.True(result.IsSuccess);

        Assert.Equal(
            0,
            account.FailedLoginAttempts);

        Assert.Null(account.LockoutEndUtc);
    }

    // ==========================================
    // 15. Fake Account Repository
    // ==========================================

    private sealed class FakeUserAccountRepository
        : IUserAccountRepository
    {
        public List<UserAccount> Accounts { get; } = new();

        public Task<UserAccount?> GetByUsernameAsync(
            string username,
            CancellationToken cancellationToken = default)
        {
            var account = Accounts.FirstOrDefault(user =>
                string.Equals(
                    user.Username,
                    username,
                    StringComparison.OrdinalIgnoreCase));

            return Task.FromResult(account);
        }

        public Task<UserAccount?> GetByIdAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            var account = Accounts.FirstOrDefault(user =>
                user.UserId == userId);

            return Task.FromResult(account);
        }

        public Task<IReadOnlyList<UserAccount>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<UserAccount> result =
                Accounts.ToList();

            return Task.FromResult(result);
        }

        public Task AddAsync(
            UserAccount account,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(account);

            Accounts.Add(account);

            return Task.CompletedTask;
        }
    }

    // ==========================================
    // 16. Fake Permission Repository
    // ==========================================

    private sealed class FakeUserPermissionRepository
        : IUserPermissionRepository
    {
        public List<string> PermissionCodes { get; } = new();

        public int QueryCount { get; private set; }

        public Task<IReadOnlyList<string>>
            GetPermissionsByUserIdAsync(
                int userId,
                CancellationToken cancellationToken = default)
        {
            QueryCount++;

            IReadOnlyList<string> result =
                PermissionCodes.ToList();

            return Task.FromResult(result);
        }
    }

    // ==========================================
    // 17. Fake Login Attempt Repository
    // ==========================================

    private sealed class FakeLoginAttemptRepository
        : ILoginAttemptRepository
    {
        private const int MaxFailedAttempts = 5;

        private readonly FakeUserAccountRepository
            _accountRepository;

        public FakeLoginAttemptRepository(
            FakeUserAccountRepository accountRepository)
        {
            _accountRepository = accountRepository;
        }

        // ======================================
        // Record Failed Attempt
        // ======================================

        public Task<int> RecordFailedAttemptAsync(
            int userId,
            DateTime utcNow,
            CancellationToken cancellationToken = default)
        {
            var account = _accountRepository.Accounts
                .FirstOrDefault(
                    a => a.UserId == userId);

            if (account == null ||
                account.IsLocked ||
                account.Status != "Active" ||
                (account.LockoutEndUtc.HasValue &&
                 account.LockoutEndUtc.Value > utcNow))
            {
                return Task.FromResult(0);
            }

            // Reset after previous lockout expires.
            if (account.LockoutEndUtc.HasValue &&
                account.LockoutEndUtc.Value <= utcNow)
            {
                account.FailedLoginAttempts = 0;
                account.LockoutEndUtc = null;
            }

            // Increase failure counter.
            account.FailedLoginAttempts =
                Math.Min(
                    account.FailedLoginAttempts + 1,
                    MaxFailedAttempts);

            // Lock after five failed attempts.
            if (account.FailedLoginAttempts >=
                MaxFailedAttempts)
            {
                account.LockoutEndUtc =
                    utcNow.AddMinutes(15);
            }

            return Task.FromResult(1);
        }

        // ======================================
        // Reset Failed Attempts
        // ======================================

        public Task<int> ResetFailedAttemptsAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            var account = _accountRepository.Accounts
                .FirstOrDefault(
                    a => a.UserId == userId);

            if (account == null ||
                account.IsLocked ||
                account.Status != "Active")
            {
                return Task.FromResult(0);
            }

            account.FailedLoginAttempts = 0;
            account.LockoutEndUtc = null;

            return Task.FromResult(1);
        }
    }
}
