using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Web.Services;

namespace SIMS.Web.Controllers;

// Only the signed-in student's enrollments can be used to build this timetable.
[Authorize(Policy = GradePermissions.View)]
public sealed class MyTimetableController : Controller
{
    private readonly StudentTimetableReader _timetable;

    public MyTimetableController(
        StudentProfileService profiles,
        IEnrollmentService enrollments,
        ICourseSectionService sections,
        ICourseService courses,
        IClassScheduleReadRepository schedules)
    {
        _timetable = new StudentTimetableReader(
            profiles ?? throw new ArgumentNullException(nameof(profiles)),
            enrollments ?? throw new ArgumentNullException(nameof(enrollments)),
            sections ?? throw new ArgumentNullException(nameof(sections)),
            courses ?? throw new ArgumentNullException(nameof(courses)),
            schedules ?? throw new ArgumentNullException(nameof(schedules)));
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        try
        {
            return View(await _timetable.LoadAsync(cancellationToken));
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }
}
