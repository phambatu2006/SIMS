
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Domain.Grading;
using SIMS.Web.Security;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeAuthorizedWriteServiceTests
{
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
        public string Role { get; set; } = "Administrator";

        public IReadOnlyList<string> Permissions
        { get; set; } = Array.Empty<string>();

        public bool IsAssignedLecturer
        { get; set; }

        public bool EntryExists
        { get; set; } = true;

        public int GradeServiceCalls
        { get; private set; }

        public int? ForwardedUserId
        { get; private set; }

        public string? ForwardedMethod
        { get; private set; }

        public int OwnershipCalls
        { get; private set; }

        public GradeAuthorizedWriteService Service
        { get; }

        // IMPORTANT:
        // The authentication identity is created
        // inside this constructor.
        //
        // Therefore UserId and IsAuthenticated
        // must be supplied before the principal
        // is created, not through an object
        // initializer afterward.

        public Fixture(
            int userId = 10,
            bool isAuthenticated = true)
        {
            // ==================================
            // A. AUTHENTICATED HTTP CONTEXT
            // ==================================

            var httpContext = new DefaultHttpContext();

            if (isAuthenticated)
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

                httpContext.User =
                    new ClaimsPrincipal(identity);
            }
            else
            {
                httpContext.User =
                    new ClaimsPrincipal(
                        new ClaimsIdentity());
            }

            var accessor = new HttpContextAccessor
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
                        if (method.Name !=
                            "GetActiveRoleNamesAsync")
                        {
                            throw new InvalidOperationException(
                                method.Name);
                        }

                        IReadOnlyList<string> roles =
                            new[] { Role };

                        return Task.FromResult(roles);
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

                        return Task.FromResult(
                            Permissions);
                    });

            var contextFactory =
                new GradeAuthorizationContextFactory(
                    roleRepository,
                    permissionRepository);

            // ==================================
            // D. OWNERSHIP REPOSITORY
            // ==================================

            var ownershipRepository =
                CreateProxy<IGradeOwnershipRepository>(
                    (method, args) =>
                    {
                        if (method.Name ==
                            "IsLecturerAssignedToGradeSheetAsync")
                        {
                            OwnershipCalls++;

                            return Task.FromResult(
                                IsAssignedLecturer);
                        }

                        throw new InvalidOperationException(
                            "Unexpected ownership method: " +
                            method.Name);
                    });

            var authorizationService =
                new GradeOperationAuthorizationService(
                    ownershipRepository);

            // ==================================
            // E. GRADE REPOSITORY
            // ==================================

            var gradeRepository =
                CreateProxy<IGradeRepository>(
                    (method, args) =>
                    {
                        if (method.Name ==
                            "GetEntryByIdAsync")
                        {
                            GradeEntry? entry =
                                EntryExists
                                    ? new GradeEntry
                                    {
                                        GradeEntryId = 500,
                                        GradeSheetId = 100
                                    }
                                    : null;

                            return Task.FromResult(entry);
                        }

                        throw new InvalidOperationException(
                            "Unexpected GradeRepository call: " +
                            method.Name);
                    });

            // ==================================
            // F. EXISTING GRADE SERVICE
            // ==================================

            var gradeService =
                CreateProxy<IGradeService>(
                    (method, args) =>
                    {
                        if (method.Name is not (
                            "UpdateScoreAsync" or
                            "ChangeSheetStatusAsync" or
                            "DecideApprovalAsync"))
                        {
                            throw new InvalidOperationException(
                                "Unexpected GradeService call: " +
                                method.Name);
                        }

                        GradeServiceCalls++;

                        ForwardedMethod = method.Name;

                        ForwardedUserId = (int)args![1]!;

                        return Task.FromResult(true);
                    });

            // ==================================
            // G. CREATE ACTUAL WRITE SERVICE
            // ==================================

            Service =
                new GradeAuthorizedWriteService(
                    accessor,
                    contextFactory,
                    authorizationService,
                    gradeRepository,
                    gradeService);
        }
    }

    // ==========================================
    // 3. REQUEST HELPERS
    // ==========================================

    private static UpdateGradeEntryScoreRequest
        CreateScoreRequest()
    {
        return new UpdateGradeEntryScoreRequest
        {
            GradeEntryId = 500
        };
    }

    private static ChangeGradeSheetStatusRequest
        CreateSubmitRequest()
    {
        return new ChangeGradeSheetStatusRequest
        {
            GradeSheetId = 100
        };
    }

    private static GradeApprovalDecisionRequest
        CreateApprovalRequest()
    {
        return new GradeApprovalDecisionRequest
        {
            GradeSheetId = 100
        };
    }

    // ==========================================
    // TC01: ADMIN CAN UPDATE SCORE
    // ==========================================

    [Fact]
    public async Task AdminWithEnterPermission_CanUpdate()
    {
        var fixture = new Fixture
        {
            Role = "Administrator",
            Permissions =
                new[] { GradePermissions.Enter }
        };

        var result =
            await fixture.Service.UpdateScoreAsync(
                CreateScoreRequest());

        Assert.True(result);
        Assert.Equal(1, fixture.GradeServiceCalls);
        Assert.Equal(
            "UpdateScoreAsync",
            fixture.ForwardedMethod);
    }

    // ==========================================
    // TC02: ASSIGNED LECTURER CAN UPDATE
    // ==========================================

    [Fact]
    public async Task AssignedLecturer_CanUpdate()
    {
        var fixture = new Fixture
        {
            Role = "Lecturer",
            Permissions =
                new[] { GradePermissions.Enter },
            IsAssignedLecturer = true
        };

        var result =
            await fixture.Service.UpdateScoreAsync(
                CreateScoreRequest());

        Assert.True(result);
        Assert.Equal(1, fixture.OwnershipCalls);
        Assert.Equal(1, fixture.GradeServiceCalls);
    }

    // ==========================================
    // TC03: UNASSIGNED LECTURER DENIED
    // ==========================================

    [Fact]
    public async Task UnassignedLecturer_CannotUpdate()
    {
        var fixture = new Fixture
        {
            Role = "Lecturer",
            Permissions =
                new[] { GradePermissions.Enter },
            IsAssignedLecturer = false
        };

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () => fixture.Service.UpdateScoreAsync(
                CreateScoreRequest()));

        Assert.Equal(0, fixture.GradeServiceCalls);
        Assert.Equal(1, fixture.OwnershipCalls);
    }

    // ==========================================
    // TC04: STUDENT CANNOT UPDATE
    // ==========================================

    [Fact]
    public async Task Student_CannotUpdate()
    {
        var fixture = new Fixture
        {
            Role = "Student",
            Permissions =
                new[] { GradePermissions.Enter }
        };

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () => fixture.Service.UpdateScoreAsync(
                CreateScoreRequest()));

        Assert.Equal(0, fixture.GradeServiceCalls);
    }

    // ==========================================
    // TC05: ASSIGNED LECTURER CAN SUBMIT
    // ==========================================

    [Fact]
    public async Task AssignedLecturer_CanSubmit()
    {
        var fixture = new Fixture
        {
            Role = "Lecturer",
            Permissions =
                new[] { GradePermissions.Submit },
            IsAssignedLecturer = true
        };

        var result =
            await fixture.Service.ChangeSheetStatusAsync(
                CreateSubmitRequest());

        Assert.True(result);
        Assert.Equal(
            "ChangeSheetStatusAsync",
            fixture.ForwardedMethod);
        Assert.Equal(1, fixture.GradeServiceCalls);
    }

    // ==========================================
    // TC06: LECTURER WITHOUT SUBMIT DENIED
    // ==========================================

    [Fact]
    public async Task LecturerWithoutSubmitPermission_Denied()
    {
        var fixture = new Fixture
        {
            Role = "Lecturer",
            Permissions =
                new[] { GradePermissions.Enter },
            IsAssignedLecturer = true
        };

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () =>
                fixture.Service.ChangeSheetStatusAsync(
                    CreateSubmitRequest()));

        Assert.Equal(0, fixture.GradeServiceCalls);
        Assert.Equal(0, fixture.OwnershipCalls);
    }

    // ==========================================
    // TC07: ADMIN CAN APPROVE
    // ==========================================

    [Fact]
    public async Task AdminWithReviewPermission_CanApprove()
    {
        var fixture = new Fixture
        {
            Role = "Administrator",
            Permissions =
                new[] { GradePermissions.Review }
        };

        var result =
            await fixture.Service.DecideApprovalAsync(
                CreateApprovalRequest());

        Assert.True(result);
        Assert.Equal(
            "DecideApprovalAsync",
            fixture.ForwardedMethod);
        Assert.Equal(1, fixture.GradeServiceCalls);
    }

    // ==========================================
    // TC08: LECTURER CANNOT APPROVE
    // ==========================================

    [Fact]
    public async Task Lecturer_CannotApprove()
    {
        var fixture = new Fixture
        {
            Role = "Lecturer",
            Permissions =
                new[] { GradePermissions.Review }
        };

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () =>
                fixture.Service.DecideApprovalAsync(
                    CreateApprovalRequest()));

        Assert.Equal(0, fixture.GradeServiceCalls);
    }

    // ==========================================
    // TC09: ANONYMOUS USER DENIED
    // ==========================================

    [Fact]
    public async Task AnonymousUser_CannotSubmit()
    {
        // FIX:
        // Authentication must be disabled
        // before HttpContext.User is created.

        var fixture = new Fixture(
            isAuthenticated: false)
        {
            Role = "Administrator",
            Permissions =
                new[] { GradePermissions.Submit }
        };

        await Assert.ThrowsAsync<
            UnauthorizedAccessException>(
            () =>
                fixture.Service.ChangeSheetStatusAsync(
                    CreateSubmitRequest()));

        Assert.Equal(0, fixture.GradeServiceCalls);
    }

    // ==========================================
    // TC10: TRUSTED USER ID IS FORWARDED
    // ==========================================

    [Fact]
    public async Task AuthenticatedUserId_IsForwarded()
    {
        // FIX:
        // UserId=42 is established before
        // the cookie principal is created.

        var fixture = new Fixture(
            userId: 42)
        {
            Role = "Administrator",
            Permissions =
                new[] { GradePermissions.Review }
        };

        var result =
            await fixture.Service.DecideApprovalAsync(
                CreateApprovalRequest());

        Assert.True(result);
        Assert.Equal(42, fixture.ForwardedUserId);
        Assert.Equal(1, fixture.GradeServiceCalls);
    }
}
