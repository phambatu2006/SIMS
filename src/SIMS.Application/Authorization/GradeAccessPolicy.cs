
namespace SIMS.Application.Authorization;

public static class GradeAccessPolicy
{
    // ==========================================
    // 1. SECTION ACCESS
    // ==========================================

    // IMPORTANT:
    // All arguments must be obtained from
    // trusted authentication and database data.
    //
    // Never accept Role, Permission claims,
    // or ownership flags directly from a form.

    public static bool CanAccessSection(
        string? role,
        string? permission,
        bool isAuthenticated,
        bool hasPermissionClaim,
        bool isAssignedLecturer)
    {
        // Step 1: Authentication

        if (!isAuthenticated)
            return false;

        // Step 2: Actual permission claim

        if (!hasPermissionClaim)
            return false;

        // Step 3: Role permission matrix

        if (!GradeRolePermissionRules
                .CanHavePermission(role, permission))
        {
            return false;
        }

        // Step 4: Section-scoped permissions only

        if (permission is not (
            GradePermissions.View or
            GradePermissions.Enter or
            GradePermissions.Submit))
        {
            return false;
        }

        // Step 5: Admin access

        if (role == GradeRolePermissionRules.Admin)
        {
            return true;
        }

        // Step 6: Lecturer ownership

        if (role == GradeRolePermissionRules.Lecturer)
        {
            return isAssignedLecturer;
        }

        // Student access is checked per grade,
        // not for an entire CourseSection.

        return false;
    }

    // ==========================================
    // 2. APPROVAL ACCESS
    // ==========================================

    public static bool CanReviewGradeSheet(
        string? role,
        bool isAuthenticated,
        bool hasReviewPermissionClaim)
    {
        if (!isAuthenticated ||
            !hasReviewPermissionClaim)
        {
            return false;
        }

        return GradeRolePermissionRules
            .CanReview(role);
    }

    // ==========================================
    // 3. PUBLICATION ACCESS
    // ==========================================

    public static bool CanPublishGradeSheet(
        string? role,
        bool isAuthenticated,
        bool hasPublishPermissionClaim)
    {
        if (!isAuthenticated ||
            !hasPublishPermissionClaim)
        {
            return false;
        }

        return GradeRolePermissionRules
            .CanPublish(role);
    }

    // ==========================================
    // 4. STUDENT GRADE ACCESS
    // ==========================================

    public static bool CanViewStudentGrade(
        string? role,
        bool isAuthenticated,
        bool hasViewPermissionClaim,
        bool isOwnPublishedGrade)
    {
        if (!isAuthenticated ||
            !hasViewPermissionClaim ||
            !isOwnPublishedGrade)
        {
            return false;
        }

        return GradeRolePermissionRules
                   .CanHavePermission(
                       role,
                       GradePermissions.View)
               && role ==
                   GradeRolePermissionRules.Student;
    }
}
