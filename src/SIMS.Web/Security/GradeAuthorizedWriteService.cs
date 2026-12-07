
using System;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Http;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;

namespace SIMS.Web.Security;

/// <summary>
/// Provides an authenticated entry point for
/// grade write operations.
///
/// This class does not accept a client-supplied
/// performedByUserId.
///
/// The actor is resolved from the authenticated
/// HTTP request through GradeAuthorizationContextFactory.
/// </summary>
public sealed class GradeAuthorizedWriteService
{
    // ==========================================
    // 1. DEPENDENCIES
    // ==========================================

    private readonly IHttpContextAccessor
        _httpContextAccessor;

    private readonly GradeAuthorizationContextFactory
        _contextFactory;

    private readonly GradeOperationAuthorizationService
        _authorizationService;

    private readonly IGradeRepository
        _gradeRepository;

    private readonly IGradeService
        _gradeService;

    // ==========================================
    // 2. CONSTRUCTOR
    // ==========================================

    public GradeAuthorizedWriteService(
        IHttpContextAccessor httpContextAccessor,
        GradeAuthorizationContextFactory contextFactory,
        GradeOperationAuthorizationService
            authorizationService,
        IGradeRepository gradeRepository,
        IGradeService gradeService)
    {
        _httpContextAccessor =
            httpContextAccessor
            ?? throw new ArgumentNullException(
                nameof(httpContextAccessor));

        _contextFactory =
            contextFactory
            ?? throw new ArgumentNullException(
                nameof(contextFactory));

        _authorizationService =
            authorizationService
            ?? throw new ArgumentNullException(
                nameof(authorizationService));

        _gradeRepository =
            gradeRepository
            ?? throw new ArgumentNullException(
                nameof(gradeRepository));

        _gradeService =
            gradeService
            ?? throw new ArgumentNullException(
                nameof(gradeService));
    }

    // ==========================================
    // 3. UPDATE GRADE SCORE
    // ==========================================

    public async Task<bool> UpdateScoreAsync(
        UpdateGradeEntryScoreRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Obtain a trusted authenticated actor.
        var context =
            await GetAuthenticatedContextAsync(
                cancellationToken);

        // Invalid identifiers are rejected before
        // reading grade data.
        if (request.GradeEntryId <= 0)
        {
            return false;
        }

        // Resolve the grade sheet from the actual
        // grade entry in the database.
        //
        // Never accept GradeSheetId supplied by
        // the client as proof of ownership.
        var entry =
            await _gradeRepository.GetEntryByIdAsync(
                request.GradeEntryId,
                cancellationToken);

        if (entry == null)
        {
            return false;
        }

        // Require role, permission and lecturer
        // assignment before invoking GradeService.
        var allowed =
            await _authorizationService
                .CanEnterGradeSheetAsync(
                    context,
                    entry.GradeSheetId,
                    cancellationToken);

        EnsureAllowed(allowed);

        // The actor is always the UserId obtained
        // from the trusted authorization context.
        return await _gradeService.UpdateScoreAsync(
            request,
            context.UserId,
            cancellationToken);
    }

    // ==========================================
    // 4. SUBMIT GRADE SHEET
    // ==========================================

    public async Task<bool> ChangeSheetStatusAsync(
        ChangeGradeSheetStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var context =
            await GetAuthenticatedContextAsync(
                cancellationToken);

        if (request.GradeSheetId <= 0)
        {
            return false;
        }

        var allowed =
            await _authorizationService
                .CanSubmitGradeSheetAsync(
                    context,
                    request.GradeSheetId,
                    cancellationToken);

        EnsureAllowed(allowed);

        // Existing GradeService continues to check
        // RowVersion, workflow transitions,
        // submission readiness and transactions.
        return await _gradeService
            .ChangeSheetStatusAsync(
                request,
                context.UserId,
                cancellationToken);
    }

    // ==========================================
    // 5. APPROVE OR RETURN GRADE SHEET
    // ==========================================

    public async Task<bool> DecideApprovalAsync(
        GradeApprovalDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var context =
            await GetAuthenticatedContextAsync(
                cancellationToken);

        if (request.GradeSheetId <= 0)
        {
            return false;
        }

        // Both approval and return decisions
        // require the grade review permission.
        var allowed = await _authorizationService
            .CanReviewGradeSheetAsync(
                context,
                request.GradeSheetId,
                cancellationToken);

        EnsureAllowed(allowed);

        // Existing GradeService continues to
        // validate the decision, RowVersion,
        // state transition and approval record.
        return await _gradeService
            .DecideApprovalAsync(
                request,
                context.UserId,
                cancellationToken);
    }

    // ==========================================
    // 6. LOAD AUTHENTICATED CONTEXT
    // ==========================================

    private async Task<GradeAuthorizationContext>
        GetAuthenticatedContextAsync(
            CancellationToken cancellationToken)
    {
        // Do not construct an identity from
        // request body, query string or headers.
        var principal =
            _httpContextAccessor.HttpContext?.User;

        var context =
            await _contextFactory.CreateAsync(
                principal,
                cancellationToken);

        if (!context.HasValidIdentity())
        {
            throw new UnauthorizedAccessException(
                "An authenticated SIMS account " +
                "is required for grade operations.");
        }

        return context;
    }

    // ==========================================
    // 7. DENY UNAUTHORIZED OPERATIONS
    // ==========================================

    private static void EnsureAllowed(bool allowed)
    {
        if (!allowed)
        {
            throw new UnauthorizedAccessException(
                "The current account is not " +
                "authorized to perform this " +
                "grade operation.");
        }
    }
}
