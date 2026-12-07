using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Web.ViewComponents;

public sealed class AdminOverviewViewComponent(
    IStudentService students,
    ILecturerService lecturers,
    ICourseSectionService sections) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(GradeAuthorizationContext context)
    {
        if (!context.HasRole(GradeRolePermissionRules.Admin))
        {
            return Content(string.Empty);
        }

        bool Can(string permission) =>
            context.HasPermission(permission) && UserClaimsPrincipal.HasClaim("Permission", permission);

        var cancellationToken = HttpContext.RequestAborted;
        var metrics = new List<OverviewMetric>();

        if (Can(StudentPermissions.View))
        {
            metrics.Add(new("Students", (await students.GetAllAsync(cancellationToken)).Count, "Student"));
        }

        if (Can(LecturerPermissions.View))
        {
            metrics.Add(new("Lecturers", (await lecturers.GetAllAsync(cancellationToken)).Count, "Lecturer"));
        }

        if (Can(CourseSectionPermissions.View))
        {
            metrics.Add(new("Course sections", (await sections.GetAllAsync(cancellationToken)).Count, "CourseSection"));
        }

        return View(new AdminOverviewModel(metrics, Can("users.manage")));
    }
}

public sealed record OverviewMetric(string Label, int Count, string Controller);
public sealed record AdminOverviewModel(IReadOnlyList<OverviewMetric> Metrics, bool CanManageAccounts);
