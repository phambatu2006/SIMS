
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Web.Security;

using Xunit;

namespace SIMS.Tests;

public sealed class HttpGradeAuthorizationContextProviderTests
{
    // ==========================================
    // 1. REPOSITORY TEST PROXY
    // ==========================================

    public class TestProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?>?
            Handler
        { get; set; }

        protected override object? Invoke(
            MethodInfo? method,
            object?[]? args)
        {
            if (method == null || Handler == null)
            {
                throw new InvalidOperationException(
                    "Test proxy is not configured.");
            }

            return Handler(method, args);
        }
    }

    private static T CreateProxy<T>(
        Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        var instance =
            DispatchProxy.Create<T, TestProxy>();

        ((TestProxy)(object)instance).Handler =
            handler;

        return instance;
    }

    // ==========================================
    // 2. TEST FIXTURE
    // ==========================================

    private sealed class Fixture
    {
        public IReadOnlyList<string> Roles
        { get; set; } = Array.Empty<string>();

        public IReadOnlyList<string> Permissions
        { get; set; } = Array.Empty<string>();

        public int RoleQueryCount
        { get; private set; }

        public int PermissionQueryCount
        { get; private set; }

        public int? QueriedRoleUserId
        { get; private set; }

        public int? QueriedPermissionUserId
        { get; private set; }

        public IGradeAuthorizationContextProvider Provider
        { get; }

        public Fixture(
            string? userId = "10",
            bool isAuthenticated = true,
            bool hasHttpContext = true,
            string authenticationScheme =
                CookieAuthenticationDefaults
                    .AuthenticationScheme)
        {
            // ==================================
            // A. HTTP CONTEXT
            // ==================================

            var accessor =
                new HttpContextAccessor();

            if (hasHttpContext)
            {
                var httpContext =
                    new DefaultHttpContext();

                if (isAuthenticated)
                {
                    var claims = new List<Claim>();

                    if (userId != null)
                    {
                        claims.Add(
                            new Claim(
                                ClaimTypes.NameIdentifier,
                                userId));
                    }

                    httpContext.User =
                        new ClaimsPrincipal(
                            new ClaimsIdentity(
                                claims,
                                authenticationScheme));
                }
                else
                {
                    httpContext.User =
                        new ClaimsPrincipal(
                            new ClaimsIdentity());
                }

                accessor.HttpContext =
                    httpContext;
            }

            // ==================================
            // B. ROLE REPOSITORY
            // ==================================

            var roleRepository =
                CreateProxy<IGradeUserRoleRepository>(
                    (method, args) =>
                    {
                        if (method.Name !=
                            "GetActiveRoleNamesAsync")
                        {
                            throw new InvalidOperationException(
                                method.Name);
                        }

                        RoleQueryCount++;

                        QueriedRoleUserId =
                            (int)args![0]!;

                        return Task.FromResult(Roles);
                    });

            // ==================================
            // C. PERMISSION REPOSITORY
            // ==================================

            var permissionRepository =
                CreateProxy<IUserPermissionRepository>(
                    (method, args) =>
                    {
                        if (method.Name !=
                            "GetPermissionsByUserIdAsync")
                        {
                            throw new InvalidOperationException(
                                method.Name);
                        }

                        PermissionQueryCount++;

                        QueriedPermissionUserId =
                            (int)args![0]!;

                        return Task.FromResult(
                            Permissions);
                    });

            // ==================================
            // D. REAL FACTORY
            // ==================================

            var factory =
                new GradeAuthorizationContextFactory(
                    roleRepository,
                    permissionRepository);

            // ==================================
            // E. REAL HTTP PROVIDER
            // ==================================

            Provider =
                new HttpGradeAuthorizationContextProvider(
                    accessor,
                    factory);
        }
    }

    // ==========================================
    // TC01: ADMIN WITH REVIEW PERMISSION
    // ==========================================

    [Fact]
    public async Task ValidAdmin_CanReview()
    {
        var fixture = new Fixture
        {
            Roles = new[] { "Administrator" },
            Permissions = new[]
            {
                GradePermissions.Review
            }
        };

        var context =
            await fixture.Provider.GetCurrentAsync();

        Assert.True(context.HasValidIdentity());
        Assert.Equal(10, context.UserId);
        Assert.True(context.CanReview());

        Assert.Equal(1, fixture.RoleQueryCount);
        Assert.Equal(1, fixture.PermissionQueryCount);
    }

    // ==========================================
    // TC02: LECTURER WITH ENTER PERMISSION
    // ==========================================

    [Fact]
    public async Task ValidLecturer_CanEnterGrades()
    {
        var fixture = new Fixture
        {
            Roles = new[] { "Lecturer" },
            Permissions = new[]
            {
                GradePermissions.Enter
            }
        };

        var context =
            await fixture.Provider.GetCurrentAsync();

        Assert.True(context.HasValidIdentity());
        Assert.True(context.CanEnterGrades());
        Assert.False(context.CanReview());
    }

    // ==========================================
    // TC03: ANONYMOUS USER
    // ==========================================

    [Fact]
    public async Task AnonymousUser_IsRejected()
    {
        var fixture = new Fixture(
            isAuthenticated: false)
        {
            Roles = new[] { "Administrator" },
            Permissions = new[]
            {
                GradePermissions.Review
            }
        };

        var context =
            await fixture.Provider.GetCurrentAsync();

        Assert.False(context.HasValidIdentity());
        Assert.False(context.CanReview());

        Assert.Equal(0, fixture.RoleQueryCount);
        Assert.Equal(0, fixture.PermissionQueryCount);
    }

    // ==========================================
    // TC04: HTTP CONTEXT IS MISSING
    // ==========================================

    [Fact]
    public async Task MissingHttpContext_IsRejected()
    {
        var fixture = new Fixture(
            hasHttpContext: false);

        var context =
            await fixture.Provider.GetCurrentAsync();

        Assert.False(context.HasValidIdentity());
        Assert.Equal(0, context.UserId);
        Assert.Empty(context.Roles);
        Assert.Empty(context.Permissions);

        Assert.Equal(0, fixture.RoleQueryCount);
        Assert.Equal(0, fixture.PermissionQueryCount);
    }

    // ==========================================
    // TC05: WRONG AUTHENTICATION SCHEME
    // ==========================================

    [Fact]
    public async Task WrongScheme_IsRejected()
    {
        var fixture = new Fixture(
            authenticationScheme: "OtherScheme")
        {
            Roles = new[] { "Administrator" },
            Permissions = new[]
            {
                GradePermissions.Review
            }
        };

        var context =
            await fixture.Provider.GetCurrentAsync();

        Assert.False(context.HasValidIdentity());
        Assert.False(context.CanReview());

        Assert.Equal(0, fixture.RoleQueryCount);
        Assert.Equal(0, fixture.PermissionQueryCount);
    }

    // ==========================================
    // TC06: INVALID USER ID
    // ==========================================

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("invalid")]
    [InlineData("")]
    public async Task InvalidUserId_IsRejected(
        string userId)
    {
        var fixture = new Fixture(
            userId: userId);

        var context =
            await fixture.Provider.GetCurrentAsync();

        Assert.False(context.HasValidIdentity());

        Assert.Equal(0, fixture.RoleQueryCount);
        Assert.Equal(0, fixture.PermissionQueryCount);
    }

    // ==========================================
    // TC07: ROLE REVOKED
    // ==========================================

    [Fact]
    public async Task RevokedRole_CannotReview()
    {
        var fixture = new Fixture
        {
            Roles = Array.Empty<string>(),
            Permissions = new[]
            {
                GradePermissions.Review
            }
        };

        var context =
            await fixture.Provider.GetCurrentAsync();

        Assert.True(context.HasValidIdentity());
        Assert.False(context.CanReview());
        Assert.Empty(context.Roles);

        Assert.Equal(1, fixture.RoleQueryCount);
        Assert.Equal(1, fixture.PermissionQueryCount);
    }

    // ==========================================
    // TC08: PERMISSION REVOKED
    // ==========================================

    [Fact]
    public async Task RevokedPermission_CannotReview()
    {
        var fixture = new Fixture
        {
            Roles = new[] { "Administrator" },
            Permissions = Array.Empty<string>()
        };

        var context =
            await fixture.Provider.GetCurrentAsync();

        Assert.True(context.HasValidIdentity());
        Assert.True(context.HasRole("Administrator"));
        Assert.False(context.CanReview());

        Assert.Equal(1, fixture.RoleQueryCount);
        Assert.Equal(1, fixture.PermissionQueryCount);
    }

    // ==========================================
    // TC09: AUTHENTICATED USER ID
    // ==========================================

    [Fact]
    public async Task UsesAuthenticatedUserId()
    {
        // The identity is created with UserId=42
        // before the Provider is constructed.

        var fixture = new Fixture(
            userId: "42")
        {
            Roles = new[] { "Administrator" },
            Permissions = new[]
            {
                GradePermissions.Review
            }
        };

        var context =
            await fixture.Provider.GetCurrentAsync();

        Assert.True(context.HasValidIdentity());
        Assert.Equal(42, context.UserId);

        Assert.Equal(
            42,
            fixture.QueriedRoleUserId);

        Assert.Equal(
            42,
            fixture.QueriedPermissionUserId);
    }

    // ==========================================
    // TC10: CANCELLATION
    // ==========================================

    [Fact]
    public async Task CancelledToken_StopsOperation()
    {
        var fixture = new Fixture
        {
            Roles = new[] { "Administrator" },
            Permissions = new[]
            {
                GradePermissions.Review
            }
        };

        using var cts =
            new CancellationTokenSource();

        cts.Cancel();

        await Assert.ThrowsAnyAsync<
            OperationCanceledException>(
            () => fixture.Provider.GetCurrentAsync(
                cts.Token));

        Assert.Equal(0, fixture.RoleQueryCount);
        Assert.Equal(0, fixture.PermissionQueryCount);
    }
}
