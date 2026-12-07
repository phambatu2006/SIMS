using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.Grading;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

/// <summary>
/// Creates missing NULL-score entries only for newly registered students.
/// Invoked inside EnrollmentRegistrationTransaction's serializable transaction.
/// </summary>
public sealed class EnrollmentGradeEntrySyncRepository : IEnrollmentGradeEntrySyncRepository
{
    private readonly SIMSDbContext _db;

    public EnrollmentGradeEntrySyncRepository(SIMSDbContext db)
        => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task EnsureEntriesForNewEnrollmentAsync(
        long enrollmentId,
        int sectionId,
        CancellationToken cancellationToken = default)
    {
        if (enrollmentId <= 0 || sectionId <= 0)
            throw new ArgumentOutOfRangeException(nameof(enrollmentId));

        var sheet = await _db.GradeSheets.AsNoTracking()
            .SingleOrDefaultAsync(x => x.SectionId == sectionId, cancellationToken);

        // GradeSheetCreation will create all entries when a sheet is first created.
        if (sheet == null)
            return;

        // Do not change Submitted, Approved, Returned or Published grade sheets.
        if (!string.Equals(sheet.Status, "Draft", StringComparison.OrdinalIgnoreCase))
            throw new ValidationException(
                "Registration is unavailable because the course section grade sheet is no longer Draft.");

        var courseId = await _db.CourseSections.AsNoTracking()
            .Where(s => s.SectionId == sectionId)
            .Select(s => s.CourseId)
            .SingleAsync(cancellationToken);

        var componentIds = await _db.GradeComponents.AsNoTracking()
            .Where(c => c.CourseId == courseId)
            .Select(c => c.ComponentId)
            .ToListAsync(cancellationToken);

        if (componentIds.Count == 0)
            throw new ValidationException("Course has no grading components.");

        var existing = await _db.GradeEntries.AsNoTracking()
            .Where(e => e.EnrollmentId == enrollmentId && e.GradeSheetId == sheet.GradeSheetId)
            .Select(e => e.ComponentId)
            .ToListAsync(cancellationToken);

        var existingIds = existing.ToHashSet();
        foreach (var componentId in componentIds)
        {
            if (existingIds.Contains(componentId))
                continue;

            _db.GradeEntries.Add(new GradeEntry
            {
                GradeSheetId = sheet.GradeSheetId,
                EnrollmentId = enrollmentId,
                ComponentId = componentId,
                Score = null,
                UpdatedAt = null
            });
        }
        // Do not SaveChanges here: EnrollmentService saves all changes atomically.
    }
}
