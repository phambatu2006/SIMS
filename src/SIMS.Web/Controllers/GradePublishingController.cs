
using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;

namespace SIMS.Web.Controllers;

/// <summary>
/// MVC endpoints for publishing approved grades.
/// </summary>
[Route("Grade/Publish")]
[Authorize(Policy = GradePermissions.Publish)]
public sealed class GradePublishingController : Controller
{
    private readonly IGradeService _gradeService;
    private readonly GradePublishingService
        _publishingService;

    public GradePublishingController(
        IGradeService gradeService,
        GradePublishingService publishingService)
    {
        _gradeService = gradeService
            ?? throw new ArgumentNullException(
                nameof(gradeService));

        _publishingService = publishingService
            ?? throw new ArgumentNullException(
                nameof(publishingService));
    }

    // ==========================================
    // GET /Grade/Publish/Confirm/1
    // ==========================================

    [HttpGet("Confirm/{id:int}")]
    public async Task<IActionResult> Confirm(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest();
        }

        try
        {
            var sheet = await _gradeService
                .GetSheetByIdAsync(
                    id,
                    cancellationToken);

            if (sheet == null)
            {
                return NotFound();
            }

            if (sheet.Status !=
                GradeSheetWorkflow.Approved)
            {
                return BadRequest(
                    "Only approved grade sheets " +
                    "can be published.");
            }

            return View(sheet);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    // ==========================================
    // POST /Grade/Publish
    // ==========================================

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(
        [FromForm] int gradeSheetId,
        [FromForm] byte[] rowVersion,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        if (gradeSheetId <= 0 ||
            rowVersion == null ||
            rowVersion.Length != 8)
        {
            return BadRequest(
                "Invalid publishing request.");
        }

        try
        {
            var published = await _publishingService
                .PublishAsync(
                    gradeSheetId,
                    rowVersion,
                    cancellationToken);

            if (!published)
            {
                return NotFound();
            }

            TempData["SuccessMessage"] =
                "Grade sheet published successfully.";

            return RedirectToAction(
                "Details",
                "Grade",
                new { id = gradeSheetId });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (ValidationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(
                "The grade sheet was changed " +
                "by another user. Reload and try again.");
        }
    }
}
