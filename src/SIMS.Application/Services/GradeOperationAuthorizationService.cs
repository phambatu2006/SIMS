
using System;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Repositories;

namespace SIMS.Application.Services;

public sealed class GradeOperationAuthorizationService
{
    // ==========================================
    // 1. DEPENDENCIES
    // ==========================================

    private readonly IGradeOwnershipRepository
        _ownershipRepository;

    // ==========================================
    // 2. CONSTRUCTOR
    // ==========================================

    public GradeOperationAuthorizationService(
        IGradeOwnershipRepository ownershipRepository)
    {
        _ownershipRepository = ownershipRepository
            ?? throw new ArgumentNullException(
                nameof(ownershipRepository));
    }

    // ==========================================
    // 3. CAN ENTER GRADES
    // ==========================================

    public Task<bool> CanEnterGradeSheetAsync(
        GradeAuthorizationContext context,
        int gradeSheetId,
        CancellationToken cancellationToken = default)
    {
        return CanAccessGradeSheetAsync(
            context,
            gradeSheetId,
            GradePermissions.Enter,
            cancellationToken);
    }

    // ==========================================
    // 4. CAN SUBMIT GRADE SHEET
    // ==========================================

    public Task<bool> CanSubmitGradeSheetAsync(
        GradeAuthorizationContext context,
        int gradeSheetId,
        CancellationToken cancellationToken = default)
    {
        return CanAccessGradeSheetAsync(
            context,
            gradeSheetId,
            GradePermissions.Submit,
            cancellationToken);
    }

    // ==========================================
    // 5. CAN REVIEW GRADE SHEET
    // ==========================================

    public bool CanReviewGradeSheet(
        GradeAuthorizationContext context,
        int gradeSheetId)
    {
        if (context == null ||
            !context.HasValidIdentity() ||
            gradeSheetId <= 0)
        {
            return false;
        }

        return GradeAccessPolicy.CanReviewGradeSheet(
            GradeRolePermissionRules.Admin,
            context.IsAuthenticated,
            context.HasRoleAndPermission(
                GradeRolePermissionRules.Admin,
                GradePermissions.Review));
    }

    // Async path required for AcademicApprover, preserving legacy Admin API.
    // Never use the synchronous method to authorize AcademicApprover.
    public async Task<bool> CanReviewGradeSheetAsync(
        GradeAuthorizationContext context,
        int gradeSheetId,
        CancellationToken cancellationToken = default)
    {
        if (context == null || !context.HasValidIdentity() || gradeSheetId <= 0)
            return false;

        // Retain existing Administrator behavior for compatibility.
        if (CanReviewGradeSheet(context, gradeSheetId))
            return true;

        if (!context.HasRoleAndPermission(
                GradeRolePermissionRules.AcademicApprover,
                GradePermissions.Review))
            return false;

        return await _ownershipRepository
            .IsAcademicApproverAssignedToGradeSheetFacultyAsync(
                context.UserId, gradeSheetId, cancellationToken);
    }

    // ==========================================
    // 6. CAN PUBLISH GRADE SHEET
    // ==========================================

    public bool CanPublishGradeSheet(
        GradeAuthorizationContext context,
        int gradeSheetId)
    {
        if (context == null ||
            !context.HasValidIdentity() ||
            gradeSheetId <= 0)
        {
            return false;
        }

        // Preserve existing Administrator publishing access.
        if (context.HasRoleAndPermission(
                GradeRolePermissionRules.Admin,
                GradePermissions.Publish))
        {
            return GradeAccessPolicy.CanPublishGradeSheet(
                GradeRolePermissionRules.Admin,
                context.IsAuthenticated,
                true);
        }

        // AcademicStaff may publish only when the effective RBAC
        // permission is present. Workflow/status validation and
        // optimistic concurrency remain in GradePublishingService.
        return GradeAccessPolicy.CanPublishGradeSheet(
            GradeRolePermissionRules.AcademicStaff,
            context.IsAuthenticated,
            context.HasRoleAndPermission(
                GradeRolePermissionRules.AcademicStaff,
                GradePermissions.Publish));
    }

