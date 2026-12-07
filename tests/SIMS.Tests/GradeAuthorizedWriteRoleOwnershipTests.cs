
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Web.Security;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeAuthorizedWriteRoleOwnershipTests
{
    private const int UserId = 10;
    private const int GradeSheetId = 100;

    // ==========================================
    // 1. GENERIC TEST PROXY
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
        public bool IsAuthenticated { get; set; } = true;

        public string Role { get; set; } = "Lecturer";

        public bool HasSubmitPermission { get; set; } = true;

        public bool IsAssignedLecturer { get; set; } = true;

        public int OwnershipCalls { get; private set; }

        public int GradeWriteCalls { get; private set; }

        public int? RecordedActorId { get; private set; }

        public int? RecordedGradeSheetId { get; private set; }

        public GradeAuthorizedWriteService CreateService()
        {
            // ==================================
            // A. AUTHENTICATED HTTP PRINCIPAL
            // ==================================

            var claims = new List<Claim>
            {
                new(
                    ClaimTypes.NameIdentifier,
                    UserId.ToString()),

                new(
                    ClaimTypes.Name,
                    "Grade Test Account")
            };

            var identity = IsAuthenticated
                ? new ClaimsIdentity(
                    claims,
                    CookieAuthenticationDefaults
                        .AuthenticationScheme)
                : new ClaimsIdentity();

            var httpContext =
                new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                };

            var accessor =
                new HttpContextAccessor
                {
                    HttpContext = httpContext
                };

            // ==================================
            // B. ACTIVE ROLE REPOSITORY
            // ==================================

            var roleRepository =
                CreateProxy<IGradeUserRoleRepository>(
                    (method, args) =>
                    {
                        Assert.Equal(
                            "GetActiveRoleNamesAsync",
                            method.Name);

                        Assert.Equal(
                            UserId,
                            (int)args![0]!);

                        IReadOnlyList<string> roles =
                            new[] { Role };

                        return Task.FromResult(roles);
                    });

            // ==================================
            // C. EFFECTIVE PERMISSIONS
            // ==================================

            var permissionRepository =
                CreateProxy<IUserPermissionRepository>(
                    (method, args) =>
                    {
                        Assert.Equal(
                            "GetPermissionsByUserIdAsync",
                            method.Name);

                        Assert.Equal(
                            UserId,
                            (int)args![0]!);

                        IReadOnlyList<string> permissions =
                            HasSubmitPermission
                                ? new[]
                                {
                                    GradePermissions.Submit
                                }
                                : Array.Empty<string>();

                        return Task.FromResult(
                            permissions);
                    });

            // ==================================
            // D. LECTURER OWNERSHIP
            // ==================================

            var ownershipRepository =
                CreateProxy<IGradeOwnershipRepository>(
                    (method, args) =>
                    {
                        Assert.Equal(
                            "IsLecturerAssignedToGradeSheetAsync",
                            method.Name);

                        OwnershipCalls++;

                        Assert.Equal(
                            UserId,
                            (int)args![0]!);

                        Assert.Equal(
                            GradeSheetId,
                            (int)args[1]!);

                        return Task.FromResult(
                            IsAssignedLecturer);
                    });

            // ==================================
            // E. GRADE SERVICE TEST DOUBLE
            // ==================================

            var gradeService =
                CreateProxy<IGradeService>(
                    (method, args) =>
                    {
                        Assert.Equal(
                            "ChangeSheetStatusAsync",
                            method.Name);

                        GradeWriteCalls++;

                        var request =
                            Assert.IsType<
                                ChangeGradeSheetStatusRequest>(
                                args![0]);

                        RecordedGradeSheetId =
                            request.GradeSheetId;

                        RecordedActorId =
                            (int)args[1]!;

                        // No database writes.
                        return Task.FromResult(true);
                    });

            // ==================================
            // F. UNUSED GRADE REPOSITORY
            // ==================================

            // Submission already receives a
            // GradeSheetId. The write wrapper
            // does not need to read GradeEntry.

            var gradeRepository =
                CreateProxy<IGradeRepository>(
                    (method, args) =>
                    {
                        throw new InvalidOperationException(
                            "Unexpected GradeRepository call: " +
                            method.Name);
                    });

            // ==================================
            // G. EXISTING SECURITY SERVICES
            // ==================================

            var contextFactory =
                new GradeAuthorizationContextFactory(
                    roleRepository,
                    permissionRepository);

            var authorizationService =
                new GradeOperationAuthorizationService(
                    ownershipRepository);

            return new GradeAuthorizedWriteService(
                accessor,
                contextFactory,
                authorizationService,
                gradeRepository,
                gradeService);
        }
    }

    // ==========================================
    // 3. SUBMISSION REQUEST
    // ==========================================

    private static ChangeGradeSheetStatusRequest
        CreateRequest()
    {
        return new ChangeGradeSheetStatusRequest
        {
            GradeSheetId = GradeSheetId,
            Status = GradeSheetWorkflow.Submitted,
            RowVersion = new byte[8]
        };
    }

    // ==========================================
    // TC01: ASSIGNED LECTURER
    // ==========================================

    [Fact]
    public async Task AssignedLecturer_CanSubmit()
    {
        var fixture = new Fixture
        {
            Role = "Lecturer",
            HasSubmitPermission = true,
            IsAssignedLecturer = true
        };

        var service = fixture.CreateService();

        var result =
            await service.ChangeSheetStatusAsync(
                CreateRequest());

        Assert.True(result);

        Assert.Equal(1, fixture.OwnershipCalls);
        Assert.Equal(1, fixture.GradeWriteCalls);

        // The actor comes from authenticated
        // identity, never from request body.

        Assert.Equal(
            UserId,
            fixture.RecordedActorId);

        Assert.Equal(
            GradeSheetId,
            fixture.RecordedGradeSheetId);
    }

    // ==========================================
    // TC02: UNASSIGNED LECTURER
    // ==========================================

    [Fact]
    public async Task UnassignedLecturer_CannotSubmit()
    {
        var fixture = new Fixture
        {
            Role = "Lecturer",
            HasSubmitPermission = true,
            IsAssignedLecturer = false
        };

        var service = fixture.CreateService();

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () => service.ChangeSheetStatusAsync(
                CreateRequest()));

        Assert.Equal(1, fixture.OwnershipCalls);
        Assert.Equal(0, fixture.GradeWriteCalls);
    }

    // ==========================================
    // TC03: LECTURER WITHOUT PERMISSION
    // ==========================================

    [Fact]
    public async Task LecturerWithoutPermission_CannotSubmit()
    {
        var fixture = new Fixture
        {
            Role = "Lecturer",
            HasSubmitPermission = false,
            IsAssignedLecturer = true
        };

        var service = fixture.CreateService();

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () => service.ChangeSheetStatusAsync(
                CreateRequest()));

        Assert.Equal(0, fixture.OwnershipCalls);
        Assert.Equal(0, fixture.GradeWriteCalls);
    }

    // ==========================================
    // TC04: STUDENT WITH SUBMIT PERMISSION
    // ==========================================

    [Fact]
    public async Task StudentWithSubmitPermission_CannotSubmit()
    {
        var fixture = new Fixture
        {
            Role = "Student",
            HasSubmitPermission = true
        };

        var service = fixture.CreateService();

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () => service.ChangeSheetStatusAsync(
                CreateRequest()));

        Assert.Equal(0, fixture.OwnershipCalls);
        Assert.Equal(0, fixture.GradeWriteCalls);
    }

    // ==========================================
    // TC05: ADMIN WITH SUBMIT PERMISSION
    // ==========================================

    [Fact]
    public async Task AdminWithPermission_CanSubmit()
    {
        var fixture = new Fixture
        {
            Role = "Administrator",
            HasSubmitPermission = true,
            IsAssignedLecturer = false
        };

        var service = fixture.CreateService();

        var result =
            await service.ChangeSheetStatusAsync(
                CreateRequest());

        Assert.True(result);

        // Admin is not required to be
        // assigned as Lecturer.

        Assert.Equal(0, fixture.OwnershipCalls);
        Assert.Equal(1, fixture.GradeWriteCalls);

        Assert.Equal(
            UserId,
            fixture.RecordedActorId);
    }

    // ==========================================
    // TC06: ADMIN WITHOUT PERMISSION
    // ==========================================

    [Fact]
    public async Task AdminWithoutPermission_CannotSubmit()
    {
        var fixture = new Fixture
        {
            Role = "Administrator",
            HasSubmitPermission = false
        };

        var service = fixture.CreateService();

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () => service.ChangeSheetStatusAsync(
                CreateRequest()));

        Assert.Equal(0, fixture.OwnershipCalls);
        Assert.Equal(0, fixture.GradeWriteCalls);
    }

    // ==========================================
    // TC07: UNAUTHENTICATED USER
    // ==========================================

    [Fact]
    public async Task AnonymousUser_CannotSubmit()
    {
        var fixture = new Fixture
        {
            IsAuthenticated = false,
            Role = "Administrator",
            HasSubmitPermission = true
        };

        var service = fixture.CreateService();

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () => service.ChangeSheetStatusAsync(
                CreateRequest()));

        Assert.Equal(0, fixture.OwnershipCalls);
        Assert.Equal(0, fixture.GradeWriteCalls);
    }
}
