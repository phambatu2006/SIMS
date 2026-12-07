
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;

using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Web.Security;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeAuthorizationDependencyInjectionTests
{
    // ==========================================
    // 1. REPOSITORY TEST PROXY
    // ==========================================

    public class RepositoryProxy : DispatchProxy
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
                    "Repository proxy is not configured.");
            }

            return Handler(method, args);
        }
    }

    private static T CreateProxy<T>(
        Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        var proxy =
            DispatchProxy.Create<T, RepositoryProxy>();

        ((RepositoryProxy)(object)proxy).Handler =
            handler;

        return proxy;
    }

    // ==========================================
    // 2. FAKE ROLE REPOSITORY
    // ==========================================

    private static IGradeUserRoleRepository
        CreateRoleRepository()
    {
        return CreateProxy<IGradeUserRoleRepository>(
            (method, args) =>
            {
                if (method.Name !=
                    "GetActiveRoleNamesAsync")
                {
                    throw new InvalidOperationException(
                        "Unexpected Role Repository method.");
                }

                return Task.FromResult<
                    IReadOnlyList<string>>(
                    new[] { "Administrator" });
            });
    }

    // ==========================================
    // 3. FAKE PERMISSION REPOSITORY
    // ==========================================

    private static IUserPermissionRepository
        CreatePermissionRepository()
    {
        return CreateProxy<IUserPermissionRepository>(
            (method, args) =>
            {
                if (method.Name !=
                    "GetPermissionsByUserIdAsync")
                {
                    throw new InvalidOperationException(
                        "Unexpected Permission Repository method.");
                }

                return Task.FromResult<
                    IReadOnlyList<string>>(
                    new[] { GradePermissions.Review });
            });
    }

    // ==========================================
    // 4. CONFIGURE TEST SERVICES
    // ==========================================

    private static ServiceProvider CreateProvider(
        bool registerRoleRepository = true,
        bool registerPermissionRepository = true)
    {
        var services = new ServiceCollection();

        if (registerRoleRepository)
        {
            services.AddScoped<
                IGradeUserRoleRepository>(
                _ => CreateRoleRepository());
        }

        if (registerPermissionRepository)
        {
            services.AddScoped<
                IUserPermissionRepository>(
                _ => CreatePermissionRepository());
        }

        services.AddScoped<
            GradeAuthorizationContextFactory>();

        return services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true,
                ValidateOnBuild = false
            });
    }

    // ==========================================
    // 5. CREATE COOKIE PRINCIPAL
    // ==========================================

    private static ClaimsPrincipal CreatePrincipal(
        int userId)
    {
        var identity = new ClaimsIdentity(
            new[]
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    userId.ToString())
            },
            CookieAuthenticationDefaults
                .AuthenticationScheme);

        return new ClaimsPrincipal(identity);
    }

    // ==========================================
    // TC01: RESOLVE FACTORY
    // ==========================================

    [Fact]
    public void Factory_CanBeResolved()
    {
        using var provider = CreateProvider();

        using var scope =
            provider.CreateScope();

        var factory =
            scope.ServiceProvider
                .GetRequiredService<
                    GradeAuthorizationContextFactory>();

        Assert.NotNull(factory);
    }

    // ==========================================
    // TC02: RESOLVED FACTORY WORKS
    // ==========================================

    [Fact]
    public async Task ResolvedFactory_CreatesContext()
    {
        using var provider = CreateProvider();

        using var scope =
            provider.CreateScope();

        var factory =
            scope.ServiceProvider
                .GetRequiredService<
                    GradeAuthorizationContextFactory>();

        var context =
            await factory.CreateAsync(
                CreatePrincipal(1));

        Assert.True(
            context.HasValidIdentity());

        Assert.Equal(
            1,
            context.UserId);

        Assert.True(
            context.HasRole("Administrator"));

        Assert.True(
            context.HasPermission(
                GradePermissions.Review));

        Assert.True(
            context.CanReview());
    }

    // ==========================================
    // TC03: MISSING ROLE REPOSITORY
    // ==========================================

    [Fact]
    public void MissingRoleRepository_ResolutionFails()
    {
        using var provider = CreateProvider(
            registerRoleRepository: false);

        using var scope =
            provider.CreateScope();

        Assert.Throws<InvalidOperationException>(
            () =>
                scope.ServiceProvider
                    .GetRequiredService<
                        GradeAuthorizationContextFactory>());
    }

    // ==========================================
    // TC04: MISSING PERMISSION REPOSITORY
    // ==========================================

    [Fact]
    public void MissingPermissionRepository_ResolutionFails()
    {
        using var provider = CreateProvider(
            registerPermissionRepository: false);

        using var scope =
            provider.CreateScope();

        Assert.Throws<InvalidOperationException>(
            () =>
                scope.ServiceProvider
                    .GetRequiredService<
                        GradeAuthorizationContextFactory>());
    }

    // ==========================================
    // TC05: SCOPED LIFETIME
    // ==========================================

    [Fact]
    public void Factory_UsesScopedLifetime()
    {
        using var provider = CreateProvider();

        GradeAuthorizationContextFactory first;

        using (var scope1 = provider.CreateScope())
        {
            var factory1 =
                scope1.ServiceProvider
                    .GetRequiredService<
                        GradeAuthorizationContextFactory>();

            var factory2 =
                scope1.ServiceProvider
                    .GetRequiredService<
                        GradeAuthorizationContextFactory>();

            // Same instance within one scope.

            Assert.Same(
                factory1,
                factory2);

            first = factory1;
        }

        using var scope2 =
            provider.CreateScope();

        var second =
            scope2.ServiceProvider
                .GetRequiredService<
                    GradeAuthorizationContextFactory>();

        // Different instances across scopes.

        Assert.NotSame(
            first,
            second);
    }
}
