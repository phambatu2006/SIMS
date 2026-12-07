using System.Collections.Generic;
using System;
using System.Reflection;
using System.Threading.Tasks;
using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using Xunit;

namespace SIMS.Tests;

public sealed class GradeSheetCreationAuthorizationTests
{
    public class RepoProxy : DispatchProxy
    {
        public int Called { get; private set; }
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Called++;
            if (method?.Name == nameof(IGradeSheetCreationRepository.CreateAsync))
                return Task.FromResult(new GradeSheetCreationResult(9, (int)args![0]!, 2));
            if (method?.Name == nameof(IGradeSheetCreationRepository.GetCandidatesAsync))
                return Task.FromResult<IReadOnlyList<GradeSheetCreationCandidate>>(
                    Array.Empty<GradeSheetCreationCandidate>());
            throw new InvalidOperationException("Unexpected repository call");
        }
    }

    public class ContextProxy : DispatchProxy
    {
        public GradeAuthorizationContext Context { get; set; } = new(0, false, null, null);
        protected override object? Invoke(MethodInfo? method, object?[]? args)
            => Task.FromResult(Context);
    }

    private static (GradeSheetCreationService service, RepoProxy repo) Build(
        int id, string role, bool permission)
    {
        var repo = DispatchProxy.Create<IGradeSheetCreationRepository, RepoProxy>();
        var context = DispatchProxy.Create<IGradeAuthorizationContextProvider, ContextProxy>();
        ((ContextProxy)(object)context).Context = new GradeAuthorizationContext(id, true,
            new[] { role }, permission ? new[] { CoursePermissions.Manage } : Array.Empty<string>());
        return (new GradeSheetCreationService(repo, context), (RepoProxy)(object)repo);
    }

    [Theory]
    [InlineData("Administrator")]
    [InlineData("AcademicStaff")]
    public async Task ManagerWithPermission_CreatesDraft(string role)
    {
        var (service, repo) = Build(6, role, true);
        var result = await service.CreateAsync(10);
        Assert.Equal(10, result.SectionId);
        Assert.Equal(1, repo.Called);
    }

    [Theory]
    [InlineData("Student")]
    [InlineData("Lecturer")]
    [InlineData("AcademicApprover")]
    public async Task OtherRoles_CannotCreate(string role)
    {
        var (service, repo) = Build(7, role, true);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateAsync(10));
        Assert.Equal(0, repo.Called);
    }

    [Fact]
    public async Task MissingManagePermission_Denied()
    {
        var (service, repo) = Build(6, "AcademicStaff", false);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CreateAsync(10));
        Assert.Equal(0, repo.Called);
    }

    [Fact]
    public async Task InvalidSection_DeniedBeforeRepositoryCall()
    {
        var (service, repo) = Build(6, "AcademicStaff", true);
        await Assert.ThrowsAsync<System.ComponentModel.DataAnnotations.ValidationException>(
            () => service.CreateAsync(0));
        Assert.Equal(0, repo.Called);
    }
}
