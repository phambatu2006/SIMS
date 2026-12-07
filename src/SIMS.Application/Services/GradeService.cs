using System.ComponentModel.DataAnnotations;
using SIMS.Application.Authorization;

using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Domain.Grading;

namespace SIMS.Application.Services;

public sealed class GradeService : IGradeService
{
    // ==========================================
    // 1. DEPENDENCIES
    // ==========================================

    private readonly IGradeRepository _repository;

    private readonly IUnitOfWork _unitOfWork;

    private readonly IGradeTransaction _transaction;

    private readonly
        IGradeSheetSubmissionReadinessRepository?
        _readinessRepository;

    private readonly
        IGradeApprovalRecordRepository?
        _approvalRecordRepository;

    // Set by the production DI constructor.
    // Legacy constructors remain available for existing isolated tests.
    private readonly IGradeAuthorizationContextProvider?
        _authorizationContextProvider;

    private readonly GradeOperationAuthorizationService?
        _operationAuthorizationService;

    // ==========================================
    // 2. CONSTRUCTOR - EXISTING TESTS
    // ==========================================

    // Supports existing tests with 3 dependencies.

    internal GradeService(
        IGradeRepository repository,
        IUnitOfWork unitOfWork,
        IGradeTransaction transaction)
    {
        _repository = repository
            ?? throw new ArgumentNullException(
                nameof(repository));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(
                nameof(unitOfWork));

        _transaction = transaction
            ?? throw new ArgumentNullException(
                nameof(transaction));

        _readinessRepository = null;

        _approvalRecordRepository = null;
    }

    // ==========================================
    // 3. CONSTRUCTOR - SUBMISSION WORKFLOW
    // ==========================================

    internal GradeService(
        IGradeRepository repository,
        IUnitOfWork unitOfWork,
        IGradeTransaction transaction,
        IGradeSheetSubmissionReadinessRepository
            readinessRepository)
        : this(
            repository,
            unitOfWork,
            transaction)
    {
        _readinessRepository = readinessRepository
            ?? throw new ArgumentNullException(
                nameof(readinessRepository));
    }

    // ==========================================
    // 4. CONSTRUCTOR - APPROVAL WORKFLOW
    // ==========================================

    // Production DI uses this constructor
    // when all 5 dependencies are registered.

    internal GradeService(
        IGradeRepository repository,
        IUnitOfWork unitOfWork,
        IGradeTransaction transaction,
        IGradeSheetSubmissionReadinessRepository
            readinessRepository,
        IGradeApprovalRecordRepository
            approvalRecordRepository)
        : this(
            repository,
            unitOfWork,
            transaction,
            readinessRepository)
    {
        _approvalRecordRepository =
            approvalRecordRepository
            ?? throw new ArgumentNullException(
                nameof(approvalRecordRepository));
    }

    // ==========================================
    // 4A. CONSTRUCTOR - AUTHORIZED PRODUCTION
    // ==========================================

    // ASP.NET Core DI selects this longest resolvable
    // constructor when all dependencies are registered.
    // It enables authorization inside the transaction.

    public GradeService(
        IGradeRepository repository,
        IUnitOfWork unitOfWork,
        IGradeTransaction transaction,
        IGradeSheetSubmissionReadinessRepository readinessRepository,
        IGradeApprovalRecordRepository approvalRecordRepository,
        IGradeAuthorizationContextProvider authorizationContextProvider,
        GradeOperationAuthorizationService operationAuthorizationService)
        : this(
            repository,
            unitOfWork,
            transaction,
            readinessRepository,
            approvalRecordRepository)
    {
        _authorizationContextProvider = authorizationContextProvider
            ?? throw new ArgumentNullException(
                nameof(authorizationContextProvider));

        _operationAuthorizationService = operationAuthorizationService
            ?? throw new ArgumentNullException(
                nameof(operationAuthorizationService));
    }

    // ==========================================
    // 5. GET ALL GRADE SHEETS
    // ==========================================

