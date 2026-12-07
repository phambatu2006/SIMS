
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authentication.Cookies;

using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Web.Security;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeAuthorizationContextFactoryTests
{
    // ==========================================
    // 1. TEST PROXY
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
        var proxy =
            DispatchProxy.Create<T, TestProxy>();

        ((TestProxy)(object)proxy).Handler =
            handler;

        return proxy;
    }

    // ==========================================
    // 2. CREATE AUTHENTICATED PRINCIPAL
    // ==========================================

    private static ClaimsPrincipal CreatePrincipal(
        string? userId,
        string authenticationType =
            CookieAuthenticationDefaults
                .AuthenticationScheme,
        bool duplicateUserId = false)
    {
        var claims = new List<Claim>();

        if (userId != null)
        {
            claims.Add(
                new Claim(
                    ClaimTypes.NameIdentifier,
                    userId));

            if (duplicateUserId)
            {
                claims.Add(
                    new Claim(
                        ClaimTypes.NameIdentifier,
                        userId));
            }
        }

        var identity = new ClaimsIdentity(
            claims,
            authenticationType);

        return new ClaimsPrincipal(identity);
    }

    // ==========================================
    // 3. TEST FIXTURE
    // ==========================================

    private sealed class FactoryFixture
    {
        public IReadOnlyList<string> ActiveRoles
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

        public GradeAuthorizationContextFactory Factory
        { get; }

        public FactoryFixture()
        {
            // ==================================
            // A. ACTIVE ROLE REPOSITORY
            // ==================================

            var roleRepository =
                CreateProxy<IGradeUserRoleRepository>(
                    (method, args) =>
                    {
                        if (method.Name !=
                            "GetActiveRoleNamesAsync")
                        {
                            throw new InvalidOperationException(
                                "Unexpected Role Repository call.");
                        }

                        RoleQueryCount++;

                        QueriedRoleUserId =
                            (int)args![0]!;

                        return Task.FromResult(
                            ActiveRoles);
                    });

            // ==================================
            // B. PERMISSION REPOSITORY
            // ==================================

            var permissionRepository =
                CreateProxy<IUserPermissionRepository>(
                    (method, args) =>
                    {
                        if (method.Name !=
                            "GetPermissionsByUserIdAsync")
                        {
                            throw new InvalidOperationException(
                                "Unexpected Permission Repository call.");
                        }

                        PermissionQueryCount++;

                        QueriedPermissionUserId =
                            (int)args![0]!;

                        return Task.FromResult(
                            Permissions);
                    });

            // ==================================
            // C. CREATE ACTUAL FACTORY
            // ==================================

            Factory =
                new GradeAuthorizationContextFactory(
                    roleRepository,
                    permissionRepository);
        }
    }

    // ==========================================
    // TC01: VALID ADMIN
    // ==========================================

    [Fact]
    public async Task ValidAdmin_CanReview()
    {
        var fixture = new FactoryFixture
        {
            ActiveRoles =
                new[] { "Administrator" },

            Permissions =
                new[] { GradePermissions.Review }
        };

        var principal = CreatePrincipal("1");

        var context =
            await fixture.Factory.CreateAsync(
                principal);

        Assert.True(
            context.HasValidIdentity());

        Assert.Equal(1, context.UserId);

        Assert.True(
            context.HasRole("Administrator"));

        Assert.True(
            context.HasPermission(
                GradePermissions.Review));

        Assert.True(
            context.CanReview());

        Assert.Equal(
            1,
            fixture.RoleQueryCount);

        Assert.Equal(
            1,
            fixture.PermissionQueryCount);

        Assert.Equal(
            1,
            fixture.QueriedRoleUserId);

        Assert.Equal(
            1,
            fixture.QueriedPermissionUserId);
    }

    // ==========================================
    // TC02: VALID LECTURER
    // ==========================================

    [Fact]
    public async Task ValidLecturer_CanEnterGrades()
    {
        var fixture = new FactoryFixture
        {
            ActiveRoles =
                new[] { "Lecturer" },

            Permissions =
                new[]
                {
                    GradePermissions.View,
                    GradePermissions.Enter,
                    GradePermissions.Submit
                }
        };

        var context =
            await fixture.Factory.CreateAsync(
                CreatePrincipal("2"));

        Assert.True(
            context.HasValidIdentity());

        Assert.True(
            context.HasRole("Lecturer"));

        Assert.True(
            context.CanEnterGrades());

        Assert.True(
            context.CanSubmit());

        Assert.False(
            context.CanReview());

        Assert.False(
            context.CanPublish());
    }

    // ==========================================
    // TC03: UNAUTHENTICATED USER
    // ==========================================

    [Fact]
    public async Task AnonymousUser_IsRejected()
    {
        var fixture = new FactoryFixture
        {
            ActiveRoles =
                new[] { "Administrator" },

            Permissions =
                new[] { GradePermissions.Review }
        };

        var principal =
            new ClaimsPrincipal(
                new ClaimsIdentity());

        var context =
            await fixture.Factory.CreateAsync(
                principal);

        Assert.False(
            context.HasValidIdentity());

        Assert.False(
            context.CanReview());

        Assert.Empty(
            context.Roles);

        Assert.Empty(
            context.Permissions);

        Assert.Equal(
            0,
            fixture.RoleQueryCount);

        Assert.Equal(
            0,
            fixture.PermissionQueryCount);
    }

    // ==========================================
    // TC04: WRONG AUTHENTICATION SCHEME
    // ==========================================

    [Fact]
    public async Task WrongCookieScheme_IsRejected()
    {
        var fixture = new FactoryFixture();

        var principal =
            CreatePrincipal(
                "1",
                "OtherAuthenticationScheme");

        var context =
            await fixture.Factory.CreateAsync(
                principal);

        Assert.False(
            context.HasValidIdentity());

        Assert.False(
            context.CanReview());

        Assert.Equal(
            0,
            fixture.RoleQueryCount);

        Assert.Equal(
            0,
            fixture.PermissionQueryCount);
    }

    // ==========================================
    // TC05: INVALID USER ID
    // ==========================================

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("invalid")]
    [InlineData("")]
    public async Task InvalidUserId_IsRejected(
        string userId)
    {
        var fixture = new FactoryFixture();

        var principal =
            CreatePrincipal(userId);

        var context =
            await fixture.Factory.CreateAsync(
                principal);

        Assert.False(
            context.HasValidIdentity());

        Assert.Equal(
            0,
            fixture.RoleQueryCount);

        Assert.Equal(
            0,
            fixture.PermissionQueryCount);
    }

    // ==========================================
    // TC06: DUPLICATE USER ID CLAIMS
    // ==========================================

    [Fact]
    public async Task DuplicateUserIdClaims_AreRejected()
    {
        var fixture = new FactoryFixture();

        var principal =
            CreatePrincipal(
                "1",
                duplicateUserId: true);

        var context =
            await fixture.Factory.CreateAsync(
                principal);

        Assert.False(
            context.HasValidIdentity());

        Assert.False(
            context.CanReview());

        Assert.Equal(
            0,
            fixture.RoleQueryCount);

        Assert.Equal(
            0,
            fixture.PermissionQueryCount);
    }

    // ==========================================
    // TC07: ROLE REVOKED
    // ==========================================

    [Fact]
    public async Task RevokedRole_CannotReview()
    {
        var fixture = new FactoryFixture
        {
            ActiveRoles =
                Array.Empty<string>(),

            Permissions =
                new[] { GradePermissions.Review }
        };

        var context =
            await fixture.Factory.CreateAsync(
                CreatePrincipal("1"));

        Assert.True(
            context.HasValidIdentity());

        Assert.False(
            context.HasRole("Administrator"));

        Assert.True(
            context.HasPermission(
                GradePermissions.Review));

        Assert.False(
            context.CanReview());
    }

    // ==========================================
    // TC08: PERMISSION REVOKED
    // ==========================================

    [Fact]
    public async Task RevokedPermission_CannotReview()
    {
        var fixture = new FactoryFixture
        {
            ActiveRoles =
                new[] { "Administrator" },

            Permissions =
                Array.Empty<string>()
        };

        var context =
            await fixture.Factory.CreateAsync(
                CreatePrincipal("1"));

        Assert.True(
            context.HasValidIdentity());

        Assert.True(
            context.HasRole("Administrator"));

        Assert.False(
            context.HasPermission(
                GradePermissions.Review));

        Assert.False(
            context.CanReview());
    }

    // ==========================================
    // TC09: MULTIPLE ACTIVE ROLES
    // ==========================================

    [Fact]
    public async Task MultipleActiveRoles_AreSupported()
    {
        var fixture = new FactoryFixture
        {
            ActiveRoles =
                new[]
                {
                    "Lecturer",
                    "Administrator",
                    "Administrator"
                },

            Permissions =
                new[]
                {
                    GradePermissions.View,
                    GradePermissions.Enter,
                    GradePermissions.Review,
                    GradePermissions.Review
                }
        };

        var context =
            await fixture.Factory.CreateAsync(
                CreatePrincipal("5"));

        Assert.True(
            context.HasValidIdentity());

        Assert.Equal(
            5,
            context.UserId);

        Assert.Equal(
            2,
            context.Roles.Count);

        Assert.Equal(
            3,
            context.Permissions.Count);

        Assert.True(
            context.HasRole("Administrator"));

        Assert.True(
            context.HasRole("Lecturer"));

        Assert.True(
            context.CanReview());

        Assert.True(
            context.CanEnterGrades());
    }

    // ==========================================
    // TC10: NULL PRINCIPAL
    // ==========================================

    [Fact]
    public async Task NullPrincipal_IsRejected()
    {
        var fixture = new FactoryFixture();

        var context =
            await fixture.Factory.CreateAsync(
                null);

        Assert.False(
            context.HasValidIdentity());

        Assert.Equal(
            0,
            fixture.RoleQueryCount);

        Assert.Equal(
            0,
            fixture.PermissionQueryCount);
    }

    // ==========================================
    // TC11: MISSING USER ID
    // ==========================================

    [Fact]
    public async Task MissingUserIdClaim_IsRejected()
    {
        var fixture = new FactoryFixture();

        var principal =
            CreatePrincipal(null);

        var context =
            await fixture.Factory.CreateAsync(
                principal);

        Assert.False(
            context.HasValidIdentity());

        Assert.Equal(
            0,
            fixture.RoleQueryCount);

        Assert.Equal(
            0,
            fixture.PermissionQueryCount);
    }
}
