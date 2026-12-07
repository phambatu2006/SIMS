using System;
using System.Reflection;
using System.Threading.Tasks;
using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;
using Xunit;

namespace SIMS.Tests;

public sealed class AcademicApproverFacultyAuthorizationTests
{
    public class ScopeProxy : DispatchProxy
    {
        public bool InScope { get; set; }
        public int Calls { get; private set; }
        public int? LastUserId { get; private set; }
        public int? LastGradeSheetId { get; private set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method?.Name !=
                "IsAcademicApproverAssignedToGradeSheetFacultyAsync")
                throw new InvalidOperationException("Unexpected repository call");

            Calls++;
            LastUserId = (int)args![0]!;
            LastGradeSheetId = (int)args[1]!;
            return Task.FromResult(InScope);
        }
    }

    private static (GradeOperationAuthorizationService service, ScopeProxy proxy)
        Create(bool inScope)
    {
        var repository = DispatchProxy.Create<
            IGradeOwnershipRepository, ScopeProxy>();
        var proxy = (ScopeProxy)(object)repository;
        proxy.InScope = inScope;
        return (new GradeOperationAuthorizationService(repository), proxy);
    }

    private static GradeAuthorizationContext Context(
        string role = "AcademicApprover",
        bool hasPermission = true)
        => new(7, true, new[] { role },
            hasPermission ? new[] { GradePermissions.Review } : Array.Empty<string>());

    [Fact]
    public async Task ReviewerInAssignedFaculty_IsAllowed()
    {
        var (service, proxy) = Create(true);
        Assert.True(await service.CanReviewGradeSheetAsync(Context(), 2));
        Assert.Equal(1, proxy.Calls);
        Assert.Equal(7, proxy.LastUserId);
        Assert.Equal(2, proxy.LastGradeSheetId);
    }

    [Fact]
    public async Task ReviewerOutsideAssignedFaculty_IsDenied()
    {
        var (service, _) = Create(false);
        Assert.False(await service.CanReviewGradeSheetAsync(Context(), 2));
    }

    [Fact]
    public async Task ReviewerWithoutReviewPermission_IsDeniedBeforeScopeQuery()
    {
        var (service, proxy) = Create(true);
        Assert.False(await service.CanReviewGradeSheetAsync(
            Context(hasPermission: false), 2));
        Assert.Equal(0, proxy.Calls);
    }

    [Fact]
    public async Task LecturerWithReviewPermission_IsDenied()
    {
        var (service, proxy) = Create(true);
        Assert.False(await service.CanReviewGradeSheetAsync(Context("Lecturer"), 2));
        Assert.Equal(0, proxy.Calls);
    }

    [Fact]
    public async Task AdminCompatibility_IsPreserved()
    {
        var (service, proxy) = Create(false);
        Assert.True(await service.CanReviewGradeSheetAsync(Context("Administrator"), 2));
        Assert.Equal(0, proxy.Calls);
    }

    [Fact]
    public async Task InvalidGradeSheet_IsDenied()
    {
        var (service, proxy) = Create(true);
        Assert.False(await service.CanReviewGradeSheetAsync(Context(), 0));
        Assert.Equal(0, proxy.Calls);
    }

    [Fact]
    public void AcademicApproverCannotPublishOrEnter()
    {
        Assert.False(GradeRolePermissionRules.CanPublish("AcademicApprover"));
        Assert.False(GradeRolePermissionRules.CanEnterGrades("AcademicApprover"));
        Assert.False(GradeRolePermissionRules.CanSubmit("AcademicApprover"));
    }
}