    public async Task<IReadOnlyList<GradeSheetDto>>
        GetAllSheetsAsync(
            CancellationToken cancellationToken = default)
    {
        // Compatibility for legacy isolated tests only.
        // Production always resolves the authorized 7-dependency constructor.
        if (_authorizationContextProvider == null ||
            _operationAuthorizationService == null)
        {
            var legacySheets = await _repository.GetAllSheetsAsync(
                cancellationToken);
            return legacySheets.Select(MapSheet).ToList();
        }

        var context = await _authorizationContextProvider
            .GetCurrentAsync(cancellationToken);

        // Reject before reading the collection. Students may only use
        // the individual, published, own-grade endpoint.
        if (context == null || !context.HasValidIdentity() ||
            !(context.HasRoleAndPermission(
                  GradeRolePermissionRules.Admin,
                  GradePermissions.View) ||
              context.HasRoleAndPermission(
                  GradeRolePermissionRules.Lecturer,
                  GradePermissions.View) ||
              context.HasRoleAndPermission(
                  GradeRolePermissionRules.AcademicApprover,
                  GradePermissions.View) ||
              context.HasRoleAndPermission(
                  GradeRolePermissionRules.AcademicStaff,
                  GradePermissions.View)))
        {
            throw new UnauthorizedAccessException(
                "The current account cannot list internal grade sheets.");
        }

        var sheets = await _repository.GetAllSheetsAsync(
            cancellationToken);
        var visible = new List<GradeSheetDto>();

        // Filter EACH sheet; a lecturer must never receive a sheet from
        // an unassigned section. Reuse the established policy/ownership check.
        foreach (var sheet in sheets)
        {
            if (await _operationAuthorizationService
                .CanViewGradeSheetAsync(
                    context, sheet.GradeSheetId, cancellationToken))
            {
                visible.Add(MapSheet(sheet));
            }
        }

        return visible;
    }

    // ==========================================
    // 6. GET GRADE SHEET BY ID
    // ==========================================

    public async Task<GradeSheetDto?>
        GetSheetByIdAsync(
            int gradeSheetId,
            CancellationToken cancellationToken = default)
    {
        if (gradeSheetId <= 0)
            return null;

        var sheet =
            await _repository.GetSheetByIdAsync(
                gradeSheetId,
                cancellationToken);

        if (sheet == null)
            return null;

        // Production constructor enforces the authenticated user's
        // grades.view permission and lecturer ownership before returning
        // an internal GradeSheet. Legacy isolated tests retain their
        // previous construction path until they are migrated.
        await EnforceReadSheetAuthorizationAsync(
            sheet.GradeSheetId,
            cancellationToken);

        return MapSheet(sheet);
    }

    // ==========================================
    // 7. GET GRADE SHEET BY SECTION ID
    // ==========================================

    public async Task<GradeSheetDto?>
        GetSheetBySectionIdAsync(
            int sectionId,
            CancellationToken cancellationToken = default)
    {
        if (sectionId <= 0)
            return null;

        var sheet =
            await _repository.GetSheetBySectionIdAsync(
                sectionId,
                cancellationToken);

        if (sheet == null)
            return null;

        // Verify grades.view and lecturer ownership before
        // returning internal grade-sheet information.
        await EnforceReadSheetAuthorizationAsync(
            sheet.GradeSheetId,
            cancellationToken);

        return MapSheet(sheet);
    }

    // ==========================================
    // 8. GET COMPONENTS BY COURSE
    // ==========================================

    public async Task<IReadOnlyList<GradeComponentDto>>
        GetComponentsByCourseIdAsync(
            int courseId,
            CancellationToken cancellationToken = default)
    {
        if (courseId <= 0)
            return Array.Empty<GradeComponentDto>();

        var components =
            await _repository
                .GetComponentsByCourseIdAsync(
                    courseId,
                    cancellationToken);

        return components
            .Select(MapComponent)
            .ToList();
    }

    // ==========================================
    // 9. GET ENTRIES BY SHEET
    // ==========================================

    public async Task<IReadOnlyList<GradeEntryDto>>
        GetEntriesBySheetIdAsync(
            int gradeSheetId,
            CancellationToken cancellationToken = default)
    {
        if (gradeSheetId <= 0)
            return Array.Empty<GradeEntryDto>();

        // Authorize before loading any grade entries.
        // Students cannot use this internal list endpoint.
        await EnforceReadSheetAuthorizationAsync(
            gradeSheetId,
            cancellationToken);

        var entries =
            await _repository
                .GetEntriesBySheetIdAsync(
                    gradeSheetId,
                    cancellationToken);

        if (entries.Count == 0)
            return Array.Empty<GradeEntryDto>();

        var displayByEntry = (await GetEntryDisplayAsync(gradeSheetId, null, cancellationToken))
            .ToDictionary(display => display.GradeEntryId);
        return entries
            .Select(entry => MapEntry(entry, displayByEntry.GetValueOrDefault(entry.GradeEntryId)))
            .ToList();
    }

