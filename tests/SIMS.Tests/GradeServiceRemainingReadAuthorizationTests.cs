using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using SIMS.Application.Authorization;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Domain.Grading;
using Xunit;

namespace SIMS.Tests;

public sealed class GradeServiceRemainingReadAuthorizationTests
{
    public class TestProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?>? Handler { get; set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            Handler?.Invoke(method ?? throw new InvalidOperationException(), args)
            ?? throw new InvalidOperationException("Unconfigured proxy");
    }

    private static T Proxy<T>(Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        var value = DispatchProxy.Create<T, TestProxy>();
        ((TestProxy)(object)value).Handler = handler;
        return value;
    }

    private sealed class Fixture
    {
        public int ListReads { get; private set; }
        public int EntryReads { get; private set; }
        public int HistoryReads { get; private set; }
        public int OwnershipChecks { get; private set; }
        public GradeService Service { get; }

        public Fixture(string role, bool authenticated, bool viewPermission,
            Func<int, bool>? canViewSheet = null, bool entryExists = true)
        {
            canViewSheet ??= _ => false;
            var gradeRepository = Proxy<IGradeRepository>((method, args) =>
            {
                switch (method.Name)
                {
                    case "GetAllSheetsAsync":
                        ListReads++;
                        return Task.FromResult<IReadOnlyList<GradeSheet>>(
                            new[]
                            {
                                new GradeSheet { GradeSheetId = 100, SectionId = 20,
                                    Status = GradeSheetWorkflow.Draft, RowVersion = new byte[8] },
                                new GradeSheet { GradeSheetId = 200, SectionId = 30,
                                    Status = GradeSheetWorkflow.Draft, RowVersion = new byte[8] }
                            });
                    case "GetEntryByIdAsync":
                        EntryReads++;
                        Assert.Equal(500L, (long)args![0]!);
                        return Task.FromResult<GradeEntry?>(entryExists
                            ? new GradeEntry { GradeEntryId = 500, GradeSheetId = 100 }
                            : null);
                    case "GetChangeHistoryByEntryIdAsync":
                        HistoryReads++;
                        Assert.Equal(500L, (long)args![0]!);
                        return Task.FromResult<IReadOnlyList<GradeChangeHistory>>(
                            new[] { new GradeChangeHistory
                            {
                                HistoryId = 1, GradeEntryId = 500,
                                ChangedBy = 10, NewScore = 8m, Reason = "Correction"
                            }});
                    default:
                        throw new InvalidOperationException("Unexpected repository call: " + method.Name);
                }
            });

            var ownershipRepository = Proxy<IGradeOwnershipRepository>((method, args) =>
            {
                if (method.Name != "IsLecturerAssignedToGradeSheetAsync")
                    throw new InvalidOperationException("Unexpected ownership call: " + method.Name);
                OwnershipChecks++;
                Assert.Equal(10, (int)args![0]!);
                return Task.FromResult(canViewSheet((int)args[1]!));
            });

            var auth = new GradeAuthorizationContext(
                userId: 10,
                isAuthenticated: authenticated,
                roles: new[] { role },
                permissions: viewPermission
                    ? new[] { GradePermissions.View }
                    : Array.Empty<string>());

            var provider = Proxy<IGradeAuthorizationContextProvider>((method, args) =>
            {
                Assert.Equal("GetCurrentAsync", method.Name);
                return Task.FromResult(auth);
            });

            object? Unexpected(MethodInfo method, object?[]? args) =>
                throw new InvalidOperationException("Unexpected dependency: " + method.Name);

            Service = new GradeService(
                gradeRepository,
                Proxy<IUnitOfWork>(Unexpected),
                Proxy<IGradeTransaction>(Unexpected),
                Proxy<IGradeSheetSubmissionReadinessRepository>(Unexpected),
                Proxy<IGradeApprovalRecordRepository>(Unexpected),
                provider,
                new GradeOperationAuthorizationService(ownershipRepository));
        }
    }

    [Fact]
    public async Task AdminWithPermission_ListsAllSheets()
    {
        var f = new Fixture("Administrator", true, true);
        var sheets = await f.Service.GetAllSheetsAsync();
        Assert.Equal(2, sheets.Count);
        Assert.Equal(0, f.OwnershipChecks);
    }

    [Fact]
    public async Task Lecturer_ListsOnlyAssignedSheets()
    {
        var f = new Fixture("Lecturer", true, true, id => id == 100);
        var sheets = await f.Service.GetAllSheetsAsync();
        Assert.Single(sheets);
        Assert.Equal(100, sheets[0].GradeSheetId);
        Assert.Equal(2, f.OwnershipChecks);
    }

    [Theory]
    [InlineData("Student", true, true)]
    [InlineData("Administrator", true, false)]
    [InlineData("Lecturer", true, false)]
    [InlineData("Administrator", false, true)]
    public async Task UnauthorizedCaller_CannotEnumerateSheets(
        string role, bool authenticated, bool permission)
    {
        var f = new Fixture(role, authenticated, permission);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Service.GetAllSheetsAsync());
        Assert.Equal(0, f.ListReads);
    }

    [Fact]
    public async Task AdminWithPermission_ReadsHistory()
    {
        var f = new Fixture("Administrator", true, true);
        var history = await f.Service.GetChangeHistoryAsync(500);
        Assert.Single(history);
        Assert.Equal(1, f.HistoryReads);
        Assert.Equal(0, f.OwnershipChecks);
    }

    [Fact]
    public async Task AssignedLecturer_ReadsHistory()
    {
        var f = new Fixture("Lecturer", true, true, id => id == 100);
        var history = await f.Service.GetChangeHistoryAsync(500);
        Assert.Single(history);
        Assert.Equal(1, f.OwnershipChecks);
    }

    [Fact]
    public async Task UnassignedLecturer_CannotReadHistory()
    {
        var f = new Fixture("Lecturer", true, true, id => false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Service.GetChangeHistoryAsync(500));
        Assert.Equal(0, f.HistoryReads);
    }

    [Theory]
    [InlineData("Student", true, true)]
    [InlineData("Administrator", true, false)]
    [InlineData("Lecturer", true, false)]
    [InlineData("Administrator", false, true)]
    public async Task UnauthorizedCaller_CannotReadHistory(
        string role, bool authenticated, bool permission)
    {
        var f = new Fixture(role, authenticated, permission);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => f.Service.GetChangeHistoryAsync(500));
        Assert.Equal(0, f.EntryReads);
        Assert.Equal(0, f.HistoryReads);
    }

    [Fact]
    public async Task MissingEntry_ReturnsEmptyHistoryWithoutHistoryQuery()
    {
        var f = new Fixture("Administrator", true, true, entryExists: false);
        var histories = await f.Service.GetChangeHistoryAsync(500);
        Assert.Empty(histories);
        Assert.Equal(1, f.EntryReads);
        Assert.Equal(0, f.HistoryReads);
    }
}
