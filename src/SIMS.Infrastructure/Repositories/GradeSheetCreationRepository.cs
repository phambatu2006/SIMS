using System.ComponentModel.DataAnnotations;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;
using SIMS.Domain.Grading;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

/// <summary>
/// Creates GradeSheet + GradeEntry rows atomically. Never synchronizes or deletes
/// historical rows from existing grade sheets.
/// </summary>
public sealed class GradeSheetCreationRepository : IGradeSheetCreationRepository
{
    private readonly SIMSDbContext _db;

    public GradeSheetCreationRepository(SIMSDbContext db)
        => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<IReadOnlyList<GradeSheetCreationCandidate>> GetCandidatesAsync(
        CancellationToken cancellationToken = default)
    {
        // Read-only list. CreateAsync ALWAYS revalidates within its own transaction.
        var sections = await _db.CourseSections.AsNoTracking()
            .Where(s => !_db.GradeSheets.Any(g => g.SectionId == s.SectionId))
            .OrderBy(s => s.SectionId)
            .Select(s => new { s.SectionId, s.SectionCode, s.CourseId })
            .ToListAsync(cancellationToken);

        var result = new List<GradeSheetCreationCandidate>();
        foreach (var section in sections)
        {
            var activeCount = await _db.Enrollments.AsNoTracking().CountAsync(e =>
                e.SectionId == section.SectionId &&
                (e.RegistrationStatus == "Registered" || e.RegistrationStatus == "Completed"),
                cancellationToken);
            var components = await _db.GradeComponents.AsNoTracking()
                .Where(c => c.CourseId == section.CourseId)
                .Select(c => c.Weight)
                .ToListAsync(cancellationToken);
            result.Add(new GradeSheetCreationCandidate(section.SectionId,
                section.SectionCode, section.CourseId, activeCount,
                components.Count, components.Sum()));
        }
        return result;
    }

    public async Task<GradeSheetCreationResult> CreateAsync(
        int sectionId,
        CancellationToken cancellationToken = default)
    {
        if (sectionId <= 0)
            throw new ValidationException("Select a valid course section.");

        // Serializable serializes concurrent create and enrollment writes. The
        // existing one-to-one FK adds a database-side unique SectionId safeguard.
        await using var tx = await _db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        try
        {
            var section = await _db.CourseSections.AsNoTracking()
                .FirstOrDefaultAsync(s => s.SectionId == sectionId, cancellationToken);
            if (section == null)
                throw new ValidationException("Course section was not found.");

            if (await _db.GradeSheets.AnyAsync(g => g.SectionId == sectionId, cancellationToken))
                throw new ValidationException("A grade sheet already exists for this section.");

            var components = await _db.GradeComponents.AsNoTracking()
                .Where(c => c.CourseId == section.CourseId)
                .OrderBy(c => c.ComponentId)
                .ToListAsync(cancellationToken);
            if (components.Count == 0 || components.Sum(c => c.Weight) != 100m ||
                components.Any(c => c.Weight <= 0m))
                throw new ValidationException("Course grading components must have positive weights totalling 100.");

            var enrollmentIds = await _db.Enrollments.AsNoTracking()
                .Where(e => e.SectionId == sectionId &&
                    (e.RegistrationStatus == "Registered" || e.RegistrationStatus == "Completed"))
                .OrderBy(e => e.EnrollmentId)
                .Select(e => e.EnrollmentId)
                .ToListAsync(cancellationToken);
            if (enrollmentIds.Count == 0)
                throw new ValidationException("This section has no eligible enrollments.");

            var sheet = new GradeSheet
            {
                SectionId = sectionId,
                Status = GradeSheetWorkflow.Draft
            };
            _db.GradeSheets.Add(sheet);
            await _db.SaveChangesAsync(cancellationToken);

            foreach (var enrollmentId in enrollmentIds)
                foreach (var component in components)
                    _db.GradeEntries.Add(new GradeEntry
                    {
                        GradeSheetId = sheet.GradeSheetId,
                        EnrollmentId = enrollmentId,
                        ComponentId = component.ComponentId,
                        Score = null,
                        UpdatedAt = null
                    });
            await _db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return new GradeSheetCreationResult(sheet.GradeSheetId,
                sectionId, enrollmentIds.Count * components.Count);
        }
        catch (DbUpdateException ex) when (IsDuplicateKey(ex))
        {
            throw new ValidationException(
                "A grade sheet or grade entry was created concurrently. Reload and retry.", ex);
        }
    }

    private static bool IsDuplicateKey(DbUpdateException ex)
        => ex.InnerException is SqlException sql &&
            (sql.Number == 2601 || sql.Number == 2627);
}
