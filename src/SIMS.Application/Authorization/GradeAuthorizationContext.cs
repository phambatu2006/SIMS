
using System;
using System.Collections.Generic;
using System.Linq;

namespace SIMS.Application.Authorization;

public sealed class GradeAuthorizationContext
{
    // ==========================================
    // 1. USER IDENTITY
    // ==========================================

    public int UserId { get; }

    public bool IsAuthenticated { get; }

    // ==========================================
    // 2. ACTIVE ROLES
    // ==========================================

    public IReadOnlyList<string> Roles { get; }

    // ==========================================
    // 3. EFFECTIVE PERMISSIONS
    // ==========================================

    public IReadOnlyList<string> Permissions { get; }

    // ==========================================
    // 4. CONSTRUCTOR
    // ==========================================

    // IMPORTANT:
    //
    // This class is a data snapshot only.
    //
    // The caller must obtain the UserId from
    // authenticated claims and retrieve roles
    // and permissions from trusted sources.
    //
    // Never construct this context directly
    // from untrusted HTTP form values.

    public GradeAuthorizationContext(
        int userId,
        bool isAuthenticated,
        IEnumerable<string>? roles,
        IEnumerable<string>? permissions)
    {
        UserId = userId;

        // Invalid identities must never
        // be considered authenticated.

        IsAuthenticated =
            isAuthenticated && userId > 0;

        // Normalize role names.

        Roles = Array.AsReadOnly(
            (roles ?? Array.Empty<string>())
                .Where(x =>
                    !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToArray());

        // Normalize permission codes.

        Permissions = Array.AsReadOnly(
            (permissions ?? Array.Empty<string>())
                .Where(x =>
                    !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToArray());
    }

    // ==========================================
    // 5. CHECK AUTHENTICATION
    // ==========================================

    public bool HasValidIdentity()
    {
        return IsAuthenticated &&
            UserId > 0;
    }

    // ==========================================
    // 6. CHECK ACTIVE ROLE
    // ==========================================

    public bool HasRole(string? role)
    {
        if (!HasValidIdentity())
            return false;

        if (string.IsNullOrWhiteSpace(role))
            return false;

        return Roles.Contains(
            role,
            StringComparer.Ordinal);
    }

    // ==========================================
    // 7. CHECK PERMISSION
    // ==========================================

    public bool HasPermission(string? permission)
    {
        if (!HasValidIdentity())
            return false;

        if (string.IsNullOrWhiteSpace(permission))
            return false;

        return Permissions.Contains(
            permission,
            StringComparer.Ordinal);
    }

    // ==========================================
    // 8. CHECK ROLE AND PERMISSION
    // ==========================================

    public bool HasRoleAndPermission(
        string? role,
        string? permission)
    {
        return HasRole(role) &&
            HasPermission(permission) &&
            GradeRolePermissionRules
                .CanHavePermission(
                    role,
                    permission);
    }

    // ==========================================
    // 9. CHECK APPROVAL PERMISSION
    // ==========================================

    public bool CanReview()
    {
        return HasRoleAndPermission(
            GradeRolePermissionRules.Admin,
            GradePermissions.Review);
    }

    // ==========================================
    // 10. CHECK PUBLISH PERMISSION
    // ==========================================

    public bool CanPublish()
    {
        return HasRoleAndPermission(
                   GradeRolePermissionRules.Admin,
                   GradePermissions.Publish)
               ||
               HasRoleAndPermission(
                   GradeRolePermissionRules.AcademicStaff,
                   GradePermissions.Publish);
    }

    // ==========================================
    // 11. CHECK GRADE ENTRY PERMISSION
    // ==========================================

    // This only checks role and permission.
    // Lecturer ownership must be checked
    // separately before authorizing a section.

    public bool CanEnterGrades()
    {
        return HasRoleAndPermission(
                   GradeRolePermissionRules.Admin,
                   GradePermissions.Enter)
               ||
               HasRoleAndPermission(
                   GradeRolePermissionRules.Lecturer,
                   GradePermissions.Enter);
    }

    // ==========================================
    // 12. CHECK SUBMISSION PERMISSION
    // ==========================================

    // This only checks role and permission.
    // Lecturer ownership must be checked
    // separately before submission.

    public bool CanSubmit()
    {
        return HasRoleAndPermission(
                   GradeRolePermissionRules.Admin,
                   GradePermissions.Submit)
               ||
               HasRoleAndPermission(
                   GradeRolePermissionRules.Lecturer,
                   GradePermissions.Submit);
    }
}
