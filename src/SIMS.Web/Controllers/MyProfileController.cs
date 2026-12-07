
using System;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Authorization;
using SIMS.Application.Services;

namespace SIMS.Web.Controllers;

[Authorize(Policy = GradePermissions.View)]
public sealed class MyProfileController : Controller
{
    private readonly StudentProfileService
        _studentProfileService;

    public MyProfileController(
        StudentProfileService studentProfileService)
    {
        _studentProfileService = studentProfileService
            ?? throw new ArgumentNullException(
                nameof(studentProfileService));
    }

    // ==========================================
    // GET /MyProfile
    // ==========================================

    [HttpGet]
    public async Task<IActionResult> Index(
        CancellationToken cancellationToken)
    {
        try
        {
            var profile = await _studentProfileService
                .GetMyProfileAsync(cancellationToken);

            // Account is authenticated but has
            // no linked student profile.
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