    // ==========================================
    // 10. GET GRADE ENTRY BY ID
    // ==========================================

    public async Task<GradeEntryDto?>
        GetEntryByIdAsync(
            long gradeEntryId,
            CancellationToken cancellationToken = default)
    {
        if (gradeEntryId <= 0)
            return null;

        var entry =
            await _repository.GetEntryByIdAsync(
                gradeEntryId,
                cancellationToken);

        if (entry == null)
            return null;

        // The individual grade-entry endpoint supports two distinct
        // authorization paths:
        // - Admin/Lecturer: internal sheet access (role, view permission,
        //   and lecturer ownership).
        // - Student: their OWN grade entry, on a PUBLISHED sheet only.
        // Do not return entry details until the appropriate check passes.
        await EnforceReadEntryAuthorizationAsync(
            entry.GradeEntryId,
            entry.GradeSheetId,
            cancellationToken);

        var displays = await GetEntryDisplayAsync(
            entry.GradeSheetId, entry.GradeEntryId, cancellationToken);
        return MapEntry(entry, displays.FirstOrDefault());
    }

    private Task<IReadOnlyList<GradeEntryDisplay>> GetEntryDisplayAsync(
        int gradeSheetId, long? gradeEntryId, CancellationToken cancellationToken) =>
        _repository is IGradeEntryDisplayReader reader
            ? reader.GetEntryDisplayAsync(gradeSheetId, gradeEntryId, cancellationToken)
            : Task.FromResult<IReadOnlyList<GradeEntryDisplay>>(Array.Empty<GradeEntryDisplay>());

    // ==========================================
    // 11. GET GRADE CHANGE HISTORY
    // ==========================================

    public async Task<IReadOnlyList<GradeChangeHistoryDto>>
        GetChangeHistoryAsync(
            long gradeEntryId,
            CancellationToken cancellationToken = default)
    {
        if (gradeEntryId <= 0)
            return Array.Empty<GradeChangeHistoryDto>();

        // Compatibility for pre-authorization isolated test fixtures.
        // No production endpoint may use a legacy constructor.
        if (_authorizationContextProvider != null &&
            _operationAuthorizationService != null)
        {
            var context = await _authorizationContextProvider
                .GetCurrentAsync(cancellationToken);

            // History includes audit details (actor, previous scores,
            // correction reasons). Students must not read this endpoint.
            if (context == null || !context.HasValidIdentity() ||
                !(context.HasRoleAndPermission(
                      GradeRolePermissionRules.Admin,
                      GradePermissions.View) ||
                  context.HasRoleAndPermission(
                      GradeRolePermissionRules.Lecturer,
                      GradePermissions.View)))
            {
                throw new UnauthorizedAccessException(
                    "The current account cannot view grade change history.");
            }

            var entry = await _repository.GetEntryByIdAsync(
                gradeEntryId, cancellationToken);
            if (entry == null)
                return Array.Empty<GradeChangeHistoryDto>();

            if (!await _operationAuthorizationService
                .CanViewGradeSheetAsync(
                    context, entry.GradeSheetId, cancellationToken))
            {
                throw new UnauthorizedAccessException(
                    "The current account cannot view this grade entry history.");
            }
        }

        var histories = await _repository
            .GetChangeHistoryByEntryIdAsync(
                gradeEntryId, cancellationToken);

        return histories.Select(MapHistory).ToList();
    }

    // ==========================================
    // 12. UPDATE GRADE SCORE
    // ==========================================

    public async Task<bool> UpdateScoreAsync(
        UpdateGradeEntryScoreRequest request,
        int performedByUserId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateRequest(request);

        if (performedByUserId <= 0)
        {
            throw new ValidationException(
                "Invalid user account.");
        }

        if (!request.HasExpectedSnapshot)
        {
            throw new ValidationException(
                "Original grade snapshot is required.");
        }

        if (!request.Score.HasValue)
        {
            throw new ValidationException(
                "Score is required.");
        }

        var newScore = request.Score.Value;

        if (newScore < 0m ||
            newScore > 10m ||
            decimal.Round(newScore, 2) != newScore)
        {
            throw new ValidationException(
                "Score must be between 0 and 10 " +
                "with at most two decimal places.");
        }

        var reason =
            request.Reason?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(reason) ||
            reason.Length > 600)
        {
            throw new ValidationException(
                "A valid reason is required.");
        }

