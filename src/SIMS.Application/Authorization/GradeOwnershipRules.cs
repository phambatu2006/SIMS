
using SIMS.Application.Services;

namespace SIMS.Application.Authorization;

public static class GradeOwnershipRules
{
    // ==========================================
    // 1. CHECK LECTURER OWNERSHIP
    // ==========================================

    // Both IDs must come from trusted data:
    //
    // actorLecturerId:
    //   LecturerId linked to the logged-in user.
    //
    // sectionLecturerId:
    //   LecturerId assigned to the CourseSection.
    //
    // These IDs must never be trusted directly
    // from form input.

    public static bool IsAssignedLecturer(
        int? actorLecturerId,
        int? sectionLecturerId)
    {
        if (!actorLecturerId.HasValue ||
            !sectionLecturerId.HasValue)
        {
            return false;
        }

        if (actorLecturerId.Value <= 0 ||
            sectionLecturerId.Value <= 0)
        {
            return false;
        }

        return actorLecturerId.Value ==
            sectionLecturerId.Value;
    }

    // ==========================================
    // 2. CHECK SECTION ACCESS
    // ==========================================

    // Handles section-scoped permissions:
    // View, Enter, Submit.
    //
    // Review and Publish are separate
    // administrative operations.
    //
    // The permission must already be granted
    // through the actual authorization system.

    public static bool CanAccessSection(
        string? role,
        string? permission,
        int? actorLecturerId,
        int? sectionLecturerId)
    {
        if (!GradeRolePermissionRules
                .CanHavePermission(
                    role,
                    permission))
        {
            return false;
        }

        // This method never grants permission
        // to approve or publish a GradeSheet.

        if (permission is not (
            GradePermissions.View or
            GradePermissions.Enter or
            GradePermissions.Submit))
        {
            return false;
        }

        // Admin may access sections only
        // after the caller has verified
        // authentication and permission claims.

        if (role == GradeRolePermissionRules.Admin)
        {
            return true;
        }

        // Lecturer must own the CourseSection.

        if (role ==
            GradeRolePermissionRules.Lecturer)
        {
            return IsAssignedLecturer(
                actorLecturerId,
                sectionLecturerId);
        }

        // Student access is handled separately
        // at the individual grade level.

        return false;
    }

    // ==========================================
    // 3. CHECK STUDENT OWNERSHIP
    // ==========================================

    // actorStudentId:
    //   StudentId linked to the logged-in user.
    //
    // gradeStudentId:
    //   StudentId associated with the grade.

    public static bool IsOwnStudentRecord(
        int? actorStudentId,
        int? gradeStudentId)
    {
        if (!actorStudentId.HasValue ||
            !gradeStudentId.HasValue)
        {
            return false;
        }

        if (actorStudentId.Value <= 0 ||
            gradeStudentId.Value <= 0)
        {
            return false;
        }

        return actorStudentId.Value ==
            gradeStudentId.Value;
    }

    // ==========================================
    // 4. STUDENT VIEW PUBLISHED GRADE
    // ==========================================

    public static bool CanViewOwnPublishedGrade(
        string? role,
        string? permission,
        int? actorStudentId,
        int? gradeStudentId,
        string? gradeSheetStatus)
    {
        // Only students can use this
        // student-specific access rule.

        if (role !=
            GradeRolePermissionRules.Student)
        {
            return false;
        }

        // Require the View permission.

        if (!GradeRolePermissionRules
                .CanHavePermission(
                    role,
                    permission))
        {
            return false;
        }

        if (permission != GradePermissions.View)
        {
            return false;
        }

        // Unpublished grades are private.

        if (gradeSheetStatus !=
            GradeSheetWorkflow.Published)
        {
            return false;
        }

        // Student can only view their own grade.

        return IsOwnStudentRecord(
            actorStudentId,
            gradeStudentId);
    }
}
