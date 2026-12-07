
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Authorization;
using SIMS.Application.Services;

namespace SIMS.Web.Controllers;

[Authorize(Policy = GradePermissions.View)]
public sealed class MyGradesController : Controller
{
    private readonly StudentPublishedGradeService _gradeService;

    public MyGradesController(
        StudentPublishedGradeService gradeService)
    {
        _gradeService = gradeService
            ?? throw new ArgumentNullException(nameof(gradeService));
    }

    // GET /MyGrades
    [HttpGet]
    public async Task<IActionResult> Index(
        CancellationToken cancellationToken)
    {
        try
        {
            var grades = await _gradeService
                .GetMyGradesAsync(cancellationToken);

            return View(grades);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }
}
