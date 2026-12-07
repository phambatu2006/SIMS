
using System;
using System.Collections.Generic;

namespace SIMS.Application.Authorization;

public static class GradeRolePermissionRules
{
    // ==========================================
    // 1. ROLE CONSTANTS
    // ==========================================

    // Updated to match the actual SIMSDB role.
    // Database RoleName = Administrator

    public const string Admin = "Administrator";

    public const string Lecturer = "Lecturer";

    public const string Student = "Student";

    // Can review only after a separate Faculty Scope check.
    public const string AcademicApprover = "AcademicApprover";

    // Academic staff may view and publish with effective RBAC permissions.
    public const string AcademicStaff = "AcademicStaff";

    // ==========================================
    // 2. VALIDATE ROLE
    // ==========================================

    public static bool IsValidRole(string? role)
    {
        return role is Admin or Lecturer or Student or AcademicApprover or AcademicStaff;
    }

    // ==========================================
    // 3. CHECK ROLE PERMISSION
    // ==========================================

    // This is only the role-permission matrix.
    //
    // It does NOT replace:
    // - Authentication
    // - Permission claims
    // - Lecturer ownership checks
    // - Student identity checks

    public static bool CanHavePermission(
        string? role,
        string? permission)
    {
        if (!IsValidRole(role))
            return false;

        if (string.IsNullOrWhiteSpace(permission))
            return false;

        if (!GradePermissions.All.Contains(permission))
            return false;

        // Administrator can perform
        // grade-management operations
        // when the corresponding permission
        // is actually granted to the user.

        if (role == Admin)
        {
            return true;
        }

        // Lecturer can view, enter and submit,
        // but only within assigned sections.

        if (role == Lecturer)
        {
            return permission is
                GradePermissions.View or
                GradePermissions.Enter or
                GradePermissions.Submit;
        }

        // AcademicApprover may view/review only within assigned Faculty.
        // This matrix does not grant access without a DB scope check.
        if (role == AcademicApprover)
        {
            return permission is
                GradePermissions.View or
                GradePermissions.Review;
        }

        // AcademicStaff may read grade sheets and publish approved ones.
        // No grade entry, submit or approval permission by default.
        if (role == AcademicStaff)
        {
            return permission is
                GradePermissions.View or
                GradePermissions.Publish;
        }

        // Student has no grade-write permission.
        // Viewing must be restricted to
        // the student's own published grades.

        if (role == Student)
        {
            return permission ==
                GradePermissions.View;
        }

        return false;
    }

    // ==========================================
    // 4. REVIEW PERMISSION
    // ==========================================

    public static bool CanReview(string? role)
    {
        return CanHavePermission(
            role,
            GradePermissions.Review);
    }

    // ==========================================
    // 5. PUBLISH PERMISSION
    // ==========================================

    public static bool CanPublish(string? role)
    {
        return CanHavePermission(
            role,
            GradePermissions.Publish);
    }

    // ==========================================
    // 6. ENTER GRADE PERMISSION
    // ==========================================

    public static bool CanEnterGrades(string? role)
    {
        return CanHavePermission(
            role,
            GradePermissions.Enter);
    }

    // ==========================================
    // 7. SUBMIT PERMISSION
    // ==========================================

    public static bool CanSubmit(string? role)
    {
        return CanHavePermission(
            role,
            GradePermissions.Submit);
    }
}
