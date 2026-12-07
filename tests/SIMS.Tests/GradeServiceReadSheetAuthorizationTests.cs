using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Authorization;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Domain.Grading;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeServiceReadSheetAuthorizationTests
{
    public class RepositoryProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?>? Handler { get; set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method == null || Handler == null)
                throw new InvalidOperationException("Unconfigured test proxy.");

            return Handler(method, args);
        }
    }

    private static T Proxy<T>(Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        var proxy = DispatchProxy.Create<T, RepositoryProxy>();
        ((RepositoryProxy)(object)proxy).Handler = handler;
        return proxy;
    }

    private sealed class Fixture
    {
        public int OwnershipCalls { get; private set; }
        public int GradeReads { get; private set; }
        public GradeService Service { get; }

        public Fixture(
            string role,
            bool authenticated,
            bool hasViewPermission,
            bool isAssignedLecturer)
        {
            var grades = Proxy<IGradeRepository>((method, args) =>
            {
                if (method.Name != "GetSheetByIdAsync")
                    throw new InvalidOperationException(method.Name);

                GradeReads++;
                return Task.FromResult<GradeSheet?>(new GradeSheet
                {
                    GradeSheetId = 100,
                    SectionId = 20,
                    Status = GradeSheetWorkflow.Draft,
                    RowVersion = new byte[8]
                });
            });

            var ownership = Proxy<IGradeOwnershipRepository>((method, args) =>
            {
                if (method.Name != "IsLecturerAssignedToGradeSheetAsync")
                    throw new InvalidOperationException(method.Name);

                OwnershipCalls++;
                Assert.Equal(10, (int)args![0]!);
                Assert.Equal(100, (int)args[1]!);
                return Task.FromResult(isAssignedLecturer);
            });

            var context = new GradeAuthorizationContext(
                userId: 10,
                isAuthenticated: authenticated,
                roles: new[] { role },
                permissions: hasViewPermission
                    ? new[] { GradePermissions.View }
                    : Array.Empty<string>());

            var contextProvider = Proxy<IGradeAuthorizationContextProvider>(
                (method, args) =>
                {
                    if (method.Name != "GetCurrentAsync")
                        throw new InvalidOperationException(method.Name);
                    return Task.FromResult(context);
                });

            var operationAuthorization =
                new GradeOperationAuthorizationService(ownership);

            // These dependencies are not called by GetSheetByIdAsync.
            // Unexpected calls fail the test immediately.
            object? Unexpected(MethodInfo method, object?[]? args) =>
                throw new InvalidOperationException("Unexpected call: " + method.Name);

            Service = new GradeService(
                grades,
                Proxy<IUnitOfWork>(Unexpected),
                Proxy<IGradeTransaction>(Unexpected),
                Proxy<IGradeSheetSubmissionReadinessRepository>(Unexpected),
                Proxy<IGradeApprovalRecordRepository>(Unexpected),
                contextProvider,
                operationAuthorization);
        }
    }

    [Fact]
    public async Task AdminWithViewPermission_CanReadSheet()
    {
        var f = new Fixture("Administrator", true, true, false);
        var sheet = await f.Service.GetSheetByIdAsync(100);
        Assert.NotNull(sheet);
        Assert.Equal(100, sheet.GradeSheetId);
        Assert.Equal(0, f.OwnershipCalls);
        Assert.Equal(1, f.GradeReads);
    }

    [Fact]
    public async Task AssignedLecturerWithViewPermission_CanReadSheet()
    {
        var f = new Fixture("Lecturer", true, true, true);
        Assert.NotNull(await f.Service.GetSheetByIdAsync(100));
        Assert.Equal(1, f.OwnershipCalls);
    }

    [Theory]
    [InlineData("Lecturer", true, true, false)]
    [InlineData("Lecturer", true, false, true)]
    [InlineData("Administrator", true, false, false)]
    [InlineData("Student", true, true, false)]
    [InlineData("Administrator", false, true, false)]
    public async Task UnauthorizedUser_CannotReadInternalSheet(
        string role,
        bool authenticated,
        bool hasViewPermission,
        bool isAssignedLecturer)
    {
        var f = new Fixture(role, authenticated, hasViewPermission, isAssignedLecturer);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Service.GetSheetByIdAsync(100));
    }

    [Fact]
    public async Task InvalidSheetId_DoesNotQueryDatabase()
    {
        var f = new Fixture("Administrator", true, true, false);
        Assert.Null(await f.Service.GetSheetByIdAsync(0));
        Assert.Equal(0, f.GradeReads);
    }
}
