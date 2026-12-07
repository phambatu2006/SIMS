using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using SIMS.Application.Authorization;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeHttpAuthorizationPolicyTests
{
    private static readonly string[] Permissions =
    {
        GradePermissions.View,
        GradePermissions.Enter,
        GradePermissions.Submit,
        GradePermissions.Review,
        GradePermissions.Publish
    };

    // A. All five policy names must be registered in the actual Web host.
    [Theory]
    [MemberData(nameof(GetPermissionCases))]
    public async Task GradePolicy_Exists_AndRequiresAuthenticationAndPermission(
        string permission)
    {
        using var factory = new WebApplicationFactory<AccountController>();

        var provider = factory.Services.GetRequiredService<IAuthorizationPolicyProvider>();
        var policy = await provider.GetPolicyAsync(permission);

        Assert.NotNull(policy);
        Assert.Contains(policy.Requirements,
            requirement => requirement is DenyAnonymousAuthorizationRequirement);

        Assert.Contains(policy.Requirements,
            requirement => requirement is ClaimsAuthorizationRequirement claim &&
                claim.ClaimType == "Permission" &&
                claim.AllowedValues != null &&
                claim.AllowedValues.SequenceEqual(new[] { permission }));
    }

    // B. An authenticated principal with the exact permission can pass
    // the HTTP gate. This does NOT establish Grade ownership/role.
    [Theory]
    [MemberData(nameof(GetPermissionCases))]
    public async Task GradePolicy_AuthenticatedWithPermission_PassesHttpGate(
        string permission)
    {
        using var factory = new WebApplicationFactory<AccountController>();

        var authorization = factory.Services.GetRequiredService<IAuthorizationService>();
        var user = MakePrincipal(true, permission);

        var result = await authorization.AuthorizeAsync(
            user, resource: null, policyName: permission);

        Assert.True(result.Succeeded);
    }

    // C. Having a login without the permission is not enough.
    [Theory]
    [MemberData(nameof(GetPermissionCases))]
    public async Task GradePolicy_AuthenticatedWithoutPermission_IsDenied(
        string permission)
    {
        using var factory = new WebApplicationFactory<AccountController>();

        var authorization = factory.Services.GetRequiredService<IAuthorizationService>();
        var user = MakePrincipal(authenticated: true);

        var result = await authorization.AuthorizeAsync(
            user, resource: null, policyName: permission);

        Assert.False(result.Succeeded);
    }

    // D. A forged permission claim without an authenticated identity
    // is insufficient to pass the HTTP gate.
    [Theory]
    [MemberData(nameof(GetPermissionCases))]
    public async Task GradePolicy_AnonymousWithPermission_IsDenied(
        string permission)
    {
        using var factory = new WebApplicationFactory<AccountController>();

        var authorization = factory.Services.GetRequiredService<IAuthorizationService>();
        var user = MakePrincipal(false, permission);

        var result = await authorization.AuthorizeAsync(
            user, resource: null, policyName: permission);

        Assert.False(result.Succeeded);
    }

    public static TheoryData<string> GetPermissionCases()
    {
        var cases = new TheoryData<string>();

        foreach (var permission in Permissions)
        {
            cases.Add(permission);
        }

        return cases;
    }

    private static ClaimsPrincipal MakePrincipal(
        bool authenticated,
        params string[] permissions)
    {
        var identity = authenticated
            ? new ClaimsIdentity("GradeHttpPolicyTest")
            : new ClaimsIdentity();

        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, "1"));

        foreach (var permission in permissions)
        {
            identity.AddClaim(new Claim("Permission", permission));
        }

        return new ClaimsPrincipal(identity);
    }
}
