
using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Web.Security;

namespace SIMS.Web.Controllers;

/// <summary>
/// MVC workflow for entering and updating
/// scores of existing GradeEntry records.
/// </summary>
[Route("GradeScore")]
[Authorize(Policy = GradePermissions.Enter)]
public sealed class GradeScoreController : Controller
{
    private readonly IGradeService _gradeService;

    private readonly GradeAuthorizedWriteService
        _authorizedWriteService;

    private readonly IGradeAuthorizationContextProvider
        _contextProvider;

    private readonly GradeOperationAuthorizationService
        _authorizationService;

    public GradeScoreController(
        IGradeService gradeService,
        GradeAuthorizedWriteService authorizedWriteService,
        IGradeAuthorizationContextProvider contextProvider,
        GradeOperationAuthorizationService authorizationService)
    {
        _gradeService = gradeService
            ?? throw new ArgumentNullException(
                nameof(gradeService));

        _authorizedWriteService = authorizedWriteService
            ?? throw new ArgumentNullException(
                nameof(authorizedWriteService));

        _contextProvider = contextProvider
            ?? throw new ArgumentNullException(
                nameof(contextProvider));

        _authorizationService = authorizationService
            ?? throw new ArgumentNullException(
                nameof(authorizationService));
    }

    // ==========================================
    // GET /GradeScore/Sheet/1
    // ==========================================

    [HttpGet("Sheet/{gradeSheetId:int}")]
    public async Task<IActionResult> Index(
        int gradeSheetId,
        CancellationToken cancellationToken)
    {
        if (gradeSheetId <= 0)
            return BadRequest();

        try
        {
            var sheet = await _gradeService
                .GetSheetByIdAsync(
                    gradeSheetId,
                    cancellationToken);

            if (sheet == null)
                return NotFound();

            if (!await CanEnterAsync(
                    gradeSheetId,
                    cancellationToken))
            {
                return Forbid();
            }

            if (!GradeSheetWorkflow.CanEditScores(
                    sheet.Status))
            {
                return BadRequest(
                    "Scores cannot be edited in the " +
                    "current grade sheet status.");
            }

            var entries = await _gradeService
                .GetEntriesBySheetIdAsync(
                    gradeSheetId,
                    cancellationToken);

            ViewBag.GradeSheetId = gradeSheetId;
            ViewBag.Status = sheet.Status;

            return View(entries);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    // ==========================================
    // GET /GradeScore/Edit/1
    // ==========================================

    [HttpGet("Edit/{id:long}")]
    public async Task<IActionResult> Edit(
        long id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
            return BadRequest();

        try
        {
            var entry = await _gradeService
                .GetEntryByIdAsync(
                    id,
                    cancellationToken);

            if (entry == null)
                return NotFound();

            if (!await CanEnterAsync(
                    entry.GradeSheetId,
                    cancellationToken))
            {
                return Forbid();
            }

            var sheet = await _gradeService
                .GetSheetByIdAsync(
                    entry.GradeSheetId,
                    cancellationToken);

            if (sheet == null)
                return NotFound();

            if (!GradeSheetWorkflow.CanEditScores(
                    sheet.Status))
            {
                return BadRequest(
                    "Scores can only be edited when " +
                    "the grade sheet is Draft or Returned.");
            }

            // The snapshot must reflect the
            // actual data displayed to the user.

            var request =
                new UpdateGradeEntryScoreRequest
                {
                    GradeEntryId = entry.GradeEntryId,
                    Score = entry.Score,
                    Reason = string.Empty,
                    ExpectedScore = entry.Score,
                    ExpectedUpdatedAt = entry.UpdatedAt,
                    HasExpectedSnapshot = true
                };

            ViewData["GradeEntry"] = entry;
            return View(request);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    // ==========================================
    // POST /GradeScore/Edit/1
    // ==========================================

    [HttpPost("Edit/{id:long}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        long id,
        [FromForm] UpdateGradeEntryScoreRequest request,
        CancellationToken cancellationToken)
    {
        if (request == null ||
            id <= 0 ||
            request.GradeEntryId != id)
        {
            return BadRequest(
                "Invalid grade entry identifier.");
        }

        if (!ModelState.IsValid)
        {
            return await RedisplayEditAsync(request, cancellationToken);
        }

        // The existing request contract requires
        // a valid score, reason and snapshot.
        //
        // GradeAuthorizedWriteService derives
        // the actor from the HTTP identity and
        // verifies permission and ownership.
        //
        // GradeService rechecks the score,
        // concurrency snapshot, sheet workflow
        // and authorization inside its transaction.

        try
        {
            var updated = await _authorizedWriteService
                .UpdateScoreAsync(
                    request,
                    cancellationToken);

            if (!updated)
            {
                return NotFound(
                    "Grade entry was not found.");
            }

            var entry = await _gradeService
                .GetEntryByIdAsync(
                    id,
                    cancellationToken);

            if (entry == null)
                return NotFound();

            TempData["SuccessMessage"] =
                "Grade score saved successfully.";

            return RedirectToAction(
                nameof(Index),
                new
                {
                    gradeSheetId = entry.GradeSheetId
                });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            return await RedisplayEditAsync(request, cancellationToken);
        }
    }

    private async Task<IActionResult> RedisplayEditAsync(
        UpdateGradeEntryScoreRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var entry = await _gradeService.GetEntryByIdAsync(request.GradeEntryId, cancellationToken);
            if (entry is not null)
            {
                if (!await CanEnterAsync(entry.GradeSheetId, cancellationToken))
                    return Forbid();

                ViewData["GradeEntry"] = entry;
            }

            return View("Edit", request);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    // ==========================================
    // CHECK LECTURER / ADMIN ACCESS
    // ==========================================

    private async Task<bool> CanEnterAsync(
        int gradeSheetId,
        CancellationToken cancellationToken)
    {
        var context = await _contextProvider
            .GetCurrentAsync(cancellationToken);

        return context != null
            && await _authorizationService
                .CanEnterGradeSheetAsync(
                    context,
                    gradeSheetId,
                    cancellationToken);
    }
}
