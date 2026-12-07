using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Reporting;
using SIMS.Web.Reporting;

namespace SIMS.Web.Controllers;

[Authorize(Policy = StudentPermissions.View)]
[Authorize(Policy = GradePermissions.View)]
[Route("Admin/Reports")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class AcademicReportsController(
    IAcademicReportQuery reports,
    IGradeAuthorizationContextProvider authorizationContext) : Controller
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var access = await authorizationContext.GetCurrentAsync(context.HttpContext.RequestAborted);
        if (!access.HasRole(GradeRolePermissionRules.Admin)
            || !access.HasPermission(StudentPermissions.View)
            || !access.HasPermission(GradePermissions.View))
        {
            context.Result = Forbid();
            return;
        }

        ViewData["GradeAuthorizationContext"] = access;
        await next();
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await reports.GetAsync(cancellationToken));

    [HttpGet("pdf")]
    public async Task<IActionResult> Pdf(CancellationToken cancellationToken) =>
        File(AcademicReportPdf.Write(await reports.GetAsync(cancellationToken)), "application/pdf", "SIMS-Academic-Report.pdf");

    [HttpGet("excel")]
    public async Task<IActionResult> Excel(CancellationToken cancellationToken) =>
        File(AcademicReportExcel.Write(await reports.GetAsync(cancellationToken)),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "SIMS-Academic-Report.xlsx");
}
