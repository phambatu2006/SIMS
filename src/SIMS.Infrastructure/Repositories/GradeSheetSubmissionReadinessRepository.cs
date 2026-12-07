
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class GradeSheetSubmissionReadinessRepository
    : IGradeSheetSubmissionReadinessRepository
{
    private readonly SIMSDbContext _context;

    public GradeSheetSubmissionReadinessRepository(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    public async Task<bool> IsReadyForSubmissionAsync(
        int gradeSheetId,
        CancellationToken cancellationToken = default)
    {
        // ======================================
        // 1. Validate ID
        // ======================================

        if (gradeSheetId <= 0)
            return false;

        // ======================================
        // 2. Find GradeSheet
        // ======================================

        var sheet = await _context.GradeSheets
            .AsNoTracking()
            .Where(x => x.GradeSheetId == gradeSheetId)
            .Select(x => new
            {
                x.GradeSheetId,
                x.SectionId
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (sheet == null)
            return false;

        // ======================================
        // 3. Find CourseSection and Course
        // ======================================

        var section = await _context.CourseSections
            .AsNoTracking()
            .Where(x => x.SectionId == sheet.SectionId)
            .Select(x => new
            {
                x.SectionId,
                x.CourseId
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (section == null)
            return false;

        var courseExists = await _context.Courses
            .AsNoTracking()
            .AnyAsync(
                x => x.CourseId == section.CourseId,
                cancellationToken);

        if (!courseExists)
            return false;

        // ======================================
        // 4. Load Grade Components
        // ======================================

        var components = await _context.GradeComponents
            .AsNoTracking()
            .Where(x => x.CourseId == section.CourseId)
            .Select(x => new
            {
                x.ComponentId,
                x.Weight,
                x.IsRequired
            })
            .ToListAsync(cancellationToken);

        if (components.Count == 0)
            return false;

        // Each component must have a valid weight.

        if (components.Any(x =>
                x.Weight <= 0m ||
                x.Weight > 100m))
        {
            return false;
        }

        // The total weight must equal 100%.

        if (components.Sum(x => x.Weight) != 100m)
            return false;

        // ======================================
        // 5. Find Eligible Enrollments
        // ======================================

        // Registered and Completed enrollments
        // are considered eligible for grading.
        //
        // Cancelled enrollments are excluded.

        var enrollmentIds = await _context.Enrollments
            .AsNoTracking()
            .Where(x =>
                x.SectionId == sheet.SectionId &&
                (x.RegistrationStatus == "Registered" ||
                 x.RegistrationStatus == "Completed"))
            .Select(x => x.EnrollmentId)
            .ToListAsync(cancellationToken);

        if (enrollmentIds.Count == 0)
            return false;

        // ======================================
        // 6. Load Grade Entries
        // ======================================

        var entries = await _context.GradeEntries
            .AsNoTracking()
            .Where(x => x.GradeSheetId == gradeSheetId)
            .Select(x => new
            {
                x.EnrollmentId,
                x.ComponentId,
                x.Score
            })
            .ToListAsync(cancellationToken);

        var eligibleEnrollments =
            enrollmentIds.ToHashSet();

        var courseComponents = components
            .Select(x => x.ComponentId)
            .ToHashSet();

        // ======================================
        // 7. Validate Relationships
        // ======================================

        // Reject GradeEntries that reference an
        // ineligible enrollment or a component
        // belonging to another course.
        //
        // This is a conservative rule for the
        // submission workflow.

        foreach (var entry in entries)
        {
            if (!eligibleEnrollments.Contains(
                    entry.EnrollmentId))
            {
                return false;
            }

            if (!courseComponents.Contains(
                    entry.ComponentId))
            {
                return false;
            }

            // A non-null score must be valid.

            if (entry.Score.HasValue &&
                (entry.Score.Value < 0m ||
                 entry.Score.Value > 10m))
            {
                return false;
            }
        }

        // ======================================
        // 8. Validate Required Scores
        // ======================================

        var requiredComponentIds = components
            .Where(x => x.IsRequired)
            .Select(x => x.ComponentId)
            .ToArray();

        // Build a set of entered scores.
        // Score = 0 is valid; Score = NULL is not.

        var enteredScores = entries
            .Where(x => x.Score.HasValue)
            .Select(x => (
                x.EnrollmentId,
                x.ComponentId))
            .ToHashSet();

        foreach (var enrollmentId in enrollmentIds)
        {
            foreach (var componentId
                in requiredComponentIds)
            {
                if (!enteredScores.Contains(
                    (enrollmentId, componentId)))
                {
                    return false;
                }
            }
        }

        // ======================================
        // 9. Ready For Submission
        // ======================================

        return true;
    }
}
