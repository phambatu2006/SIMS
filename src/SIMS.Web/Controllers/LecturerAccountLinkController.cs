
using System.ComponentModel.DataAnnotations;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Contracts.Accounts;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Web.Models;

namespace SIMS.Web.Controllers;

[Authorize(Policy = "users.manage")]
[Route("Account/{userId:int}/LinkLecturer")]
public sealed class LecturerAccountLinkController : Controller
{
    private readonly IUserAccountService _accountService;
    private readonly LecturerAccountLinkService _linkService;

    public LecturerAccountLinkController(
        IUserAccountService accountService,
        LecturerAccountLinkService linkService)
    {
        _accountService = accountService;
        _linkService = linkService;
    }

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
            account.UserId,
            account.Username,
            0,
            cancellationToken);

        return View(model);
    }

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Link(
        int userId,
        [FromForm] LinkLecturerProfileRequest request,
        CancellationToken cancellationToken)
    {
        if (userId <= 0 || userId != request.UserId)
        {
            return BadRequest(
                "Account ID does not match.");
        }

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
                    "Lecturer profile linked successfully.";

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
            request.LecturerId,
            cancellationToken);

        return View("Index", model);
    }

    private async Task<LecturerAccountLinkViewModel>
        CreateViewModelAsync(
            int userId,
            string username,
            int lecturerId,
            CancellationToken cancellationToken)
    {
        return new LecturerAccountLinkViewModel
        {
            UserId = userId,
            Username = username,
            LecturerId = lecturerId,
            AvailableLecturers =
                await _linkService.GetAvailableLecturersAsync(
                    cancellationToken)
        };
    }
}
