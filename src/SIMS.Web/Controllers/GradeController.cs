
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Web.Controllers;

/// <summary>
/// Read-only MVC endpoints for internal grade management.
/// HTTP permission policies are the first defense;
/// IGradeService enforces role and ownership for each operation.
/// </summary>
public sealed class GradeController : Controller
{
    private readonly IGradeService _gradeService;

    public GradeController(IGradeService gradeService)
    {
        _gradeService = gradeService
            ?? throw new ArgumentNullException(nameof(gradeService));
    }

    // GET /Grade or /Grade/Index
    [HttpGet]
    [Authorize(Policy = GradePermissions.View)]
    public async Task<IActionResult> Index(
        CancellationToken cancellationToken)
    {
        try
        {
            var sheets = await _gradeService
                .GetAllSheetsAsync(cancellationToken);

            // The service filters out grade sheets that the current
            // lecturer is not assigned to; students are denied.
            return View(sheets);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    // GET /Grade/Details/1
    [HttpGet]
    [Authorize(Policy = GradePermissions.View)]
    public async Task<IActionResult> Details(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
            return BadRequest();

        try
        {
            // Do not fetch entries until the parent sheet is authorized.
            var sheet = await _gradeService
                .GetSheetByIdAsync(id, cancellationToken);

            if (sheet == null)
                return NotFound();

            // The service independently authorizes the entries query.
            var entries = await _gradeService
                .GetEntriesBySheetIdAsync(id, cancellationToken);

            ViewBag.Entries = entries;
            return View(sheet);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }
}
