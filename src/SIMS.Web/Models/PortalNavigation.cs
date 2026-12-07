using SIMS.Application.Authorization;

namespace SIMS.Web.Models;

public sealed class PortalNavigation(GradeAuthorizationContext? context, bool hasGradeViewClaim)
{
    public bool Student => CanViewGradesAs(GradeRolePermissionRules.Student);
    public bool Lecturer => context?.HasRole(GradeRolePermissionRules.Lecturer) == true;

    public bool GradeManagement =>
        CanViewGradesAs(GradeRolePermissionRules.Admin)
        || CanViewGradesAs(GradeRolePermissionRules.Lecturer)
        || CanViewGradesAs(GradeRolePermissionRules.AcademicApprover)
        || CanViewGradesAs(GradeRolePermissionRules.AcademicStaff);

    private bool CanViewGradesAs(string role) =>
        hasGradeViewClaim && context?.HasRoleAndPermission(role, GradePermissions.View) == true;
}
