
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SIMS.Web.Controllers;

[AllowAnonymous]
[Route("RateLimitExceeded")]
public sealed class RateLimitExceededController : Controller
{
    // ==========================================
    // 1. Show Rate Limit Exceeded Page
    // ==========================================

    [AcceptVerbs("GET", "POST")]
    public IActionResult Index()
    {
        // Preserve HTTP 429 status.
        Response.StatusCode =
            StatusCodes.Status429TooManyRequests;

        // Render the existing shared Razor View.
        return View(
            "~/Views/Shared/RateLimitExceeded.cshtml");
    }
}
