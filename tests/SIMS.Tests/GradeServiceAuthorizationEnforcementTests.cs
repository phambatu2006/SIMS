
using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Web.Security;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeServiceAuthorizationEnforcementTests
{
    // ==========================================
    // 1. CREATE PRODUCTION APPLICATION
    // ==========================================

    private static WebApplicationFactory<
        GradeAuthorizedWriteService> CreateFactory()
    {
        return new WebApplicationFactory<
            GradeAuthorizedWriteService>();
    }

    // ==========================================
    // 2. GET AUTHORIZATION METHOD
    // ==========================================

    // This test targets the existing private
    // authorization guard in GradeService.
    //
    // It does not modify production code.

    private static MethodInfo GetAuthorizationMethod()
    {
        var method = typeof(GradeService).GetMethod(
            "EnforceWriteAuthorizationAsync",
            BindingFlags.Instance |
            BindingFlags.NonPublic);

        Assert.NotNull(method);

        return method!;
    }

    // ==========================================
    // 3. INVOKE EXISTING AUTHORIZATION GUARD
    // ==========================================

    private static async Task InvokeAuthorizationAsync(
        GradeService service,
        int userId,
        int gradeSheetId,
        string permission)
    {
        var method = GetAuthorizationMethod();

        object? result;

        try
        {
            result = method.Invoke(
                service,
                new object[]
                {
                    userId,
                    gradeSheetId,
                    permission,
                    CancellationToken.None
                });
        }
        catch (TargetInvocationException ex)
            when (ex.InnerException != null)
        {
            System.Runtime.ExceptionServices
                .ExceptionDispatchInfo.Capture(
                    ex.InnerException).Throw();

            throw;
        }

        var task = Assert.IsAssignableFrom<Task>(
            result);

        await task;
    }

    // ==========================================
    // TC01-TC03: ANONYMOUS USER DENIED
    // ==========================================

    [Theory]
    [InlineData("grades.enter")]
    [InlineData("grades.submit")]
    [InlineData("grades.review")]
    public async Task AnonymousUser_CannotPerformGradeOperation(
        string permission)
    {
        // Create the application's actual
        // dependency injection container.

        using var factory = CreateFactory();

        using var scope =
            factory.Services.CreateScope();

        var service =
            scope.ServiceProvider
                .GetRequiredService<IGradeService>();

        var gradeService =
            Assert.IsType<GradeService>(
                service);

        // No HTTP request exists inside
        // this test's service scope.
        //
        // Therefore there is no
        // authenticated SIMS user.

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () => InvokeAuthorizationAsync(
                gradeService,
                userId: 1,
                gradeSheetId: 1,
                permission: permission));
    }

    // ==========================================
    // TC04: PRODUCTION SERVICE CONTAINS GUARD
    // ==========================================

    [Fact]
    public void GradeService_HasAuthorizationGuard()
    {
        var method = GetAuthorizationMethod();

        Assert.Equal(
            typeof(Task),
            method.ReturnType);

        var parameters =
            method.GetParameters();

        Assert.Equal(4, parameters.Length);

        Assert.Equal(
            typeof(int),
            parameters[0].ParameterType);

        Assert.Equal(
            typeof(int),
            parameters[1].ParameterType);

        Assert.Equal(
            typeof(string),
            parameters[2].ParameterType);

        Assert.Equal(
            typeof(CancellationToken),
            parameters[3].ParameterType);
    }
}