    // ==========================================
    // 7. STUDENT VIEW OWN PUBLISHED GRADE
    // ==========================================

    public async Task<bool> CanViewOwnPublishedGradeAsync(
        GradeAuthorizationContext context,
        long gradeEntryId,
        CancellationToken cancellationToken = default)
    {
        if (context == null ||
            !context.HasValidIdentity() ||
            gradeEntryId <= 0)
        {
            return false;
        }

        if (!context.HasRoleAndPermission(
                GradeRolePermissionRules.Student,
                GradePermissions.View))
        {
            return false;
        }

        var isOwnPublishedGrade =
            await _ownershipRepository
                .CanStudentViewGradeEntryAsync(
                    context.UserId,
                    gradeEntryId,
                    cancellationToken);

        return GradeAccessPolicy.CanViewStudentGrade(
            GradeRolePermissionRules.Student,
            context.IsAuthenticated,
            context.HasPermission(
                GradePermissions.View),
            isOwnPublishedGrade);
    }

    // ==========================================
    // 8. CAN VIEW INTERNAL GRADE SHEET
    // ==========================================

    // NEW:
    // Admin may view with grades.view.
    //
    // Lecturer needs grades.view and an
    // assignment to the grade sheet.
    //
    // Student cannot view an internal
    // GradeSheet. Students must use the
    // published-grade ownership check.

    public Task<bool> CanViewGradeSheetAsync(
        GradeAuthorizationContext context,
        int gradeSheetId,
        CancellationToken cancellationToken = default)
    {
        return CanAccessGradeSheetAsync(
            context,
            gradeSheetId,
            GradePermissions.View,
            cancellationToken);
    }

    // ==========================================
    // 9. PRIVATE: GRADE SHEET ACCESS
    // ==========================================

    private async Task<bool> CanAccessGradeSheetAsync(
        GradeAuthorizationContext context,
        int gradeSheetId,
        string permission,
        CancellationToken cancellationToken)
    {
        // A. VERIFY IDENTITY

        if (context == null ||
            !context.HasValidIdentity() ||
            gradeSheetId <= 0)
        {
            return false;
        }

        // B. ADMIN ACCESS

        if (context.HasRoleAndPermission(
                GradeRolePermissionRules.Admin,
                permission))
        {
            return GradeAccessPolicy.CanAccessSection(
                GradeRolePermissionRules.Admin,
                permission,
                context.IsAuthenticated,
                context.HasPermission(permission),
                isAssignedLecturer: false);
        }

        // AcademicStaff read access requires a real grades.view permission.
        // This is intentionally read-only: Enter/Submit remain denied.
        if (permission == GradePermissions.View &&
            context.HasRoleAndPermission(
                GradeRolePermissionRules.AcademicStaff,
                GradePermissions.View))
        {
            return true;
        }

        // C. ACADEMIC APPROVER READ ACCESS
        // Every sheet requires its own currently-effective Faculty scope.
        // This branch applies to reading only; never grants Enter/Submit.
        if (permission == GradePermissions.View &&
            context.HasRoleAndPermission(
                GradeRolePermissionRules.AcademicApprover,
                GradePermissions.View))
        {
            return await _ownershipRepository
                .IsAcademicApproverAssignedToGradeSheetFacultyAsync(
                    context.UserId,
                    gradeSheetId,
                    cancellationToken);
        }

        // C. LECTURER PERMISSION

        if (!context.HasRoleAndPermission(
                GradeRolePermissionRules.Lecturer,
                permission))
        {
            return false;
        }

        // D. LECTURER OWNERSHIP

        var isAssignedLecturer =
            await _ownershipRepository
                .IsLecturerAssignedToGradeSheetAsync(
                    context.UserId,
                    gradeSheetId,
                    cancellationToken);

        // E. FINAL ACCESS POLICY

        return GradeAccessPolicy.CanAccessSection(
            GradeRolePermissionRules.Lecturer,
            permission,
            context.IsAuthenticated,
            context.HasPermission(permission),
            isAssignedLecturer);
    }
}
