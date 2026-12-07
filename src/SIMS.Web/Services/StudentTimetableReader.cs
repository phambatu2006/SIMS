using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Web.Models;

namespace SIMS.Web.Services;

internal sealed class StudentTimetableReader(
    StudentProfileService profiles,
    IEnrollmentService enrollments,
    ICourseSectionService sections,
    ICourseService courses,
    IClassScheduleReadRepository schedules)
{
    public async Task<MyTimetableViewModel> LoadAsync(CancellationToken cancellationToken)
    {
        var student = await profiles.GetMyProfileAsync(cancellationToken);
        if (student == null)
            return new MyTimetableViewModel { IsLinked = false };

        // StudentId is always resolved server-side, never read from a query/form.
        var registrations = await enrollments.SearchAsync(
            student.StudentId, null, null, cancellationToken);
        var sectionIds = registrations
            .Where(x => string.Equals(x.RegistrationStatus, "Registered", StringComparison.OrdinalIgnoreCase))
            .Select(x => x.SectionId).Distinct().ToArray();

        var model = new MyTimetableViewModel
        {
            StudentName = student.FullName,
            StudentCode = student.StudentCode,
            EnrolledSectionCount = sectionIds.Length
        };
        if (sectionIds.Length == 0)
            return model;

        var allSections = await sections.GetAllAsync(cancellationToken);
        var allCourses = await courses.GetAllAsync(cancellationToken);
        var sectionLookup = allSections.ToDictionary(x => x.SectionId);
        var courseLookup = allCourses.ToDictionary(x => x.CourseId);
        var meetings = await schedules.GetBySectionIdsAsync(sectionIds, cancellationToken);

        model.Meetings = meetings
            .Where(x => x.DayOfWeek <= 6 && x.EndTime > x.StartTime
                && sectionLookup.ContainsKey(x.SectionId))
            .Select(x =>
            {
                var academicSection = sectionLookup[x.SectionId];
                courseLookup.TryGetValue(academicSection.CourseId, out var course);
                return new MyTimetableMeetingRow
                {
                    SectionId = x.SectionId,
                    SectionCode = academicSection.SectionCode,
                    CourseCode = course?.CourseCode ?? "—",
                    CourseName = course?.CourseName ?? "Course",
                    DayOfWeek = x.DayOfWeek,
                    StartTime = x.StartTime,
                    EndTime = x.EndTime,
                    Room = x.Room
                };
            })
            .OrderBy(x => x.DayOfWeek == 0 ? 7 : x.DayOfWeek)
            .ThenBy(x => x.StartTime)
            .ToArray();
        return model;
    }
}
