using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Web.Controllers;

public sealed class AcademicReferenceController(
    IAdministrativeClassService classes,
    IRegistrationPeriodLookupService registrationLookups) : Controller
{
    [HttpGet]
    [Authorize(Policy = StudentPermissions.View)]
    public async Task<IActionResult> AdministrativeClasses(CancellationToken cancellationToken)
    {
        return View(await classes.GetDirectoryAsync(cancellationToken));
    }

    [HttpGet]
    [Authorize(Policy = RegistrationPeriodPermissions.View)]
    public async Task<IActionResult> Semesters(CancellationToken cancellationToken)
    {
        return View(await registrationLookups.GetSemestersAsync(cancellationToken));
    }
}
