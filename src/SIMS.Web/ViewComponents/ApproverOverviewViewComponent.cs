using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;

namespace SIMS.Web.ViewComponents;

public sealed class ApproverOverviewViewComponent(
    IGradeService grades,
    IGradeOwnershipRepository ownership,
    ICourseSectionService sections) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(GradeAuthorizationContext context)
    {
        if (!context.HasRoleAndPermission(GradeRolePermissionRules.AcademicApprover, GradePermissions.View)
            || !context.HasRoleAndPermission(GradeRolePermissionRules.AcademicApprover, GradePermissions.Review))
        {
            return Content(string.Empty);
        }

        var cancellationToken = HttpContext.RequestAborted;
        try
        {
            var sheets = await grades.GetAllSheetsAsync(cancellationToken);
            var submitted = sheets.Where(sheet => sheet.Status == GradeSheetWorkflow.Submitted)
                .OrderBy(sheet => sheet.SubmittedAt ?? DateTime.MaxValue)
                .ThenBy(sheet => sheet.GradeSheetId);
            var queue = new List<GradeSheetDto>();

            foreach (var sheet in submitted)
            {
                // View permission from a second role must not expand the approver's faculty queue.
                if (await ownership.IsAcademicApproverAssignedToGradeSheetFacultyAsync(
                    context.UserId, sheet.GradeSheetId, cancellationToken))
                {
                    queue.Add(sheet);
                }
            }

            var rows = new List<PendingGradeSheet>();
            foreach (var sheet in queue.Take(5))
            {
                var section = await sections.GetByIdAsync(sheet.SectionId, cancellationToken);
                rows.Add(new PendingGradeSheet(
                    sheet.GradeSheetId,
                    section?.SectionCode ?? $"Section #{sheet.SectionId}",
                    sheet.SubmittedAt));
            }

            return View(new ApproverOverviewModel(queue.Count, rows));
        }
        catch (UnauthorizedAccessException)
        {
            return Content(string.Empty);
        }
    }
}

public sealed record ApproverOverviewModel(int PendingCount, IReadOnlyList<PendingGradeSheet> Sheets);

public sealed record PendingGradeSheet(int GradeSheetId, string SectionCode, DateTime? SubmittedAt);
