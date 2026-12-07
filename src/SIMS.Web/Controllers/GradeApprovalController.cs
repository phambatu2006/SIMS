
using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Services;
using SIMS.Web.Security;

namespace SIMS.Web.Controllers;

/// <summary>
/// Handles grade sheet approval and return decisions.
///
/// HTTP: requires grades.review.
/// Application: validates Admin role and permission.
/// GradeService: validates workflow, RowVersion
/// and persists the decision transactionally.
/// </summary>
[Route("Grade")]
public sealed class GradeApprovalController : Controller
{
    private readonly GradeAuthorizedWriteService
        _authorizedWriteService;

    public GradeApprovalController(
        GradeAuthorizedWriteService authorizedWriteService)
    {
        _authorizedWriteService =
            authorizedWriteService
            ?? throw new ArgumentNullException(
                nameof(authorizedWriteService));
    }

    // ==========================================
    // POST /Grade/Review
    // ==========================================

    [HttpPost("Review")]
    [Authorize(Policy = GradePermissions.Review)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decide(
        [FromForm] GradeApprovalDecisionRequest request,
        CancellationToken cancellationToken)
    {
        // 1. Validate form input.

        if (request == null)
        {
            return BadRequest("Request is required.");
        }

        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        if (request.GradeSheetId <= 0 ||
            request.RowVersion == null ||
            request.RowVersion.Length != 8)
        {
            return BadRequest(
                "Invalid GradeSheetId or RowVersion.");
        }

        // 2. Accept ONLY approval decisions.

        var isApproved = string.Equals(
            request.Decision,
            GradeSheetWorkflow.Approved,
            StringComparison.Ordinal);

        var isReturned = string.Equals(
            request.Decision,
            GradeSheetWorkflow.Returned,
            StringComparison.Ordinal);

        if (!isApproved && !isReturned)
        {
            return BadRequest(
                "Only Approved or Returned decisions are allowed.");
        }

        // 3. Returning a grade sheet requires a reason.

        if (isReturned &&
            string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(
                "A reason is required when returning a grade sheet.");
        }

        // 4. Delegate to existing authorized workflow.
        // No actor UserId is accepted from the form.

        try
        {
            var success =
                await _authorizedWriteService
                    .DecideApprovalAsync(
                        request,
                        cancellationToken);

            if (!success)
            {
                return NotFound(
                    "Grade sheet was not found " +
                    "or could not be processed.");
            }

            TempData["SuccessMessage"] =
                isApproved
                    ? "Grade sheet approved successfully."
                    : "Grade sheet returned for correction.";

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
        catch (ValidationException ex)
        {
            // Includes invalid state transitions
            // and stale RowVersion validation.

            return BadRequest(ex.Message);
        }
    }
}
