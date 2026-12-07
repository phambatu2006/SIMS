using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Web.Localization;

namespace SIMS.Web.Controllers;

[AllowAnonymous]
public sealed class PreferencesController : Controller
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Set(string? language, string? theme, string? returnUrl)
    {
        if (language is "en-US" or "vi-VN")
        {
            // Keep the established request culture for numeric and date form binding.
            var culture = new RequestCulture("en-US", language);
            Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(culture),
                UiText.PreferenceCookie(HttpContext));
        }

        if (theme is "light" or "dark")
            Response.Cookies.Append("SIMS.Theme", theme, UiText.PreferenceCookie(HttpContext));

        if (Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl!);

        return RedirectToAction("Index", "Home");
    }
}
