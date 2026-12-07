
using System;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Web.Security;

namespace SIMS.Web.Controllers;

/// <summary>
/// HTTP endpoint for submitting a grade sheet.
///
/// Authentication and permission are enforced
/// at HTTP level.
///
/// Role, ownership, workflow, concurrency
/// and transaction rules remain enforced
/// by the existing services.
/// </summary>
[Route("Grade")]
public sealed class GradeSubmissionController : Controller
{
    private readonly GradeAuthorizedWriteService
        _authorizedWriteService;

    public GradeSubmissionController(
        GradeAuthorizedWriteService authorizedWriteService)
    {
        _authorizedWriteService =
            authorizedWriteService
            ?? throw new ArgumentNullException(
                nameof(authorizedWriteService));
    }

    // ==========================================
    // POST /Grade/Submit
    // ==========================================

    [HttpPost("Submit")]
    [Authorize(Policy = GradePermissions.Submit)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(
        [FromForm] ChangeGradeSheetStatusRequest request,
        CancellationToken cancellationToken)
    {
        // A. VALIDATE REQUEST

        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        if (request.GradeSheetId <= 0 ||
            request.RowVersion == null ||
            request.RowVersion.Length != 8)
        {
            return BadRequest(
                "Invalid grade sheet or row version.");
        }

        // This endpoint is ONLY for submission.
        // Do not allow a client to use it to
        // change the sheet into another status.

        if (!string.Equals(
                request.Status,
                "Submitted",
                StringComparison.Ordinal))
        {
            return BadRequest(
                "Only submission is allowed.");
        }

        // B. AUTHORIZED WRITE

        try
        {
            var success =
                await _authorizedWriteService
                    .ChangeSheetStatusAsync(
                        request,
                        cancellationToken);

            if (!success)
            {
                return BadRequest(
                    "Grade sheet could not be submitted. " +
                    "Check its current status, " +
                    "readiness and concurrency version.");
            }

            // C. REDIRECT AFTER SUCCESS

            TempData["SuccessMessage"] =
                "Grade sheet submitted successfully.";

            return RedirectToAction(
                "Details",
                "Grade",
                new
                {
                    id = request.GradeSheetId
                });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }
}
