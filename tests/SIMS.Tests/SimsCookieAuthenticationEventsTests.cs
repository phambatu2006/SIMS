
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.IdentityAcademic;
using SIMS.Web.Security;

using Xunit;

namespace SIMS.Tests;

public sealed class SimsCookieAuthenticationEventsTests
{
    private const string Scheme =
        CookieAuthenticationDefaults.AuthenticationScheme;

    private const string ValidStamp =
        "b8cd1281-3046-43d9-9aaa-a72dd99b4321";

    // ==========================================
    // 1. Create Test Account
    // ==========================================

    private static UserAccount CreateAccount(
        bool isLocked = false,
        string status = "Active",
        string username = "admin")
    {
        return new UserAccount
        {
            UserId = 1,
            Username = username,
            PasswordHash = "test-hash-not-used",
            IsLocked = isLocked,
            Status = status,
            SecurityStamp = ValidStamp
        };
    }

    // ==========================================
    // 2. Create Cookie Validation Context
    // ==========================================

    private static CookieValidatePrincipalContext
        CreateContext(
            string? userId = "1",
            string? securityStamp = ValidStamp,
            string username = "admin",
            params string[] permissions)
    {
        var services = new ServiceCollection();

        services.AddLogging();

        services
            .AddAuthentication(Scheme)
            .AddCookie(Scheme);

        var provider = services.BuildServiceProvider();

        var httpContext = new DefaultHttpContext
        {
            RequestServices = provider
        };

        httpContext.Request.Scheme = "https";

        httpContext.Request.Host =
            new HostString("localhost");

        var claims = new List<Claim>
        {
            new Claim(
                ClaimTypes.Name,
                username)
        };

        if (userId != null)
        {
            claims.Add(
                new Claim(
                    ClaimTypes.NameIdentifier,
                    userId));
        }

        if (securityStamp != null)
        {
            claims.Add(
                new Claim(
                    "SecurityStamp",
                    securityStamp));
        }

        foreach (var permission in permissions)
        {
            claims.Add(
                new Claim(
                    "Permission",
                    permission));
        }

        var identity = new ClaimsIdentity(
            claims,
            Scheme);

        var principal = new ClaimsPrincipal(identity);

        var properties = new AuthenticationProperties
        {
            IssuedUtc = DateTimeOffset.UtcNow,
            ExpiresUtc =
                DateTimeOffset.UtcNow.AddMinutes(30)
        };

        var ticket = new AuthenticationTicket(
            principal,
            properties,
            Scheme);

        var authenticationScheme =
            new AuthenticationScheme(
                Scheme,
                Scheme,
                typeof(CookieAuthenticationHandler));

        return new CookieValidatePrincipalContext(
            httpContext,
            authenticationScheme,
            new CookieAuthenticationOptions(),
            ticket);
    }

    // ==========================================
    // UT01 - Active Account
    // ==========================================

    [Fact]
    public async Task ValidatePrincipal_ActiveAccount_KeepsCookie()
    {
        var accounts = new FakeUserAccountRepository
        {
            Account = CreateAccount()
        };

        var permissions = new FakeUserPermissionRepository();

        permissions.Codes.Add("students.read");

        var events = new SimsCookieAuthenticationEvents(
            accounts,
            permissions);

        var context = CreateContext(
            permissions: new[] { "students.read" });

        await events.ValidatePrincipal(context);

        Assert.NotNull(context.Principal);

        Assert.True(
            context.Principal.Identity?.IsAuthenticated);

        Assert.Equal(
            ValidStamp,
            context.Principal.FindFirst(
                "SecurityStamp")?.Value);

        Assert.False(context.ShouldRenew);
    }

    // ==========================================
    // UT02 - Locked Account
    // ==========================================

