using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Contracts.RegistrationPeriods;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;

namespace SIMS.Web.ViewComponents;

public sealed class GradeWorkOverviewViewComponent(
    IGradeService grades,
    IGradeOwnershipRepository ownership,
    ICourseSectionService sections,
    IRegistrationPeriodService periods) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(GradeAuthorizationContext context, string role)
    {
        if (role is not (GradeRolePermissionRules.Lecturer or GradeRolePermissionRules.AcademicStaff)
            || !context.HasRole(role))
        {
            return Content(string.Empty);
        }

        bool Can(string permission) =>
            context.HasPermission(permission) && UserClaimsPrincipal.HasClaim("Permission", permission);

        var isStaff = role == GradeRolePermissionRules.AcademicStaff;
        var canViewGrades = Can(GradePermissions.View) && (!isStaff || Can(GradePermissions.Publish));
        var canEdit = !isStaff && Can(GradePermissions.Enter);
        var canSeePeriods = isStaff && Can(RegistrationPeriodPermissions.View);
        var canSeeSchedule = isStaff && Can(CourseSectionPermissions.View);
        var cancellationToken = HttpContext.RequestAborted;
        var visible = new List<GradeSheetDto>();
        var rows = new List<GradeWorkRow>();
        var activePeriods = Array.Empty<RegistrationPeriodDto>();
        var queueCount = 0;

        if (canViewGrades)
        {
            foreach (var sheet in await grades.GetAllSheetsAsync(cancellationToken))
            {
                // The Lecturer queue must stay limited to assigned sections even for a multi-role account.
                if (isStaff || await ownership.IsLecturerAssignedToGradeSheetAsync(
                    context.UserId, sheet.GradeSheetId, cancellationToken))
                {
                    visible.Add(sheet);
                }
            }

            var queue = isStaff
                ? visible.Where(sheet => sheet.Status == GradeSheetWorkflow.Approved)
                    .OrderBy(sheet => sheet.ApprovedAt ?? DateTime.MaxValue).ThenBy(sheet => sheet.GradeSheetId).ToArray()
                : visible.Where(sheet => GradeSheetWorkflow.CanEditScores(sheet.Status))
                    .OrderByDescending(sheet => sheet.Status == GradeSheetWorkflow.Returned).ThenBy(sheet => sheet.GradeSheetId).ToArray();
            queueCount = queue.Length;

            foreach (var sheet in queue.Take(5))
            {
                var section = await sections.GetByIdAsync(sheet.SectionId, cancellationToken);
                rows.Add(new GradeWorkRow(sheet.GradeSheetId, section?.SectionCode ?? $"Section #{sheet.SectionId}", sheet.Status));
            }
        }

        if (canSeePeriods)
        {
            var campusNow = DateTime.UtcNow.AddHours(7);
            activePeriods = (await periods.GetAllAsync(cancellationToken))
                .Where(period => string.Equals(period.Status, "Open", StringComparison.OrdinalIgnoreCase)
                    && period.StartAt <= campusNow && period.EndAt >= campusNow)
                .OrderBy(period => period.EndAt)
                .ThenBy(period => period.RegistrationPeriodId)
                .Take(4)
                .ToArray();
        }

        return View(new GradeWorkOverviewModel(
            isStaff, canViewGrades, canEdit, canSeePeriods, canSeeSchedule, queueCount, rows, activePeriods,
            visible.Count(sheet => sheet.Status == GradeSheetWorkflow.Draft),
            visible.Count(sheet => sheet.Status == GradeSheetWorkflow.Returned),
            visible.Count(sheet => sheet.Status == GradeSheetWorkflow.Submitted)));
    }
}

public sealed record GradeWorkRow(int GradeSheetId, string SectionCode, string Status);

public sealed record GradeWorkOverviewModel(
    bool IsStaff,
    bool CanViewGrades,
    bool CanEdit,
    bool CanSeePeriods,
    bool CanSeeSchedule,
    int QueueCount,
    IReadOnlyList<GradeWorkRow> Rows,
    IReadOnlyList<RegistrationPeriodDto> ActivePeriods,
    int DraftCount,
    int ReturnedCount,
    int SubmittedCount);
