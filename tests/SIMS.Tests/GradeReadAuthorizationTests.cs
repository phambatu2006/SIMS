
using System;
using System.Reflection;
using System.Threading.Tasks;

using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeReadAuthorizationTests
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

    // ==========================================
    // 2. TEST FIXTURE
    // ==========================================

    private sealed class Fixture
    {
        public bool IsAssignedLecturer { get; set; }

        public int OwnershipCalls { get; private set; }

        public int? QueriedUserId { get; private set; }

        public int? QueriedSheetId { get; private set; }

        public GradeOperationAuthorizationService
            Service
        { get; }

        public Fixture()
        {
            var repository =
                DispatchProxy.Create<
                    IGradeOwnershipRepository,
                    TestProxy>();

            var proxy =
                (TestProxy)(object)repository;

            proxy.Handler = (method, args) =>
            {
                if (method.Name ==
                    "IsLecturerAssignedToGradeSheetAsync")
                {
                    OwnershipCalls++;

                    QueriedUserId = (int)args![0]!;
                    QueriedSheetId = (int)args[1]!;

                    return Task.FromResult(
                        IsAssignedLecturer);
                }

                throw new InvalidOperationException(
                    "Unexpected repository call: " +
                    method.Name);
            };

            Service =
                new GradeOperationAuthorizationService(
                    repository);
        }
    }

    // ==========================================
    // 3. CREATE CONTEXT
    // ==========================================

    private static GradeAuthorizationContext
        CreateContext(
            string role,
            bool authenticated,
            params string[] permissions)
    {
        return new GradeAuthorizationContext(
            userId: 10,
            isAuthenticated: authenticated,
            roles: new[] { role },
            permissions: permissions);
    }

    // ==========================================
    // TC01: ADMIN WITH VIEW PERMISSION
    // ==========================================

    [Fact]
    public async Task AdminWithPermission_CanViewSheet()
    {
        var fixture = new Fixture();

        var context = CreateContext(
            "Administrator",
            true,
            GradePermissions.View);

        var allowed =
            await fixture.Service.CanViewGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.True(allowed);
        Assert.Equal(0, fixture.OwnershipCalls);
    }

    // ==========================================
    // TC02: ADMIN WITHOUT VIEW PERMISSION
    // ==========================================

    [Fact]
    public async Task AdminWithoutPermission_IsDenied()
    {
        var fixture = new Fixture();

        var context = CreateContext(
            "Administrator",
            true);

        var allowed =
            await fixture.Service.CanViewGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.False(allowed);
        Assert.Equal(0, fixture.OwnershipCalls);
    }

    // ==========================================
    // TC03: ASSIGNED LECTURER
    // ==========================================

    [Fact]
    public async Task AssignedLecturer_CanViewSheet()
    {
        var fixture = new Fixture
        {
            IsAssignedLecturer = true
        };

        var context = CreateContext(
            "Lecturer",
            true,
            GradePermissions.View);

        var allowed =
            await fixture.Service.CanViewGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.True(allowed);
        Assert.Equal(1, fixture.OwnershipCalls);
        Assert.Equal(10, fixture.QueriedUserId);
        Assert.Equal(100, fixture.QueriedSheetId);
    }

    // ==========================================
    // TC04: UNASSIGNED LECTURER
    // ==========================================

    [Fact]
    public async Task UnassignedLecturer_IsDenied()
    {
        var fixture = new Fixture
        {
            IsAssignedLecturer = false
        };

        var context = CreateContext(
            "Lecturer",
            true,
            GradePermissions.View);

        var allowed =
            await fixture.Service.CanViewGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.False(allowed);
        Assert.Equal(1, fixture.OwnershipCalls);
    }

    // ==========================================
    // TC05: LECTURER WITHOUT VIEW PERMISSION
    // ==========================================

    [Fact]
    public async Task LecturerWithoutPermission_IsDenied()
    {
        var fixture = new Fixture
        {
            IsAssignedLecturer = true
        };

        var context = CreateContext(
            "Lecturer",
            true);

        var allowed =
            await fixture.Service.CanViewGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.False(allowed);
        Assert.Equal(0, fixture.OwnershipCalls);
    }

    // ==========================================
    // TC06: STUDENT CANNOT VIEW INTERNAL SHEET
    // ==========================================

    [Fact]
    public async Task Student_CannotViewInternalSheet()
    {
        var fixture = new Fixture();

        var context = CreateContext(
            "Student",
            true,
            GradePermissions.View);

        var allowed =
            await fixture.Service.CanViewGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.False(allowed);
        Assert.Equal(0, fixture.OwnershipCalls);
    }

    // ==========================================
    // TC07: ANONYMOUS USER
    // ==========================================

    [Fact]
    public async Task AnonymousUser_IsDenied()
    {
        var fixture = new Fixture();

        var context = CreateContext(
            "Administrator",
            false,
            GradePermissions.View);

        var allowed =
            await fixture.Service.CanViewGradeSheetAsync(
                context,
                gradeSheetId: 100);

        Assert.False(allowed);
        Assert.Equal(0, fixture.OwnershipCalls);
    }

    // ==========================================
    // TC08: INVALID GRADE SHEET ID
    // ==========================================

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task InvalidSheetId_IsDenied(
        int gradeSheetId)
    {
        var fixture = new Fixture();

        var context = CreateContext(
            "Administrator",
            true,
            GradePermissions.View);

        var allowed =
            await fixture.Service.CanViewGradeSheetAsync(
                context,
                gradeSheetId);

        Assert.False(allowed);
        Assert.Equal(0, fixture.OwnershipCalls);
    }
}
