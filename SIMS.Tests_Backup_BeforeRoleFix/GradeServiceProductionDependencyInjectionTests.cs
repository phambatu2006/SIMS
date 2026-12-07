
using System;
using System.Reflection;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Web.Security;

using Xunit;

namespace SIMS.Tests;

public sealed class
    GradeServiceProductionDependencyInjectionTests
{
    // ==========================================
    // 1. CREATE REAL WEB APPLICATION FACTORY
    // ==========================================

    // GradeAuthorizedWriteService is a public
    // type from the SIMS.Web assembly.
    //
    // WebApplicationFactory uses its assembly
    // to locate the real application entry point.

    private static WebApplicationFactory<
        GradeAuthorizedWriteService> CreateFactory()
    {
        return new WebApplicationFactory<
            GradeAuthorizedWriteService>();
    }

    // ==========================================
    // TC01: PRODUCTION GRADE SERVICE RESOLVES
    // ==========================================

    [Fact]
    public void ProductionDI_ResolvesGradeService()
    {
        using var factory = CreateFactory();

        using var scope =
            factory.Services.CreateScope();

        var service =
            scope.ServiceProvider
                .GetRequiredService<IGradeService>();

        Assert.NotNull(service);

        Assert.IsType<GradeService>(service);
    }

    // ==========================================
    // TC02: AUTHORIZATION PROVIDER RESOLVES
    // ==========================================

    [Fact]
    public void ProductionDI_ResolvesAuthorizationProvider()
    {
        using var factory = CreateFactory();

        using var scope =
            factory.Services.CreateScope();

        var provider =
            scope.ServiceProvider
                .GetRequiredService<
                    IGradeAuthorizationContextProvider>();

        Assert.NotNull(provider);

        Assert.IsType<
            HttpGradeAuthorizationContextProvider>(
                provider);
    }

    // ==========================================
    // TC03: OPERATION AUTHORIZATION RESOLVES
    // ==========================================

    [Fact]
    public void ProductionDI_ResolvesOperationAuthorization()
    {
        using var factory = CreateFactory();

        using var scope =
            factory.Services.CreateScope();

        var service =
            scope.ServiceProvider
                .GetRequiredService<
                    GradeOperationAuthorizationService>();

        Assert.NotNull(service);
    }

    // ==========================================
    // TC04: AUTHORIZED WRITE SERVICE RESOLVES
    // ==========================================

    [Fact]
    public void ProductionDI_ResolvesAuthorizedWrite()
    {
        using var factory = CreateFactory();

        using var scope =
            factory.Services.CreateScope();

        var service =
            scope.ServiceProvider
                .GetRequiredService<
                    GradeAuthorizedWriteService>();

        Assert.NotNull(service);
    }

    // ==========================================
    // TC05: GRADE SERVICE HAS AUTHORIZATION
    // ==========================================

    [Fact]
    public void ProductionDI_GradeServiceHasAuthorization()
    {
        using var factory = CreateFactory();

        using var scope =
            factory.Services.CreateScope();

        var service =
            scope.ServiceProvider
                .GetRequiredService<IGradeService>();

        var implementation =
            Assert.IsType<GradeService>(service);

        // Verify the actual resolved instance
        // contains the authorization provider.

        var providerField =
            typeof(GradeService).GetField(
                "_authorizationContextProvider",
                BindingFlags.Instance |
                BindingFlags.NonPublic);

        Assert.NotNull(providerField);

        var provider =
            providerField.GetValue(implementation);

        Assert.NotNull(provider);

        Assert.IsAssignableFrom<
            IGradeAuthorizationContextProvider>(
                provider);

        // Verify the same instance also has
        // the operation authorization service.

        var authorizationField =
            typeof(GradeService).GetField(
                "_operationAuthorizationService",
                BindingFlags.Instance |
                BindingFlags.NonPublic);

        Assert.NotNull(authorizationField);

        var authorization =
            authorizationField.GetValue(
                implementation);

        Assert.NotNull(authorization);

        Assert.IsType<
            GradeOperationAuthorizationService>(
                authorization);
    }

    // ==========================================
    // TC06: GRADE SERVICE IS SCOPED
    // ==========================================

    [Fact]
    public void ProductionDI_GradeServiceUsesScopedLifetime()
    {
        using var factory = CreateFactory();

        IGradeService firstService;

        using (var firstScope =
            factory.Services.CreateScope())
        {
            var service1 =
                firstScope.ServiceProvider
                    .GetRequiredService<IGradeService>();

            var service2 =
                firstScope.ServiceProvider
                    .GetRequiredService<IGradeService>();

            Assert.Same(service1, service2);

            firstService = service1;
        }

        using var secondScope =
            factory.Services.CreateScope();

        var secondService =
            secondScope.ServiceProvider
                .GetRequiredService<IGradeService>();

        Assert.NotSame(
            firstService,
            secondService);
    }
}