        // First read determines the lock key.
        // Re-read after transaction lock.

        var initialEntry =
            await _repository.GetEntryByIdAsync(
                request.GradeEntryId,
                cancellationToken);

        if (initialEntry == null)
            return false;

        var gradeSheetId =
            initialEntry.GradeSheetId;

        return await _transaction.ExecuteAsync(
            gradeSheetId,
            async ct =>
            {
                var entry =
                    await _repository.GetEntryByIdAsync(
                        request.GradeEntryId,
                        ct);

                if (entry == null)
                    return false;

                if (entry.GradeSheetId != gradeSheetId)
                {
                    throw new ValidationException(
                        "GradeEntry changed its GradeSheet. " +
                        "Reload and try again.");
                }

                var sheet =
                    await _repository.GetSheetByIdAsync(
                        gradeSheetId,
                        ct);

                if (sheet == null)
                {
                    throw new ValidationException(
                        "GradeSheet does not exist.");
                }

                await EnforceWriteAuthorizationAsync(
                    performedByUserId,
                    gradeSheetId,
                    GradePermissions.Enter,
                    ct);

                if (!GradeSheetWorkflow.CanEditScores(
                        sheet.Status))
                {
                    throw new ValidationException(
                        "Scores can only be edited " +
                        "when the GradeSheet is " +
                        "Draft or Returned.");
                }

                var isConsistent =
                    await _repository
                        .IsGradeEntryConsistentAsync(
                            entry.GradeEntryId,
                            ct);

                if (!isConsistent)
                {
                    throw new ValidationException(
                        "GradeEntry relationships " +
                        "are inconsistent.");
                }

                var userExists =
                    await _repository
                        .UserAccountExistsAsync(
                            performedByUserId,
                            ct);

                if (!userExists)
                {
                    throw new ValidationException(
                        "User account does not exist.");
                }

                // Detect stale edits.

                if (entry.Score != request.ExpectedScore ||
                    entry.UpdatedAt !=
                        request.ExpectedUpdatedAt)
                {
                    throw new ValidationException(
                        "This grade was modified " +
                        "by another user. Reload it " +
                        "before saving.");
                }

                // No actual score change.

                if (entry.Score == newScore)
                    return true;

                var oldScore = entry.Score;
                var changedAt = DateTime.UtcNow;

                entry.Score = newScore;
                entry.UpdatedAt = changedAt;

                _repository.UpdateEntry(entry);

                var history = new GradeChangeHistory
                {
                    GradeEntryId = entry.GradeEntryId,
                    ChangedBy = performedByUserId,
                    OldScore = oldScore,
                    NewScore = newScore,
                    Reason = reason,
                    ChangedAt = changedAt
                };

                await _repository
                    .AddChangeHistoryAsync(
                        history,
                        ct);

                await _unitOfWork.SaveChangesAsync(ct);

                return true;
            },
            cancellationToken);
    }

    // ==========================================
    // 13. SUBMIT GRADE SHEET
    // ==========================================

    public async Task<bool> ChangeSheetStatusAsync(
        ChangeGradeSheetStatusRequest request,
        int performedByUserId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateRequest(request);

        if (request.GradeSheetId <= 0)
        {
            throw new ValidationException(
                "Invalid GradeSheetId.");
        }

        if (performedByUserId <= 0)
        {
            throw new ValidationException(
                "Invalid user account.");
        }

        if (!GradeSheetWorkflow.IsValidStatus(
                request.Status))
        {
            throw new ValidationException(
                "Invalid target GradeSheet status.");
        }

        // Only Submit is supported here.
        // Approve and Return use
        // DecideApprovalAsync().

        if (request.Status !=
            GradeSheetWorkflow.Submitted)
        {
            throw new NotSupportedException(
                "Only GradeSheet submission " +
                "is enabled by this method.");
        }

        if (request.RowVersion == null ||
            request.RowVersion.Length != 8)
        {
            throw new ValidationException(
                "A valid GradeSheet RowVersion " +
                "is required. Reload the sheet.");
        }

        if (_readinessRepository == null)
        {
            throw new NotSupportedException(
                "Submission readiness repository " +
                "is not configured.");
        }

        return await _transaction.ExecuteAsync(
            request.GradeSheetId,
            async ct =>
            {
                var sheet =
                    await _repository.GetSheetByIdAsync(
                        request.GradeSheetId,
                        ct);

                if (sheet == null)
                    return false;

                await EnforceWriteAuthorizationAsync(
                    performedByUserId,
                    sheet.GradeSheetId,
                    GradePermissions.Submit,
                    ct);

                // Optimistic concurrency check.

                if (sheet.RowVersion == null ||
                    !sheet.RowVersion.SequenceEqual(
                        request.RowVersion))
                {
                    throw new ValidationException(
                        "GradeSheet was modified " +
                        "by another user. Reload " +
                        "before submitting.");
                }

                GradeSheetWorkflow.ValidateTransition(
                    sheet.Status,
                    request.Status);

                var userExists =
                    await _repository
                        .UserAccountExistsAsync(
                            performedByUserId,
                            ct);

                if (!userExists)
                {
                    throw new ValidationException(
                        "User account does not exist.");
                }

                var isReady =
                    await _readinessRepository
                        .IsReadyForSubmissionAsync(
                            request.GradeSheetId,
                            ct);

                if (!isReady)
                {
                    throw new ValidationException(
                        "GradeSheet is not ready " +
                        "for submission. Verify " +
                        "required scores, component " +
                        "weights and enrollments.");
                }

                sheet.Status =
                    GradeSheetWorkflow.Submitted;

                sheet.SubmittedAt = DateTime.UtcNow;

                _repository.UpdateSheet(sheet);

                await _unitOfWork.SaveChangesAsync(ct);

                return true;
            },
            cancellationToken);
    }

    // ==========================================
    // 14. APPROVE OR RETURN GRADE SHEET
    // ==========================================

    public async Task<bool> DecideApprovalAsync(
        GradeApprovalDecisionRequest request,
        int performedByUserId,
        CancellationToken cancellationToken = default)
    {
        // ======================================
        // A. VALIDATE REQUEST
        // ======================================

        GradeApprovalDecisionRules.ValidateRequest(
            request);

        if (performedByUserId <= 0)
        {
            throw new ValidationException(
                "Invalid user account.");
        }

        if (_approvalRecordRepository == null)
        {
            throw new NotSupportedException(
                "Approval repository is not configured.");
        }

        // ======================================
        // B. BEGIN TRANSACTION
        // ======================================

        return await _transaction.ExecuteAsync(
            request.GradeSheetId,
            async ct =>
            {
                // ==================================
                // C. LOAD GRADE SHEET
                // ==================================

                var sheet =
                    await _repository.GetSheetByIdAsync(
                        request.GradeSheetId,
                        ct);

                if (sheet == null)
                    return false;

                await EnforceWriteAuthorizationAsync(
                    performedByUserId,
                    sheet.GradeSheetId,
                    GradePermissions.Review,
                    ct);

                // ==================================
                // D. CHECK ROWVERSION
                // ==================================

                if (sheet.RowVersion == null ||
                    !sheet.RowVersion.SequenceEqual(
                        request.RowVersion))
                {
                    throw new ValidationException(
                        "GradeSheet was modified " +
                        "by another user. Reload " +
                        "before making an approval " +
                        "decision.");
                }

                // ==================================
                // E. CHECK STATUS TRANSITION
                // ==================================

                GradeApprovalDecisionRules
                    .ValidateTransition(
                        sheet.Status,
                        request.Decision);

                // ==================================
                // F. CHECK USER EXISTS
                // ==================================

                var userExists =
                    await _repository
                        .UserAccountExistsAsync(
                            performedByUserId,
                            ct);

                if (!userExists)
                {
                    throw new ValidationException(
                        "User account does not exist.");
                }

                // NOTE:
                // User existence is not
                // authorization.
                //
                // The operation must remain
                // inaccessible through HTTP
                // until RBAC and ownership
                // checks are implemented.

                // ==================================
                // G. NORMALIZE REASON
                // ==================================

                var reason =
                    GradeApprovalDecisionRules
                        .NormalizeReason(
                            request.Reason);

                var decidedAt = DateTime.UtcNow;

                // ==================================
                // H. UPDATE GRADE SHEET
                // ==================================

                sheet.Status = request.Decision;

                if (request.Decision ==
                    GradeApprovalDecisionRules.Approved)
                {
                    sheet.ApprovedAt = decidedAt;
                }
                else
                {
                    sheet.ApprovedAt = null;
                }

                _repository.UpdateSheet(sheet);

                // ==================================
                // I. CREATE APPROVAL RECORD
                // ==================================

                var approvalRecord = new ApprovalRecord
                {
                    GradeSheetId = sheet.GradeSheetId,
                    DecidedBy = performedByUserId,
                    Decision = request.Decision,
                    Reason = reason,
                    DecidedAt = decidedAt
                };

                await _approvalRecordRepository
                    .AddAsync(
                        approvalRecord,
                        ct);

                // ==================================
                // J. SAVE ATOMICALLY
                // ==================================

                // The SQL transaction is owned by
                // IGradeTransaction.
                //
                // Both entity updates are saved
                // in the same UnitOfWork.

                await _unitOfWork.SaveChangesAsync(ct);

                return true;
            },
            cancellationToken);
    }

    // ==========================================
    // 14A. ENFORCE READ SHEET AUTHORIZATION
    // ==========================================

    private async Task EnforceReadSheetAuthorizationAsync(
        int gradeSheetId,
        CancellationToken cancellationToken)
    {
        // Legacy constructors are retained for old isolated tests only.
        // Production DI explicitly uses the seven-dependency constructor.
        // This compatibility branch MUST NOT be used by an HTTP endpoint.
        if (_authorizationContextProvider == null ||
            _operationAuthorizationService == null)
        {
            return;
        }

        var context = await _authorizationContextProvider
            .GetCurrentAsync(cancellationToken);

        if (context == null || !context.HasValidIdentity())
        {
            throw new UnauthorizedAccessException(
                "An authenticated SIMS account is required to view grades.");
        }

        var allowed = await _operationAuthorizationService
            .CanViewGradeSheetAsync(
                context,
                gradeSheetId,
                cancellationToken);

        if (!allowed)
        {
            throw new UnauthorizedAccessException(
                "The current account cannot view this grade sheet.");
        }
    }

    // ==========================================
    // 14B. ENFORCE INDIVIDUAL ENTRY READ AUTHORIZATION
    // ==========================================

    private async Task EnforceReadEntryAuthorizationAsync(
        long gradeEntryId,
        int gradeSheetId,
        CancellationToken cancellationToken)
    {
        // Compatibility for existing isolated legacy-constructor tests.
        // Production DI MUST use the authorized 7-dependency constructor.
        if (_authorizationContextProvider == null ||
            _operationAuthorizationService == null)
        {
            return;
        }

        var context = await _authorizationContextProvider
            .GetCurrentAsync(cancellationToken);

        if (context == null || !context.HasValidIdentity())
        {
            throw new UnauthorizedAccessException(
                "An authenticated SIMS account is required to view grades.");
        }

        // Internal staff may read an entry only when they have
        // grades.view and the underlying grade sheet is accessible.
        // Admin requires the view permission. Lecturer additionally
        // requires ownership of the grade sheet.
        if (context.HasRoleAndPermission(
                GradeRolePermissionRules.Admin,
                GradePermissions.View) ||
            context.HasRoleAndPermission(
                GradeRolePermissionRules.Lecturer,
                GradePermissions.View) ||
            context.HasRoleAndPermission(
                GradeRolePermissionRules.AcademicApprover,
                GradePermissions.View) ||
            context.HasRoleAndPermission(
                GradeRolePermissionRules.AcademicStaff,
                GradePermissions.View))
        {
            if (await _operationAuthorizationService
                    .CanViewGradeSheetAsync(
                        context, gradeSheetId, cancellationToken))
            {
                return;
            }
        }

        // Student access is scoped to the current user's own
        // PUBLISHED grade entry, checked by the ownership repository.
        if (context.HasRoleAndPermission(
                GradeRolePermissionRules.Student,
                GradePermissions.View) &&
            await _operationAuthorizationService
                .CanViewOwnPublishedGradeAsync(
                    context, gradeEntryId, cancellationToken))
        {
            return;
        }

        throw new UnauthorizedAccessException(
            "The current account cannot view this grade entry.");
    }

    // ==========================================
    // 14A. ENFORCE WRITE AUTHORIZATION
    // ==========================================

    private async Task EnforceWriteAuthorizationAsync(
        int performedByUserId,
        int gradeSheetId,
        string permission,
        CancellationToken cancellationToken)
    {
        // Existing 3/4/5-dependency constructors were retained
        // for legacy unit/integration tests. Production DI MUST
        // select the authorized seven-dependency constructor.
        // Do not expose a service built with legacy constructors
        // to any HTTP endpoint or untrusted caller.
        if (_authorizationContextProvider == null ||
            _operationAuthorizationService == null)
        {
            return;
        }

        var context = await _authorizationContextProvider
            .GetCurrentAsync(cancellationToken);

        if (context == null ||
            !context.HasValidIdentity() ||
            context.UserId != performedByUserId)
        {
            throw new UnauthorizedAccessException(
                "The acting user does not match the " +
                "authenticated SIMS account.");
        }

        bool allowed;
        if (permission == GradePermissions.Enter)
        {
            allowed = await _operationAuthorizationService
                .CanEnterGradeSheetAsync(
                    context, gradeSheetId, cancellationToken);
        }
        else if (permission == GradePermissions.Submit)
        {
            allowed = await _operationAuthorizationService
                .CanSubmitGradeSheetAsync(
                    context, gradeSheetId, cancellationToken);
        }
        else if (permission == GradePermissions.Review)
        {
            allowed = await _operationAuthorizationService
                .CanReviewGradeSheetAsync(
                    context, gradeSheetId, cancellationToken);
        }
        else
        {
            throw new UnauthorizedAccessException(
                "Unsupported grade authorization operation.");
        }

        if (!allowed)
        {
            throw new UnauthorizedAccessException(
                "The current account is not authorized " +
                "for this grade operation.");
        }
    }

    // ==========================================
    // 15. VALIDATION HELPER
    // ==========================================

    private static void ValidateRequest<T>(
        T request) where T : class
    {
        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);
    }

    // ==========================================
    // 16. MAP GRADE SHEET
    // ==========================================

    private static GradeSheetDto MapSheet(
        GradeSheet sheet)
    {
        return new GradeSheetDto
        {
            GradeSheetId = sheet.GradeSheetId,
            SectionId = sheet.SectionId,
            Status = sheet.Status,
            SubmittedAt = sheet.SubmittedAt,
            ApprovedAt = sheet.ApprovedAt,
            PublishedAt = sheet.PublishedAt,

            RowVersion =
                sheet.RowVersion?.ToArray()
                ?? Array.Empty<byte>()
        };
    }

    // ==========================================
    // 17. MAP GRADE COMPONENT
    // ==========================================

    private static GradeComponentDto MapComponent(
        GradeComponent component)
    {
        return new GradeComponentDto
        {
            ComponentId = component.ComponentId,
            CourseId = component.CourseId,
            ComponentName = component.ComponentName,
            Weight = component.Weight,
            IsRequired = component.IsRequired
        };
    }

    // ==========================================
    // 18. MAP GRADE ENTRY
    // ==========================================

    private static GradeEntryDto MapEntry(
        GradeEntry entry, GradeEntryDisplay? display)
    {
        return new GradeEntryDto
        {
            GradeEntryId = entry.GradeEntryId,
            GradeSheetId = entry.GradeSheetId,
            EnrollmentId = entry.EnrollmentId,
            ComponentId = entry.ComponentId,
            Display = display,
            Score = entry.Score,
            UpdatedAt = entry.UpdatedAt
        };
    }

    // ==========================================
    // 19. MAP GRADE CHANGE HISTORY
    // ==========================================

    private static GradeChangeHistoryDto MapHistory(
        GradeChangeHistory history)
    {
        return new GradeChangeHistoryDto
        {
            HistoryId = history.HistoryId,
            GradeEntryId = history.GradeEntryId,
            ChangedBy = history.ChangedBy,
            OldScore = history.OldScore,
            NewScore = history.NewScore,
            Reason = history.Reason,
            ChangedAt = history.ChangedAt
        };
    }
}
