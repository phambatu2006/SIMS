
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeOperationAuthorizationServiceTests
{
    // ==========================================
    // 1. OWNERSHIP REPOSITORY TEST PROXY
    // ==========================================

    public class OwnershipRepositoryProxy : DispatchProxy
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
                    "Ownership test proxy is not configured.");
            }

            return Handler(method, args);
        }
    }

    // ==========================================
    // 2. TEST FIXTURE
    // ==========================================

    private sealed class Fixture
    {
        public bool IsAssignedLecturer { get; set; }

        public bool IsOwnPublishedGrade { get; set; }

        public int GradeSheetOwnershipCalls { get; private set; }

        public int StudentOwnershipCalls { get; private set; }

        public int? QueriedUserId { get; private set; }

        public int? QueriedGradeSheetId { get; private set; }

        public long? QueriedGradeEntryId { get; private set; }

        public GradeOperationAuthorizationService Service { get; }

        public Fixture()
        {
            var repository =
                DispatchProxy.Create<
                    IGradeOwnershipRepository,
                    OwnershipRepositoryProxy>();

            var proxy =
                (OwnershipRepositoryProxy)(object)repository;

            proxy.Handler = (method, args) =>
            {
                if (method.Name ==
                    "IsLecturerAssignedToGradeSheetAsync")
                {
                    GradeSheetOwnershipCalls++;

                    QueriedUserId = (int)args![0]!;
                    QueriedGradeSheetId = (int)args[1]!;

                    return Task.FromResult(
                        IsAssignedLecturer);
                }

                if (method.Name ==
                    "CanStudentViewGradeEntryAsync")
                {
                    StudentOwnershipCalls++;

                    QueriedUserId = (int)args![0]!;
                    QueriedGradeEntryId = (long)args[1]!;

                    return Task.FromResult(
                        IsOwnPublishedGrade);
                }

                if (method.Name ==
                    "IsLecturerAssignedToSectionAsync")
                {
                    throw new InvalidOperationException(
                        "Unexpected section ownership query.");
                }

                throw new InvalidOperationException(
                    "Unexpected repository method: " +
                    method.Name);
            };

            Service =
                new GradeOperationAuthorizationService(
                    repository);
        }
    }

    // ==========================================
    // 3. CONTEXT HELPERS
    // ==========================================

    private static GradeAuthorizationContext
        CreateContext(
            string role,
            params string[] permissions)
    {
        return new GradeAuthorizationContext(
            userId: 10,
            isAuthenticated: true,
            roles: new[] { role },
            permissions: permissions);
    }

    private static GradeAuthorizationContext
        CreateAnonymousContext()
    {
        return new GradeAuthorizationContext(
            userId: 0,
            isAuthenticated: false,
            roles: new[] { "Administrator" },
            permissions: new[]
            {
                GradePermissions.Enter,
                GradePermissions.Review,
                GradePermissions.Publish
            });
    }

    // ==========================================
    // TC01: ADMIN ENTER GRADES
    // ==========================================

    [Fact]
    public async Task AdminWithPermission_CanEnterGrades()
    {
        var fixture = new Fixture();

        var context = CreateContext(
            "Administrator",
            GradePermissions.Enter);

        var allowed =
            await fixture.Service.CanEnterGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.True(allowed);

        // Admin does not require lecturer assignment.
        Assert.Equal(
            0,
            fixture.GradeSheetOwnershipCalls);
    }

    // ==========================================
    // TC02: ADMIN WITHOUT ENTER PERMISSION
    // ==========================================

    [Fact]
    public async Task AdminWithoutPermission_CannotEnterGrades()
    {
        var fixture = new Fixture();

        var context = CreateContext("Administrator");

        var allowed =
            await fixture.Service.CanEnterGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.False(allowed);

        Assert.Equal(
            0,
            fixture.GradeSheetOwnershipCalls);
    }

    // ==========================================
    // TC03: ASSIGNED LECTURER ENTER GRADES
    // ==========================================

    [Fact]
    public async Task AssignedLecturer_CanEnterGrades()
    {
        var fixture = new Fixture
        {
            IsAssignedLecturer = true
        };

        var context = CreateContext(
            "Lecturer",
            GradePermissions.Enter);

        var allowed =
            await fixture.Service.CanEnterGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.True(allowed);

        Assert.Equal(
            1,
            fixture.GradeSheetOwnershipCalls);

        Assert.Equal(
            10,
            fixture.QueriedUserId);

        Assert.Equal(
            100,
            fixture.QueriedGradeSheetId);
    }

    // ==========================================
    // TC04: UNASSIGNED LECTURER ENTER GRADES
    // ==========================================

    [Fact]
    public async Task UnassignedLecturer_CannotEnterGrades()
    {
        var fixture = new Fixture
        {
            IsAssignedLecturer = false
        };

        var context = CreateContext(
            "Lecturer",
            GradePermissions.Enter);

        var allowed =
            await fixture.Service.CanEnterGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.False(allowed);

        Assert.Equal(
            1,
            fixture.GradeSheetOwnershipCalls);
    }

    // ==========================================
    // TC05: ASSIGNED LECTURER SUBMIT
    // ==========================================

    [Fact]
    public async Task AssignedLecturer_CanSubmit()
    {
        var fixture = new Fixture
        {
            IsAssignedLecturer = true
        };

        var context = CreateContext(
            "Lecturer",
            GradePermissions.Submit);

        var allowed =
            await fixture.Service.CanSubmitGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.True(allowed);

        Assert.Equal(
            1,
            fixture.GradeSheetOwnershipCalls);
    }

    // ==========================================
    // TC06: UNASSIGNED LECTURER SUBMIT
    // ==========================================

    [Fact]
    public async Task UnassignedLecturer_CannotSubmit()
    {
        var fixture = new Fixture
        {
            IsAssignedLecturer = false
        };

        var context = CreateContext(
            "Lecturer",
            GradePermissions.Submit);

        var allowed =
            await fixture.Service.CanSubmitGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.False(allowed);
    }

    // ==========================================
    // TC07: LECTURER MISSING SUBMIT PERMISSION
    // ==========================================

    [Fact]
    public async Task LecturerWithoutSubmitPermission_IsDenied()
    {
        var fixture = new Fixture
        {
            IsAssignedLecturer = true
        };

        var context = CreateContext(
            "Lecturer",
            GradePermissions.Enter);

        var allowed =
            await fixture.Service.CanSubmitGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.False(allowed);

        // No ownership query when permission is missing.
        Assert.Equal(
            0,
            fixture.GradeSheetOwnershipCalls);
    }

    // ==========================================
    // TC08: STUDENT CANNOT ENTER
    // ==========================================

    [Fact]
    public async Task Student_CannotEnterGrades()
    {
        var fixture = new Fixture
        {
            IsAssignedLecturer = true
        };

        var context = CreateContext(
            "Student",
            GradePermissions.Enter);

        var allowed =
            await fixture.Service.CanEnterGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.False(allowed);

        Assert.Equal(
            0,
            fixture.GradeSheetOwnershipCalls);
    }

    // ==========================================
    // TC09: ADMIN REVIEW
    // ==========================================

    [Fact]
    public void AdminWithPermission_CanReview()
    {
        var fixture = new Fixture();

        var context = CreateContext(
            "Administrator",
            GradePermissions.Review);

        var allowed =
            fixture.Service.CanReviewGradeSheet(
                context,
                gradeSheetId: 100);

        Assert.True(allowed);
    }

    // ==========================================
    // TC10: LECTURER CANNOT REVIEW
    // ==========================================

    [Fact]
    public void Lecturer_CannotReview()
    {
        var fixture = new Fixture();

        var context = CreateContext(
            "Lecturer",
            GradePermissions.Review);

        var allowed =
            fixture.Service.CanReviewGradeSheet(
                context,
                gradeSheetId: 100);

        Assert.False(allowed);
    }

    // ==========================================
    // TC11: ADMIN PUBLISH
    // ==========================================

    [Fact]
    public void AdminWithPermission_CanPublish()
    {
        var fixture = new Fixture();

        var context = CreateContext(
            "Administrator",
            GradePermissions.Publish);

        var allowed =
            fixture.Service.CanPublishGradeSheet(
                context,
                gradeSheetId: 100);

        Assert.True(allowed);
    }

    // ==========================================
    // TC12: STUDENT VIEWS OWN PUBLISHED GRADE
    // ==========================================

    [Fact]
    public async Task Student_CanViewOwnPublishedGrade()
    {
        var fixture = new Fixture
        {
            IsOwnPublishedGrade = true
        };

        var context = CreateContext(
            "Student",
            GradePermissions.View);

        var allowed =
            await fixture.Service
                .CanViewOwnPublishedGradeAsync(
                    context,
                    gradeEntryId: 500);

        Assert.True(allowed);

        Assert.Equal(
            1,
            fixture.StudentOwnershipCalls);

        Assert.Equal(
            10,
            fixture.QueriedUserId);

        Assert.Equal(
            500L,
            fixture.QueriedGradeEntryId);
    }

    // ==========================================
    // TC13: STUDENT CANNOT VIEW OTHER GRADE
    // ==========================================

    [Fact]
    public async Task Student_CannotViewOtherStudentsGrade()
    {
        var fixture = new Fixture
        {
            IsOwnPublishedGrade = false
        };

        var context = CreateContext(
            "Student",
            GradePermissions.View);

        var allowed =
            await fixture.Service
                .CanViewOwnPublishedGradeAsync(
                    context,
                    gradeEntryId: 500);

        Assert.False(allowed);
    }

    // ==========================================
    // TC14: STUDENT WITHOUT VIEW PERMISSION
    // ==========================================

    [Fact]
    public async Task StudentWithoutViewPermission_IsDenied()
    {
        var fixture = new Fixture
        {
            IsOwnPublishedGrade = true
        };

        var context = CreateContext("Student");

        var allowed =
            await fixture.Service
                .CanViewOwnPublishedGradeAsync(
                    context,
                    gradeEntryId: 500);

        Assert.False(allowed);

        Assert.Equal(
            0,
            fixture.StudentOwnershipCalls);
    }

    // ==========================================
    // TC15: ANONYMOUS USER
    // ==========================================

    [Fact]
    public async Task AnonymousUser_CannotEnterGrades()
    {
        var fixture = new Fixture();

        var context = CreateAnonymousContext();

        var allowed =
            await fixture.Service.CanEnterGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.False(allowed);

        Assert.Equal(
            0,
            fixture.GradeSheetOwnershipCalls);
    }

    // ==========================================
    // TC16: INVALID GRADE SHEET ID
    // ==========================================

    [Fact]
    public async Task InvalidGradeSheetId_IsDenied()
    {
        var fixture = new Fixture();

        var context = CreateContext(
            "Administrator",
            GradePermissions.Enter);

        var allowed =
            await fixture.Service.CanEnterGradeSheetAsync(
                context,
                gradeSheetId: 0);

        Assert.False(allowed);
    }

    // ==========================================
    // TC17: INVALID GRADE ENTRY ID
    // ==========================================

    [Fact]
    public async Task InvalidGradeEntryId_IsDenied()
    {
        var fixture = new Fixture
        {
            IsOwnPublishedGrade = true
        };

        var context = CreateContext(
            "Student",
            GradePermissions.View);

        var allowed =
            await fixture.Service
                .CanViewOwnPublishedGradeAsync(
                    context,
                    gradeEntryId: 0);

        Assert.False(allowed);

        Assert.Equal(
            0,
            fixture.StudentOwnershipCalls);
    }
}
