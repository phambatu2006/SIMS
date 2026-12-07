
using System.ComponentModel.DataAnnotations;
using SIMS.Web.Models;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Contracts.Accounts;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;

namespace SIMS.Web.Controllers;

[Authorize(Policy = "users.manage")]
[Route("Account/{userId:int}/LinkStudent")]
public sealed class StudentAccountLinkController : Controller
{
    private readonly IUserAccountService _accountService;
    private readonly StudentAccountLinkService _linkService;

    public StudentAccountLinkController(
        IUserAccountService accountService,
        StudentAccountLinkService linkService)
    {
        _accountService = accountService;
        _linkService = linkService;
    }

    // GET /Account/5/LinkStudent
    [HttpGet("")]
    public async Task<IActionResult> Index(
        int userId,
        CancellationToken cancellationToken)
    {
        if (userId <= 0)
            return BadRequest();

        var account = await _accountService.GetByIdAsync(
            userId, cancellationToken);

        if (account == null)
            return NotFound();

        if (account.StudentId.HasValue ||
            account.LecturerId.HasValue)
        {
            TempData["ErrorMessage"] =
                "This account already has an academic profile.";

            return RedirectToAction(
                "Details", "Account",
                new { id = userId });
        }

        var model = await CreateViewModelAsync(
            userId,
            account.Username,
            0,
            cancellationToken);

        return View(model);
    }

    // POST /Account/5/LinkStudent
    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Link(
        int userId,
        [FromForm] LinkStudentProfileRequest request,
        CancellationToken cancellationToken)
    {
        if (userId <= 0 || request.UserId != userId)
            return BadRequest(
                "Account ID does not match.");

        var account = await _accountService.GetByIdAsync(
            userId, cancellationToken);

        if (account == null)
            return NotFound();

        if (ModelState.IsValid)
        {
            try
            {
                await _linkService.LinkAsync(
                    request,
                    cancellationToken);

                TempData["SuccessMessage"] =
                    "Student profile linked successfully.";

                return RedirectToAction(
                    "Details", "Account",
                    new { id = userId });
            }
            catch (ValidationException ex)
            {
                ModelState.AddModelError(
                    string.Empty, ex.Message);
            }
        }

        var model = await CreateViewModelAsync(
            userId,
            account.Username,
            request.StudentId,
            cancellationToken);

        return View("Index", model);
    }

    private async Task<StudentAccountLinkViewModel>
        CreateViewModelAsync(
            int userId,
            string username,
            int studentId,
            CancellationToken cancellationToken)
    {
        return new StudentAccountLinkViewModel
        {
            UserId = userId,
            Username = username,
            StudentId = studentId,
            AvailableStudents =
                await _linkService.GetAvailableStudentsAsync(
                    cancellationToken)
        };
    }
}
