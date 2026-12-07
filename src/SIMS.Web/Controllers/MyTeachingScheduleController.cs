using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Web.Services;

namespace SIMS.Web.Controllers;

[Authorize]
public sealed class MyTeachingScheduleController(
    LecturerProfileService profiles,
    ICourseSectionService sections,
    ICourseService courses,
    IClassScheduleReadRepository schedules) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var timetable = new LecturerTimetableReader(profiles, sections, courses, schedules);
        try
        {
            return View(await timetable.LoadAsync(cancellationToken));
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }
}
