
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

public sealed class GradeAuthorizedWriteRemainingSecurityTests
{
    private const int TestUserId = 10;
    private const int TestSheetId = 100;
    private const long TestEntryId = 200;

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
        public string Role { get; set; } = "Lecturer";

        public bool IsAuthenticated { get; set; } = true;

        public bool HasPermission { get; set; } = true;

        public bool IsAssignedLecturer { get; set; } = true;

        public string RequiredPermission { get; set; } =
            GradePermissions.Enter;

        public int RoleLookups { get; private set; }

        public int PermissionLookups { get; private set; }

        public int EntryLookups { get; private set; }

        public int OwnershipLookups { get; private set; }

        public int WriteCalls { get; private set; }

        public int? ActualActorId { get; private set; }

        public string? CalledOperation { get; private set; }

        public GradeAuthorizedWriteService CreateService()
        {
            // A. HTTP AUTHENTICATED IDENTITY

            var claims = new List<Claim>
            {
                new(
                    ClaimTypes.NameIdentifier,
                    TestUserId.ToString()),

                new(
                    ClaimTypes.Name,
                    "Grade Security Test")
            };

            var identity = IsAuthenticated
                ? new ClaimsIdentity(
                    claims,
                    CookieAuthenticationDefaults
                        .AuthenticationScheme)
                : new ClaimsIdentity();

            var accessor = new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            };

            // B. ACTIVE ROLES

            var roleRepository =
                CreateProxy<IGradeUserRoleRepository>(
                    (method, args) =>
                    {
                        Assert.Equal(
                            "GetActiveRoleNamesAsync",
                            method.Name);

                        Assert.Equal(
                            TestUserId,
                            (int)args![0]!);

                        RoleLookups++;

                        IReadOnlyList<string> roles =
                            new[] { Role };

                        return Task.FromResult(roles);
                    });

            // C. EFFECTIVE PERMISSIONS

            var permissionRepository =
                CreateProxy<IUserPermissionRepository>(
                    (method, args) =>
                    {
                        Assert.Equal(
                            "GetPermissionsByUserIdAsync",
                            method.Name);

                        Assert.Equal(
                            TestUserId,
                            (int)args![0]!);

                        PermissionLookups++;

                        IReadOnlyList<string> permissions =
                            HasPermission
                                ? new[] { RequiredPermission }
                                : Array.Empty<string>();

                        return Task.FromResult(permissions);
                    });

            // D. LECTURER OWNERSHIP

            var ownershipRepository =
                CreateProxy<IGradeOwnershipRepository>(
                    (method, args) =>
                    {
                        Assert.Equal(
                            "IsLecturerAssignedToGradeSheetAsync",
                            method.Name);

                        Assert.Equal(
                            TestUserId,
                            (int)args![0]!);

                        Assert.Equal(
                            TestSheetId,
                            (int)args[1]!);

                        OwnershipLookups++;

                        return Task.FromResult(
                            IsAssignedLecturer);
                    });

            // E. GRADE REPOSITORY

            var gradeRepository =
                CreateProxy<IGradeRepository>(
                    (method, args) =>
                    {
                        Assert.Equal(
                            "GetEntryByIdAsync",
                            method.Name);

                        Assert.Equal(
                            TestEntryId,
                            (long)args![0]!);

                        EntryLookups++;

                        GradeEntry? entry = new GradeEntry
                        {
                            GradeEntryId = TestEntryId,
                            GradeSheetId = TestSheetId,
                            EnrollmentId = 1,
                            ComponentId = 1,
                            Score = 7m
                        };

                        return Task.FromResult(entry);
                    });

            // F. GRADE SERVICE

            var gradeService =
                CreateProxy<IGradeService>(
                    (method, args) =>
                    {
                        Assert.True(
                            method.Name is
                                "UpdateScoreAsync" or
                                "DecideApprovalAsync");

                        WriteCalls++;

                        CalledOperation = method.Name;

                        ActualActorId = (int)args![1]!;

                        if (method.Name == "UpdateScoreAsync")
                        {
                            var request =
                                Assert.IsType<
                                    UpdateGradeEntryScoreRequest>(
                                    args[0]);

                            Assert.Equal(
                                TestEntryId,
                                request.GradeEntryId);
                        }
                        else
                        {
                            var request =
                                Assert.IsType<
                                    GradeApprovalDecisionRequest>(
                                    args[0]);

                            Assert.Equal(
                                TestSheetId,
                                request.GradeSheetId);
                        }

                        return Task.FromResult(true);
                    });

            // G. REAL AUTHORIZATION SERVICES

            var contextFactory =
                new GradeAuthorizationContextFactory(
                    roleRepository,
                    permissionRepository);

            var authorization =
                new GradeOperationAuthorizationService(
                    ownershipRepository);

