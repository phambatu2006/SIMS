using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Authorization;
using SIMS.Application.Services;

namespace SIMS.Web.Controllers;

/// <summary>Dedicated creation endpoint: does not change existing GradeController.</summary>
[Authorize(Policy = CoursePermissions.Manage)]
public sealed class GradeSheetCreationController : Controller
{
    private readonly GradeSheetCreationService _service;

    public GradeSheetCreationController(GradeSheetCreationService service)
        => _service = service ?? throw new ArgumentNullException(nameof(service));

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        try
        {
            return View(await _service.GetCandidatesAsync(cancellationToken));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int sectionId, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.CreateAsync(sectionId, cancellationToken);
            TempData["SuccessMessage"] =
                $"Draft Grade Sheet #{result.GradeSheetId} created with {result.CreatedEntryCount} blank entries.";
            // Deliberately redirect back to the list; access to Grade Details
            // requires an independent grades.view permission.
            return RedirectToAction(nameof(Index));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View("Index", await _service.GetCandidatesAsync(cancellationToken));
        }
    }
}
