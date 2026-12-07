using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Web.Models;
using SIMS.Web.Services;

namespace SIMS.Web.ViewComponents;

public sealed class NextTeachingClassViewComponent(
    LecturerProfileService profiles,
    ICourseSectionService sections,
    ICourseService courses,
    IClassScheduleReadRepository schedules) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var timetable = new LecturerTimetableReader(profiles, sections, courses, schedules);
        try
        {
            var schedule = await timetable.LoadAsync(HttpContext.RequestAborted);
            var campusNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));
            var next = schedule.Meetings
                .Select(meeting => new
                {
                    Meeting = meeting,
                    StartsAt = NextOccurrence(meeting, campusNow)
                })
                .OrderBy(item => item.StartsAt)
                .ThenBy(item => item.Meeting.SectionCode, StringComparer.Ordinal)
                .FirstOrDefault();

            return View(new NextTeachingClassViewModel(schedule.Lecturer is not null, next?.Meeting, next?.StartsAt));
        }
        catch (UnauthorizedAccessException)
        {
            return Content(string.Empty);
        }
    }

    private static DateTimeOffset NextOccurrence(MyTimetableMeetingRow meeting, DateTimeOffset campusNow)
    {
        var daysUntil = (meeting.DayOfWeek - (int)campusNow.DayOfWeek + 7) % 7;
        var date = DateOnly.FromDateTime(campusNow.DateTime).AddDays(daysUntil);
        var start = new DateTimeOffset(date.ToDateTime(meeting.StartTime), campusNow.Offset);
        return start < campusNow ? start.AddDays(7) : start;
    }
}