    [Fact]
    public async Task ValidatePrincipal_LockedAccount_RejectsCookie()
    {
        var accounts = new FakeUserAccountRepository
        {
            Account = CreateAccount(isLocked: true)
        };

        var permissions = new FakeUserPermissionRepository();

        var events = new SimsCookieAuthenticationEvents(
            accounts,
            permissions);

        var context = CreateContext(
            permissions: new[] { "students.manage" });

        await events.ValidatePrincipal(context);

        Assert.Null(context.Principal);

        Assert.Equal(0, permissions.QueryCount);
    }

    // ==========================================
    // UT03 - Inactive Account
    // ==========================================

    [Fact]
    public async Task ValidatePrincipal_InactiveAccount_RejectsCookie()
    {
        var accounts = new FakeUserAccountRepository
        {
            Account = CreateAccount(status: "Inactive")
        };

        var permissions = new FakeUserPermissionRepository();

        var events = new SimsCookieAuthenticationEvents(
            accounts,
            permissions);

        var context = CreateContext();

        await events.ValidatePrincipal(context);

        Assert.Null(context.Principal);

        Assert.Equal(0, permissions.QueryCount);
    }

    // ==========================================
    // UT04 - Deleted Account
    // ==========================================

    [Fact]
    public async Task ValidatePrincipal_DeletedAccount_RejectsCookie()
    {
        var accounts = new FakeUserAccountRepository();

        var permissions = new FakeUserPermissionRepository();

        var events = new SimsCookieAuthenticationEvents(
            accounts,
            permissions);

        var context = CreateContext();

        await events.ValidatePrincipal(context);

        Assert.Null(context.Principal);

        Assert.Equal(0, permissions.QueryCount);
    }

    // ==========================================
    // UT05 - Revoked Permission
    // ==========================================

    [Fact]
    public async Task ValidatePrincipal_RevokedPermission_RemovesClaim()
    {
        var accounts = new FakeUserAccountRepository
        {
            Account = CreateAccount()
        };

        var permissions = new FakeUserPermissionRepository();

        permissions.Codes.Add("students.read");

        var events = new SimsCookieAuthenticationEvents(
            accounts,
            permissions);

        var context = CreateContext(
            permissions: new[]
            {
                "students.read",
                "students.manage"
            });

        await events.ValidatePrincipal(context);

        Assert.NotNull(context.Principal);

        Assert.Contains(
            context.Principal.FindAll("Permission"),
            c => c.Value == "students.read");

        Assert.DoesNotContain(
            context.Principal.FindAll("Permission"),
            c => c.Value == "students.manage");

        Assert.Equal(
            ValidStamp,
            context.Principal.FindFirst(
                "SecurityStamp")?.Value);

        Assert.True(context.ShouldRenew);
    }

    // ==========================================
    // UT06 - New Permission
    // ==========================================

    [Fact]
    public async Task ValidatePrincipal_NewPermission_AddsClaim()
    {
        var accounts = new FakeUserAccountRepository
        {
            Account = CreateAccount()
        };

        var permissions = new FakeUserPermissionRepository();

        permissions.Codes.Add("students.read");
        permissions.Codes.Add("students.manage");

        var events = new SimsCookieAuthenticationEvents(
            accounts,
            permissions);

        var context = CreateContext(
            permissions: new[] { "students.read" });

        await events.ValidatePrincipal(context);

        Assert.NotNull(context.Principal);

        Assert.Contains(
            context.Principal.FindAll("Permission"),
            c => c.Value == "students.manage");

        Assert.Equal(
            ValidStamp,
            context.Principal.FindFirst(
                "SecurityStamp")?.Value);

        Assert.True(context.ShouldRenew);
    }

    // ==========================================
    // UT07 - Invalid User ID
    // ==========================================

    [Fact]
    public async Task ValidatePrincipal_InvalidUserId_RejectsCookie()
    {
        var accounts = new FakeUserAccountRepository();

        var permissions = new FakeUserPermissionRepository();

        var events = new SimsCookieAuthenticationEvents(
            accounts,
            permissions);

        var context = CreateContext(
            userId: "invalid-user-id");

        await events.ValidatePrincipal(context);

        Assert.Null(context.Principal);

        Assert.Equal(0, accounts.QueryCount);

        Assert.Equal(0, permissions.QueryCount);
    }

