using System;
using System.Reflection;
using System.Threading.Tasks;
using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;
using Xunit;

namespace SIMS.Tests;

public sealed class AcademicApproverFacultyReadAuthorizationTests
{
    public class ScopeProxy : DispatchProxy
    {
        public bool IsInScope { get; set; }
        public int ScopeCalls { get; private set; }
        public int? QueriedUserId { get; private set; }
        public int? QueriedSheetId { get; private set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method?.Name != nameof(IGradeOwnershipRepository
                .IsAcademicApproverAssignedToGradeSheetFacultyAsync))
            {
                throw new InvalidOperationException("Unexpected ownership query");
            }
            ScopeCalls++;
            QueriedUserId = (int)args![0]!;
            QueriedSheetId = (int)args[1]!;
            return Task.FromResult(IsInScope);
        }
    }

    private static (GradeOperationAuthorizationService auth, ScopeProxy proxy)
        Create(bool inScope)
    {
        var repo = DispatchProxy.Create<IGradeOwnershipRepository, ScopeProxy>();
        var proxy = (ScopeProxy)(object)repo;
        proxy.IsInScope = inScope;
        return (new GradeOperationAuthorizationService(repo), proxy);
    }

    private static GradeAuthorizationContext Approver(bool hasView = true)
        => new(7, true, new[] { GradeRolePermissionRules.AcademicApprover },
            hasView ? new[] { GradePermissions.View } : Array.Empty<string>());

    [Fact]
    public async Task InFaculty_ViewSheet_IsAllowed()
    {
        var (auth, proxy) = Create(true);
        Assert.True(await auth.CanViewGradeSheetAsync(Approver(), 2));
        Assert.Equal(1, proxy.ScopeCalls);
        Assert.Equal(7, proxy.QueriedUserId);
        Assert.Equal(2, proxy.QueriedSheetId);
    }

    [Fact]
    public async Task OutsideFaculty_ViewSheet_IsDenied()
    {
        var (auth, proxy) = Create(false);
        Assert.False(await auth.CanViewGradeSheetAsync(Approver(), 2));
        Assert.Equal(1, proxy.ScopeCalls);
    }

    [Fact]
    public async Task WithoutViewPermission_DeniedWithoutDatabaseQuery()
    {
        var (auth, proxy) = Create(true);
        Assert.False(await auth.CanViewGradeSheetAsync(Approver(false), 2));
        Assert.Equal(0, proxy.ScopeCalls);
    }

    [Fact]
    public async Task InvalidSheet_DeniedWithoutDatabaseQuery()
    {
        var (auth, proxy) = Create(true);
        Assert.False(await auth.CanViewGradeSheetAsync(Approver(), 0));
        Assert.Equal(0, proxy.ScopeCalls);
    }

    [Fact]
    public async Task ReadPermissionNeverAllowsEnterOrSubmit()
    {
        var (auth, proxy) = Create(true);
        Assert.False(await auth.CanEnterGradeSheetAsync(Approver(), 2));
        Assert.False(await auth.CanSubmitGradeSheetAsync(Approver(), 2));
        Assert.Equal(0, proxy.ScopeCalls);
    }
}
