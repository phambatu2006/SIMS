using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Enrollments;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;
using SIMS.Web.Models;

namespace SIMS.Web.Controllers;

// The linked student is always resolved on the server. A posted StudentId is never accepted.
[Authorize(Policy = GradePermissions.View)]
public sealed class MyRegistrationController : Controller
{
    private readonly StudentProfileService _profiles;
    private readonly IEnrollmentService _enrollments;
    private readonly ICourseSectionService _sections;
    private readonly ICourseService _courses;
    private readonly IRegistrationPeriodService _periods;
    private readonly IClassScheduleReadRepository _schedules;

    public MyRegistrationController(
        StudentProfileService profiles,
        IEnrollmentService enrollments,
        ICourseSectionService sections,
        ICourseService courses,
        IRegistrationPeriodService periods,
        IClassScheduleReadRepository schedules)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _enrollments = enrollments ?? throw new ArgumentNullException(nameof(enrollments));
        _sections = sections ?? throw new ArgumentNullException(nameof(sections));
        _courses = courses ?? throw new ArgumentNullException(nameof(courses));
        _periods = periods ?? throw new ArgumentNullException(nameof(periods));
        _schedules = schedules ?? throw new ArgumentNullException(nameof(schedules));
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        try
        {
            var student = await _profiles.GetMyProfileAsync(cancellationToken);
            if (student == null)
                return View(new MyRegistrationViewModel { IsLinked = false });

            var sections = await _sections.GetAllAsync(cancellationToken);
            var courses = await _courses.GetAllAsync(cancellationToken);
            var periods = await _periods.GetAllAsync(cancellationToken);
            var mine = await _enrollments.SearchAsync(
                student.StudentId, null, null, cancellationToken);

            var courseLookup = courses.ToDictionary(x => x.CourseId);
            var sectionLookup = sections.ToDictionary(x => x.SectionId);
            var schoolNow = DateTime.UtcNow.AddHours(7);
            var openSemesters = periods
                .Where(p => string.Equals(p.Status, "Open", StringComparison.OrdinalIgnoreCase)
                    && p.StartAt <= schoolNow && p.EndAt >= schoolNow)
                .Select(p => p.SemesterId)
                .ToHashSet();
            var activeSectionIds = mine
                .Where(e => !string.Equals(e.RegistrationStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
                .Select(e => e.SectionId)
                .ToHashSet();

            var model = new MyRegistrationViewModel
            {
                StudentName = student.FullName,
                StudentCode = student.StudentCode,
                Sections = sections
                    .Where(s => string.Equals(s.Status, "Open", StringComparison.OrdinalIgnoreCase)
                        || activeSectionIds.Contains(s.SectionId))
                    .OrderBy(s => s.SectionCode)
                    .Select(s => new MyRegistrationSectionRow
                    {
                        SectionId = s.SectionId,
                        SectionCode = s.SectionCode,
                        CourseName = courseLookup.TryGetValue(s.CourseId, out var c) ? c.CourseName : "Course",
                        CourseCode = courseLookup.TryGetValue(s.CourseId, out var cc) ? cc.CourseCode : "—",
                        Credits = courseLookup.TryGetValue(s.CourseId, out var cr) ? cr.Credits : 0,
                        Capacity = s.Capacity,
                        Status = s.Status,
                        PeriodOpen = openSemesters.Contains(s.SemesterId),
                        AlreadyEnrolled = activeSectionIds.Contains(s.SectionId)
                    }).ToList(),
                MyEnrollments = mine.OrderByDescending(e => e.RegisteredAt)
                    .Select(e => new MyRegistrationEnrollmentRow
                    {
                        EnrollmentId = e.EnrollmentId,
                        SectionCode = sectionLookup.TryGetValue(e.SectionId, out var s) ? s.SectionCode : $"#{e.SectionId}",
                        CourseName = sectionLookup.TryGetValue(e.SectionId, out var sec)
                            && courseLookup.TryGetValue(sec.CourseId, out var course)
                            ? course.CourseName : "Course",
                        Status = e.RegistrationStatus,
                        RegisteredAt = e.RegisteredAt,
                        CanCancel = string.Equals(e.RegistrationStatus, "Registered", StringComparison.Ordinal)
                            && sectionLookup.TryGetValue(e.SectionId, out var cancelSection)
                            && openSemesters.Contains(cancelSection.SemesterId)
                    }).ToList()
            };
            return View(model);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(
        int sectionId, CancellationToken cancellationToken)
    {
        try
        {
            var student = await _profiles.GetMyProfileAsync(cancellationToken);
            if (student == null)
            {
                TempData["RegistrationError"] = "Your account is not linked to a student record.";
                return RedirectToAction(nameof(Index));
            }

            if (sectionId <= 0)
            {
                TempData["RegistrationError"] = "Invalid course section.";
                return RedirectToAction(nameof(Index));
            }

            // Step 17.4: check weekly meeting-time overlap before the enrollment write.
            // Use the authenticated student's current registrations; never trust a posted StudentId.
            // This is an application-side precheck. Transactional enforcement across
            // concurrent registrations would require an EnrollmentService-level guard.
            var allSections = await _sections.GetAllAsync(cancellationToken);
            var requestedSection = allSections.FirstOrDefault(s => s.SectionId == sectionId);
            if (requestedSection == null)
            {
                TempData["RegistrationError"] = "Course section does not exist.";
                return RedirectToAction(nameof(Index));
            }

            var registrations = await _enrollments.SearchAsync(
                student.StudentId, null, null, cancellationToken);
            var registeredSectionIds = registrations
                .Where(e => string.Equals(e.RegistrationStatus, "Registered", StringComparison.OrdinalIgnoreCase))
                .Select(e => e.SectionId)
                .Distinct()
                .ToHashSet();

            // Compare within the same semester: another semester's weekly slot
            // is not a scheduling conflict for this enrollment.
            var existingSectionIds = allSections
                .Where(s => s.SemesterId == requestedSection.SemesterId
                    && registeredSectionIds.Contains(s.SectionId))
                .Select(s => s.SectionId)
                .Distinct()
                .ToArray();

            if (existingSectionIds.Length > 0)
            {
                var targetMeetings = await _schedules.GetBySectionIdsAsync(
                    new[] { sectionId }, cancellationToken);
                var currentMeetings = await _schedules.GetBySectionIdsAsync(
                    existingSectionIds, cancellationToken);

                // An exact endpoint touch is not a conflict (10:00 to 10:00).
                var conflict = (
                    from desired in targetMeetings
                    from current in currentMeetings
                    where desired.DayOfWeek == current.DayOfWeek
                        && desired.StartTime < current.EndTime
                        && current.StartTime < desired.EndTime
                    select new { Current = current, Desired = desired }
                ).FirstOrDefault();

                if (conflict != null)
                {
                    var otherSection = allSections.FirstOrDefault(
                        s => s.SectionId == conflict.Current.SectionId);
                    var otherCode = otherSection?.SectionCode
                        ?? $"#{conflict.Current.SectionId}";
                    TempData["RegistrationError"] =
                        $"Schedule conflict with {otherCode}: " +
                        $"day {conflict.Current.DayOfWeek}, " +
                        $"{conflict.Current.StartTime:HH:mm}–{conflict.Current.EndTime:HH:mm}. " +
                        "Choose another course section.";
                    return RedirectToAction(nameof(Index));
                }
            }

            // The existing transactional service continues to own validation of
            // capacity, registration period, section status and duplicate records.
            await _enrollments.CreateAsync(new CreateEnrollmentRequest
            {
                StudentId = student.StudentId,
                SectionId = sectionId
            }, cancellationToken);
            TempData["RegistrationSuccess"] = "Course section registered successfully.";
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (ValidationException ex)
        {
            TempData["RegistrationError"] = ex.Message;
        }
        // The existing EnrollmentService is responsible for the transactional
        // checks (capacity, duplicate registration, section and period status).
        return RedirectToAction(nameof(Index));
    }
    // POST /MyRegistration/Cancel. Never accept a posted StudentId or status.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(
        long enrollmentId, CancellationToken cancellationToken)
    {
        try
        {
            var student = await _profiles.GetMyProfileAsync(cancellationToken);
            if (student == null)
            {
                TempData["RegistrationError"] = "Your account is not linked to a student record.";
                return RedirectToAction(nameof(Index));
            }

            if (enrollmentId <= 0)
            {
                TempData["RegistrationError"] = "Invalid registration.";
                return RedirectToAction(nameof(Index));
            }

            var enrollment = await _enrollments.GetByIdAsync(enrollmentId, cancellationToken);
            // Ownership must be verified BEFORE any update is attempted.
            if (enrollment == null || enrollment.StudentId != student.StudentId)
                return NotFound();

            if (!string.Equals(enrollment.RegistrationStatus, "Registered", StringComparison.Ordinal))
            {
                TempData["RegistrationError"] = "Only registered course sections can be cancelled.";
                return RedirectToAction(nameof(Index));
            }

            var sections = await _sections.GetAllAsync(cancellationToken);
            var section = sections.FirstOrDefault(s => s.SectionId == enrollment.SectionId);
            if (section == null)
            {
                TempData["RegistrationError"] = "Course section no longer exists.";
                return RedirectToAction(nameof(Index));
            }

            var now = DateTime.UtcNow.AddHours(7);
            var periods = await _periods.GetAllAsync(cancellationToken);
            var periodIsOpen = periods.Any(p => p.SemesterId == section.SemesterId
                && string.Equals(p.Status, "Open", StringComparison.OrdinalIgnoreCase)
                && p.StartAt <= now && p.EndAt >= now);
            if (!periodIsOpen)
            {
                TempData["RegistrationError"] = "Cancellation is not allowed outside an open registration period.";
                return RedirectToAction(nameof(Index));
            }

            // Reuse the existing validated Registered -> Cancelled transition.
            // No physical deletion: retains administrative and audit visibility.
            var changed = await _enrollments.UpdateStatusAsync(
                new UpdateEnrollmentStatusRequest
                {
                    EnrollmentId = enrollmentId,
                    RegistrationStatus = "Cancelled"
                }, cancellationToken);

            TempData[changed ? "RegistrationSuccess" : "RegistrationError"] = changed
                ? "Course registration cancelled successfully."
                : "Registration no longer exists.";
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (ValidationException ex)
        {
            TempData["RegistrationError"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

}
