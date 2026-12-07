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

public sealed class GradeServiceReadSectionAndEntriesAuthorizationTests
{
    public class RepositoryProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?>? Handler { get; set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method == null || Handler == null)
                throw new InvalidOperationException("Unconfigured proxy.");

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
        public int SectionReads { get; private set; }
        public int EntryListReads { get; private set; }
        public int OwnershipChecks { get; private set; }
        public GradeService Service { get; }

        public Fixture(string role, bool authenticated, bool hasViewPermission,
            bool assignedLecturer)
        {
            var gradeRepository = Proxy<IGradeRepository>((method, args) =>
            {
                if (method.Name == "GetSheetBySectionIdAsync")
                {
                    SectionReads++;
                    return Task.FromResult<GradeSheet?>(new GradeSheet
                    {
                        GradeSheetId = 100,
                        SectionId = 20,
                        Status = GradeSheetWorkflow.Draft,
                        RowVersion = new byte[8]
                    });
                }

                if (method.Name == "GetEntriesBySheetIdAsync")
                {
                    EntryListReads++;
                    return Task.FromResult<IReadOnlyList<GradeEntry>>(
                        new[]
                        {
                            new GradeEntry
                            {
                                GradeEntryId = 500,
                                GradeSheetId = 100
                            }
                        });
                }

                throw new InvalidOperationException("Unexpected repository call: " + method.Name);
            });

            var ownership = Proxy<IGradeOwnershipRepository>((method, args) =>
            {
                if (method.Name != "IsLecturerAssignedToGradeSheetAsync")
                    throw new InvalidOperationException("Unexpected ownership call: " + method.Name);

                OwnershipChecks++;
                Assert.Equal(10, (int)args![0]!);
                Assert.Equal(100, (int)args[1]!);
                return Task.FromResult(assignedLecturer);
            });

            var authContext = new GradeAuthorizationContext(
                userId: 10,
                isAuthenticated: authenticated,
                roles: new[] { role },
                permissions: hasViewPermission
                    ? new[] { GradePermissions.View }
                    : Array.Empty<string>());

            var provider = Proxy<IGradeAuthorizationContextProvider>((method, args) =>
            {
                if (method.Name != "GetCurrentAsync")
                    throw new InvalidOperationException("Unexpected provider call: " + method.Name);
                return Task.FromResult(authContext);
            });

            object? Unexpected(MethodInfo method, object?[]? args) =>
                throw new InvalidOperationException("Unexpected call: " + method.Name);

            Service = new GradeService(
                gradeRepository,
                Proxy<IUnitOfWork>(Unexpected),
                Proxy<IGradeTransaction>(Unexpected),
                Proxy<IGradeSheetSubmissionReadinessRepository>(Unexpected),
                Proxy<IGradeApprovalRecordRepository>(Unexpected),
                provider,
                new GradeOperationAuthorizationService(ownership));
        }
    }

    [Fact]
    public async Task Admin_CanGetSheetBySection()
    {
        var f = new Fixture("Administrator", true, true, false);
        var sheet = await f.Service.GetSheetBySectionIdAsync(20);
        Assert.NotNull(sheet);
        Assert.Equal(100, sheet.GradeSheetId);
        Assert.Equal(1, f.SectionReads);
        Assert.Equal(0, f.OwnershipChecks);
    }

    [Fact]
    public async Task AssignedLecturer_CanGetSheetBySection()
    {
        var f = new Fixture("Lecturer", true, true, true);
        Assert.NotNull(await f.Service.GetSheetBySectionIdAsync(20));
        Assert.Equal(1, f.OwnershipChecks);
    }

    [Theory]
    [InlineData("Lecturer", true, true, false)]
    [InlineData("Lecturer", true, false, true)]
    [InlineData("Student", true, true, false)]
    [InlineData("Administrator", true, false, false)]
    [InlineData("Administrator", false, true, false)]
    public async Task UnauthorizedUser_CannotGetSheetBySection(
        string role, bool authenticated, bool hasPermission, bool assignedLecturer)
    {
        var f = new Fixture(role, authenticated, hasPermission, assignedLecturer);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Service.GetSheetBySectionIdAsync(20));
    }

    [Fact]
    public async Task Admin_CanGetGradeEntries()
    {
        var f = new Fixture("Administrator", true, true, false);
        var entries = await f.Service.GetEntriesBySheetIdAsync(100);
        Assert.Single(entries);
        Assert.Equal(1, f.EntryListReads);
    }

    [Fact]
    public async Task AssignedLecturer_CanGetGradeEntries()
    {
        var f = new Fixture("Lecturer", true, true, true);
        Assert.Single(await f.Service.GetEntriesBySheetIdAsync(100));
        Assert.Equal(1, f.OwnershipChecks);
    }

    [Theory]
    [InlineData("Lecturer", true, true, false)]
    [InlineData("Lecturer", true, false, true)]
    [InlineData("Student", true, true, false)]
    [InlineData("Administrator", true, false, false)]
    [InlineData("Administrator", false, true, false)]
    public async Task UnauthorizedUser_CannotLoadAnyGradeEntries(
        string role, bool authenticated, bool hasPermission, bool assignedLecturer)
    {
        var f = new Fixture(role, authenticated, hasPermission, assignedLecturer);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Service.GetEntriesBySheetIdAsync(100));
        Assert.Equal(0, f.EntryListReads);
    }

    [Fact]
    public async Task InvalidIds_DoNotQueryRepository()
    {
        var f = new Fixture("Administrator", true, true, false);
        Assert.Null(await f.Service.GetSheetBySectionIdAsync(0));
        Assert.Empty(await f.Service.GetEntriesBySheetIdAsync(0));
        Assert.Equal(0, f.SectionReads);
        Assert.Equal(0, f.EntryListReads);
        Assert.Equal(0, f.OwnershipChecks);
    }
}
