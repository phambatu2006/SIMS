using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Web.Models;

namespace SIMS.Web.Services;

internal sealed class LecturerTimetableReader(
    LecturerProfileService profiles,
    ICourseSectionService sections,
    ICourseService courses,
    IClassScheduleReadRepository schedules)
{
    public async Task<TeachingScheduleViewModel> LoadAsync(CancellationToken cancellationToken)
    {
        var lecturer = await profiles.GetMyProfileAsync(cancellationToken);
        if (lecturer is null)
        {
            return new TeachingScheduleViewModel(null, 0, []);
        }

        var assignedSections = await sections.SearchAsync(
            keyword: null, courseId: null, semesterId: null, lecturerId: lecturer.LecturerId, status: null, cancellationToken: cancellationToken);
        var sectionLookup = assignedSections
            .Where(section => section.LecturerId == lecturer.LecturerId
                && !string.Equals(section.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(section => section.SectionId);

        if (sectionLookup.Count == 0)
        {
            return new TeachingScheduleViewModel(lecturer, 0, []);
        }

        var meetings = await schedules.GetBySectionIdsAsync(sectionLookup.Keys.ToArray(), cancellationToken);
        var courseLookup = (await courses.GetAllAsync(cancellationToken)).ToDictionary(course => course.CourseId);
        var rows = meetings
            .Where(meeting => sectionLookup.ContainsKey(meeting.SectionId)
                && meeting.DayOfWeek <= 6 && meeting.EndTime > meeting.StartTime)
            .Select(meeting =>
            {
                var section = sectionLookup[meeting.SectionId];
                courseLookup.TryGetValue(section.CourseId, out var course);
                return new MyTimetableMeetingRow
                {
                    SectionId = section.SectionId,
                    SectionCode = section.SectionCode,
                    CourseCode = course?.CourseCode ?? string.Empty,
                    CourseName = course?.CourseName ?? "Course",
                    DayOfWeek = meeting.DayOfWeek,
                    StartTime = meeting.StartTime,
                    EndTime = meeting.EndTime,
                    Room = meeting.Room
                };
            })
            .OrderBy(row => row.DayOfWeek == 0 ? 7 : row.DayOfWeek)
            .ThenBy(row => row.StartTime)
            .ThenBy(row => row.SectionCode, StringComparer.Ordinal)
            .ToArray();

        return new TeachingScheduleViewModel(lecturer, sectionLookup.Count, rows);
    }
}