            return new GradeAuthorizedWriteService(
                accessor,
                contextFactory,
                authorization,
                gradeRepository,
                gradeService);
        }
    }

    // ==========================================
    // 3. REQUEST FACTORIES
    // ==========================================

    private static UpdateGradeEntryScoreRequest
        CreateUpdateRequest()
    {
        return new UpdateGradeEntryScoreRequest
        {
            GradeEntryId = TestEntryId,
            Score = 8m,
            Reason = "Verified score correction",
            ExpectedScore = 7m,
            HasExpectedSnapshot = true
        };
    }

    private static GradeApprovalDecisionRequest
        CreateApprovalRequest(string decision)
    {
        return new GradeApprovalDecisionRequest
        {
            GradeSheetId = TestSheetId,
            Decision = decision,
            Reason = decision == "Returned"
                ? "Please correct the scores."
                : "Scores verified.",
            RowVersion = new byte[8]
        };
    }

    // ==========================================
    // 4. UPDATE SCORE AUTHORIZATION
    // ==========================================

    // TC01: Assigned Lecturer + permission
    // TC02: Unassigned Lecturer
    // TC03: Lecturer without permission
    // TC04: Admin + permission
    // TC05: Admin without permission
    // TC06: Student given enter permission
    // TC07: Anonymous user

    [Theory]
    [InlineData("Lecturer", true, true, true, true)]
    [InlineData("Lecturer", true, false, true, false)]
    [InlineData("Lecturer", false, true, true, false)]
    [InlineData("Administrator", true, false, true, true)]
    [InlineData("Administrator", false, false, true, false)]
    [InlineData("Student", true, true, true, false)]
    [InlineData("Administrator", true, false, false, false)]
    public async Task UpdateScore_EnforcesRolePermissionAndOwnership(
        string role,
        bool hasPermission,
        bool isAssigned,
        bool authenticated,
        bool expectedAllowed)
    {
        var fixture = new Fixture
        {
            Role = role,
            HasPermission = hasPermission,
            IsAssignedLecturer = isAssigned,
            IsAuthenticated = authenticated,
            RequiredPermission = GradePermissions.Enter
        };

        var service = fixture.CreateService();

        if (expectedAllowed)
        {
            var result = await service.UpdateScoreAsync(
                CreateUpdateRequest());

            Assert.True(result);
            Assert.Equal(1, fixture.WriteCalls);

            Assert.Equal(
                "UpdateScoreAsync",
                fixture.CalledOperation);

            // The actor is derived from
            // authenticated HTTP identity.

            Assert.Equal(
                TestUserId,
                fixture.ActualActorId);
        }
        else
        {
            await Assert.ThrowsAsync<
                UnauthorizedAccessException>(
                () => service.UpdateScoreAsync(
                    CreateUpdateRequest()));

            Assert.Equal(0, fixture.WriteCalls);
        }

        if (!authenticated)
        {
            Assert.Equal(0, fixture.RoleLookups);
            Assert.Equal(0, fixture.PermissionLookups);
            Assert.Equal(0, fixture.EntryLookups);
        }
        else
        {
            Assert.Equal(1, fixture.RoleLookups);
            Assert.Equal(1, fixture.PermissionLookups);
            Assert.Equal(1, fixture.EntryLookups);
        }

        var shouldCheckOwnership =
            authenticated &&
            role == "Lecturer" &&
            hasPermission;

        Assert.Equal(
            shouldCheckOwnership ? 1 : 0,
            fixture.OwnershipLookups);
    }

    // ==========================================
    // 5. APPROVAL / RETURN AUTHORIZATION
    // ==========================================

    // TC08: Admin + review permission
    // TC09: Admin without review permission
    // TC10: Lecturer given review permission
    // TC11: Student given review permission
    // TC12: Anonymous user

    [Theory]
    [InlineData("Administrator", true, true, true)]
    [InlineData("Administrator", false, true, false)]
    [InlineData("Lecturer", true, true, false)]
    [InlineData("Student", true, true, false)]
    [InlineData("Administrator", true, false, false)]
    public async Task Approval_RequiresAdminAndReviewPermission(
        string role,
        bool hasPermission,
        bool authenticated,
        bool expectedAllowed)
    {
        var fixture = new Fixture
        {
            Role = role,
            HasPermission = hasPermission,
            IsAuthenticated = authenticated,
            RequiredPermission = GradePermissions.Review
        };

        var service = fixture.CreateService();

        if (expectedAllowed)
        {
            var result = await service.DecideApprovalAsync(
                CreateApprovalRequest("Approved"));

            Assert.True(result);
            Assert.Equal(1, fixture.WriteCalls);

            Assert.Equal(
                "DecideApprovalAsync",
                fixture.CalledOperation);

            Assert.Equal(
                TestUserId,
                fixture.ActualActorId);
        }
        else
        {
            await Assert.ThrowsAsync<
                UnauthorizedAccessException>(
                () => service.DecideApprovalAsync(
                    CreateApprovalRequest("Approved")));

            Assert.Equal(0, fixture.WriteCalls);
        }

        // Approval is restricted by Admin role
        // and grades.review, not Lecturer ownership.

        Assert.Equal(0, fixture.OwnershipLookups);
        Assert.Equal(0, fixture.EntryLookups);
    }

    // ==========================================
    // 6. RETURN ALSO REQUIRES ADMIN REVIEW
    // ==========================================

    // TC13: Admin may return a grade sheet.
    // TC14: Lecturer cannot return one.

    [Theory]
    [InlineData("Administrator", true)]
    [InlineData("Lecturer", false)]
    public async Task Return_RequiresAdminReviewPermission(
        string role,
        bool expectedAllowed)
    {
        var fixture = new Fixture
        {
            Role = role,
            HasPermission = true,
            RequiredPermission = GradePermissions.Review
        };

        var service = fixture.CreateService();

        if (expectedAllowed)
        {
            var result = await service.DecideApprovalAsync(
                CreateApprovalRequest("Returned"));

            Assert.True(result);
            Assert.Equal(1, fixture.WriteCalls);

            Assert.Equal(
                TestUserId,
                fixture.ActualActorId);
        }
        else
        {
            await Assert.ThrowsAsync<
                UnauthorizedAccessException>(
                () => service.DecideApprovalAsync(
                    CreateApprovalRequest("Returned")));

            Assert.Equal(0, fixture.WriteCalls);
        }

        Assert.Equal(0, fixture.OwnershipLookups);
        Assert.Equal(0, fixture.EntryLookups);
    }
}
