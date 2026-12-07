
using System;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Services;

namespace SIMS.Web.Controllers;

[Authorize]
public sealed class MyLecturerProfileController : Controller
{
    private readonly LecturerProfileService
        _lecturerProfileService;

    public MyLecturerProfileController(
        LecturerProfileService lecturerProfileService)
    {
        _lecturerProfileService =
            lecturerProfileService
            ?? throw new ArgumentNullException(
                nameof(lecturerProfileService));
    }

    // GET /MyLecturerProfile
    [HttpGet]
    public async Task<IActionResult> Index(
        CancellationToken cancellationToken)
    {
        try
        {
            var profile = await _lecturerProfileService
                .GetMyProfileAsync(cancellationToken);

            if (profile == null)
            {
                return View("NotLinked");
            }

            return View(profile);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }
}
