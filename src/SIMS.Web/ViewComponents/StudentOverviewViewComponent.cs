using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Web.Models;
using SIMS.Web.Services;

namespace SIMS.Web.ViewComponents;

public sealed class StudentOverviewViewComponent(
    StudentProfileService profiles,
    IEnrollmentService enrollments,
    ICourseSectionService sections,
    ICourseService courses,
    IClassScheduleReadRepository schedules,
    StudentPublishedGradeService publishedGrades) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var cancellationToken = HttpContext.RequestAborted;
        var timetable = new StudentTimetableReader(profiles, enrollments, sections, courses, schedules);

        try
        {
            var schedule = await timetable.LoadAsync(cancellationToken);
            if (!schedule.IsLinked)
            {
                return View(new StudentOverviewModel(schedule, [], 0, null));
            }

            var grades = await publishedGrades.GetMyGradesAsync(cancellationToken);
            var latestGrade = grades.OrderByDescending(grade => grade.PublishedAt)
                .ThenByDescending(grade => grade.GradeEntryId)
                .FirstOrDefault();

            // Stored class times use campus local time (Vietnam, UTC+07:00).
            var campusNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime;
            var upcoming = schedule.Meetings
                .Select(meeting => NextMeeting(meeting, campusNow))
                .OrderBy(meeting => meeting.StartsAt)
                .ThenBy(meeting => meeting.Class.SectionCode, StringComparer.Ordinal)
                .Take(4)
                .ToArray();

            return View(new StudentOverviewModel(
                schedule, upcoming, grades.Select(grade => grade.GradeSheetId).Distinct().Count(), latestGrade));
        }
        catch (UnauthorizedAccessException)
        {
            return Content(string.Empty);
        }
    }

    private static UpcomingMeeting NextMeeting(MyTimetableMeetingRow meeting, DateTime campusNow)
    {
        var daysUntil = (meeting.DayOfWeek - (int)campusNow.DayOfWeek + 7) % 7;
        var start = campusNow.Date.AddDays(daysUntil).Add(meeting.StartTime.ToTimeSpan());
        if (start < campusNow)
        {
            start = start.AddDays(7);
        }

        return new UpcomingMeeting(meeting, start);
    }
}

public sealed record StudentOverviewModel(
    MyTimetableViewModel Timetable,
    IReadOnlyList<UpcomingMeeting> Upcoming,
    int PublishedSheetCount,
    StudentPublishedGradeDto? LatestGrade);

public sealed record UpcomingMeeting(MyTimetableMeetingRow Class, DateTime StartsAt);
