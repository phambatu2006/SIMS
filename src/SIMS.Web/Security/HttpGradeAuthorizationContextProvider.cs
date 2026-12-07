
using System;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Http;

using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Web.Security;

/// <summary>
/// Provides the current grade authorization
/// context using ASP.NET Core authentication.
///
/// HTTP-specific functionality remains in
/// the SIMS.Web layer.
/// </summary>
public sealed class HttpGradeAuthorizationContextProvider
    : IGradeAuthorizationContextProvider
{
    // ==========================================
    // 1. DEPENDENCIES
    // ==========================================

    private readonly IHttpContextAccessor
        _httpContextAccessor;

    private readonly GradeAuthorizationContextFactory
        _contextFactory;

    // ==========================================
    // 2. CONSTRUCTOR
    // ==========================================

    public HttpGradeAuthorizationContextProvider(
        IHttpContextAccessor httpContextAccessor,
        GradeAuthorizationContextFactory contextFactory)
    {
        _httpContextAccessor =
            httpContextAccessor
            ?? throw new ArgumentNullException(
                nameof(httpContextAccessor));

        _contextFactory =
            contextFactory
            ?? throw new ArgumentNullException(
                nameof(contextFactory));
    }

    // ==========================================
    // 3. GET CURRENT AUTHORIZATION CONTEXT
    // ==========================================

    public async Task<GradeAuthorizationContext>
        GetCurrentAsync(
            CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Read the principal associated with
        // the current authenticated HTTP request.
        //
        // Never accept UserId, Role or Permission
        // from client-supplied form fields,
        // query strings or request bodies.

        var principal =
            _httpContextAccessor
                .HttpContext?.User;

        // The existing factory validates:
        //
        // 1. Authenticated SIMS Cookie identity
        // 2. UserId claim
        // 3. Active roles from the database
        // 4. Effective permissions from RBAC
        //
        // Invalid identities receive a denied
        // GradeAuthorizationContext.

        return await _contextFactory.CreateAsync(
            principal,
            cancellationToken);
    }
}
