using System;
using System.Reflection;
using System.Threading.Tasks;
using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;
using Xunit;

namespace SIMS.Tests;

public sealed class AcademicStaffPublishingAuthorizationTests
{
    public class OwnershipProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            throw new InvalidOperationException(
                "Publishing authorization must not query lecturer ownership.");
        }
    }

    private static GradeOperationAuthorizationService Service()
    {
        var repository = DispatchProxy.Create<IGradeOwnershipRepository, OwnershipProxy>();
        return new GradeOperationAuthorizationService(repository);
    }

    private static GradeAuthorizationContext Context(
        string role, params string[] permissions) =>
        new GradeAuthorizationContext(6, true, new[] { role }, permissions);

    [Fact]
    public void AcademicStaff_WithPublishPermission_CanPublish()
    {
        Assert.True(Service().CanPublishGradeSheet(
            Context("AcademicStaff", GradePermissions.Publish), 2));
    }

    [Fact]
    public void AcademicStaff_WithoutPublishPermission_IsDenied()
    {
        Assert.False(Service().CanPublishGradeSheet(
            Context("AcademicStaff", GradePermissions.View), 2));
    }

    [Fact]
    public void AcademicApprover_WithPublishPermission_IsStillDenied()
    {
        Assert.False(Service().CanPublishGradeSheet(
            Context("AcademicApprover", GradePermissions.Publish), 2));
    }

    [Fact]
    public void Administrator_WithPublishPermission_RemainsAllowed()
    {
        Assert.True(Service().CanPublishGradeSheet(
            Context("Administrator", GradePermissions.Publish), 2));
    }

    [Fact]
    public void Lecturer_AndStudent_CannotPublish()
    {
        Assert.False(Service().CanPublishGradeSheet(
            Context("Lecturer", GradePermissions.Publish), 2));
        Assert.False(Service().CanPublishGradeSheet(
            Context("Student", GradePermissions.Publish), 2));
    }

    [Fact]
    public async Task AcademicStaff_CanReadWithView_Only()
    {
        var service = Service();
        Assert.True(await service.CanViewGradeSheetAsync(
            Context("AcademicStaff", GradePermissions.View), 2));
        Assert.False(await service.CanViewGradeSheetAsync(
            Context("AcademicStaff", GradePermissions.Publish), 2));
    }

    [Fact]
    public async Task AcademicStaff_CannotEnterOrSubmitOrReview()
    {
        var service = Service();
        var context = Context("AcademicStaff",
            GradePermissions.View, GradePermissions.Publish,
            GradePermissions.Enter, GradePermissions.Submit, GradePermissions.Review);
        Assert.False(await service.CanEnterGradeSheetAsync(context, 2));
        Assert.False(await service.CanSubmitGradeSheetAsync(context, 2));
        Assert.False(service.CanReviewGradeSheet(context, 2));
    }

    [Fact]
    public void InvalidSheetId_AndUnauthenticatedContext_AreDenied()
    {
        Assert.False(Service().CanPublishGradeSheet(
            Context("AcademicStaff", GradePermissions.Publish), 0));
        var anonymous = new GradeAuthorizationContext(0, false,
            new[] { "AcademicStaff" }, new[] { GradePermissions.Publish });
        Assert.False(Service().CanPublishGradeSheet(anonymous, 2));
    }
}