    // ==========================================
    // UT08 - Missing SecurityStamp
    // ==========================================

    [Fact]
    public async Task ValidatePrincipal_MissingStamp_RejectsCookie()
    {
        var accounts = new FakeUserAccountRepository
        {
            Account = CreateAccount()
        };

        var permissions = new FakeUserPermissionRepository();

        var events = new SimsCookieAuthenticationEvents(
            accounts,
            permissions);

        var context = CreateContext(
            securityStamp: null);

        await events.ValidatePrincipal(context);

        Assert.Null(context.Principal);

        Assert.Equal(0, accounts.QueryCount);

        Assert.Equal(0, permissions.QueryCount);
    }

    // ==========================================
    // UT09 - SecurityStamp Changed After Reset
    // ==========================================

    [Fact]
    public async Task ValidatePrincipal_OldStamp_RejectsCookie()
    {
        var accounts = new FakeUserAccountRepository
        {
            Account = CreateAccount()
        };

        var permissions = new FakeUserPermissionRepository();

        var events = new SimsCookieAuthenticationEvents(
            accounts,
            permissions);

        // Simulate a cookie issued before
        // the account SecurityStamp changed.
        var context = CreateContext(
            securityStamp:
                "11111111-1111-1111-1111-111111111111");

        await events.ValidatePrincipal(context);

        Assert.Null(context.Principal);

        Assert.Equal(1, accounts.QueryCount);

        Assert.Equal(0, permissions.QueryCount);
    }

    // ==========================================
    // UT10 - Username Changed
    // ==========================================

    [Fact]
    public async Task ValidatePrincipal_UsernameChanged_PreservesStamp()
    {
        var accounts = new FakeUserAccountRepository
        {
            Account = CreateAccount(
                username: "new.admin")
        };

        var permissions = new FakeUserPermissionRepository();

        var events = new SimsCookieAuthenticationEvents(
            accounts,
            permissions);

        // Cookie still has the old username.
        var context = CreateContext(
            username: "admin");

        await events.ValidatePrincipal(context);

        Assert.NotNull(context.Principal);

        Assert.Equal(
            "new.admin",
            context.Principal.Identity?.Name);

        Assert.Equal(
            ValidStamp,
            context.Principal.FindFirst(
                "SecurityStamp")?.Value);

        Assert.True(context.ShouldRenew);
    }

    // ==========================================
    // Fake User Account Repository
    // ==========================================

    private sealed class FakeUserAccountRepository
        : IUserAccountRepository
    {
        public UserAccount? Account { get; set; }

        public int QueryCount { get; private set; }

        public Task<UserAccount?> GetByIdAsync(
            int userId,
            CancellationToken cancellationToken = default)
        {
            QueryCount++;

            var result =
                Account?.UserId == userId
                    ? Account
                    : null;

            return Task.FromResult(result);
        }

        public Task<UserAccount?> GetByUsernameAsync(
            string username,
            CancellationToken cancellationToken = default)
        {
            var result =
                Account?.Username == username
                    ? Account
                    : null;

            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<UserAccount>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<UserAccount> result =
                Account == null
                    ? Array.Empty<UserAccount>()
                    : new List<UserAccount> { Account };

            return Task.FromResult(result);
        }

        public Task AddAsync(
            UserAccount account,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(account);

            Account = account;

            return Task.CompletedTask;
        }
    }

    // ==========================================
    // Fake User Permission Repository
    // ==========================================

    private sealed class FakeUserPermissionRepository
        : IUserPermissionRepository
    {
        public List<string> Codes { get; } = new();

        public int QueryCount { get; private set; }

        public Task<IReadOnlyList<string>>
            GetPermissionsByUserIdAsync(
                int userId,
                CancellationToken cancellationToken = default)
        {
            QueryCount++;

            IReadOnlyList<string> result =
                Codes.ToList();

            return Task.FromResult(result);
        }
    }
}
