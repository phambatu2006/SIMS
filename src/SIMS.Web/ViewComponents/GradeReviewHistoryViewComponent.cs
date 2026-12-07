using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Web.ViewComponents;

public sealed class GradeReviewHistoryViewComponent(
    IGradeAuthorizationContextProvider authorization,
    IGradeOwnershipRepository ownership,
    IGradeApprovalRecordRepository approvals) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(int gradeSheetId)
    {
        if (gradeSheetId <= 0 || !UserClaimsPrincipal.HasClaim("Permission", GradePermissions.Review))
        {
            return Content(string.Empty);
        }

        var cancellationToken = HttpContext.RequestAborted;
        var context = await authorization.GetCurrentAsync(cancellationToken);
        if (!context.HasRoleAndPermission(GradeRolePermissionRules.AcademicApprover, GradePermissions.View)
            || !context.HasRoleAndPermission(GradeRolePermissionRules.AcademicApprover, GradePermissions.Review)
            || !await ownership.IsAcademicApproverAssignedToGradeSheetFacultyAsync(
                context.UserId, gradeSheetId, cancellationToken))
        {
            return Content(string.Empty);
        }

        return View(await approvals.GetByGradeSheetIdAsync(gradeSheetId, cancellationToken));
    }
}
