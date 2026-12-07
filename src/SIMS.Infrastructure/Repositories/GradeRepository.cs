
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.Grading;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class GradeRepository : IGradeRepository, IGradeEntryDisplayReader
{
    // ==========================================
    // 1. Dependency Injection
    // ==========================================

    private readonly SIMSDbContext _context;

    public GradeRepository(SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 2. GRADE SHEET - GET ALL
    // ==========================================

    public async Task<IReadOnlyList<GradeSheet>>
        GetAllSheetsAsync(
            CancellationToken cancellationToken = default)
    {
        return await _context.GradeSheets
            .AsNoTracking()
            .OrderBy(x => x.SectionId)
            .ThenBy(x => x.GradeSheetId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 3. GRADE SHEET - GET BY ID
    // ==========================================

    public Task<GradeSheet?> GetSheetByIdAsync(
        int gradeSheetId,
        CancellationToken cancellationToken = default)
    {
        if (gradeSheetId <= 0)
        {
            return Task.FromResult<GradeSheet?>(null);
        }

        return _context.GradeSheets
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.GradeSheetId == gradeSheetId,
                cancellationToken);
    }

    // ==========================================
    // 4. GRADE SHEET - GET BY SECTION
    // ==========================================

    public Task<GradeSheet?> GetSheetBySectionIdAsync(
        int sectionId,
        CancellationToken cancellationToken = default)
    {
        if (sectionId <= 0)
        {
            return Task.FromResult<GradeSheet?>(null);
        }

        return _context.GradeSheets
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.SectionId == sectionId,
                cancellationToken);
    }

    // ==========================================
    // 5. GRADE COMPONENT - GET BY COURSE
    // ==========================================

    public async Task<IReadOnlyList<GradeComponent>>
        GetComponentsByCourseIdAsync(
            int courseId,
            CancellationToken cancellationToken = default)
    {
        if (courseId <= 0)
        {
            return Array.Empty<GradeComponent>();
        }

        return await _context.GradeComponents
            .AsNoTracking()
            .Where(x => x.CourseId == courseId)
            .OrderBy(x => x.ComponentId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 6. GRADE COMPONENT - GET BY ID
    // ==========================================

    public Task<GradeComponent?> GetComponentByIdAsync(
        int componentId,
        CancellationToken cancellationToken = default)
    {
        if (componentId <= 0)
        {
            return Task.FromResult<GradeComponent?>(null);
        }

        return _context.GradeComponents
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.ComponentId == componentId,
                cancellationToken);
    }

    // ==========================================
    // 7. GRADE ENTRY - GET BY SHEET
    // ==========================================

    public async Task<IReadOnlyList<GradeEntry>>
        GetEntriesBySheetIdAsync(
            int gradeSheetId,
            CancellationToken cancellationToken = default)
    {
        if (gradeSheetId <= 0)
        {
            return Array.Empty<GradeEntry>();
        }

        return await _context.GradeEntries
            .AsNoTracking()
            .Where(x => x.GradeSheetId == gradeSheetId)
            .OrderBy(x => x.EnrollmentId)
            .ThenBy(x => x.ComponentId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 8. GRADE ENTRY - GET BY ID
    // ==========================================

    public Task<GradeEntry?> GetEntryByIdAsync(
        long gradeEntryId,
        CancellationToken cancellationToken = default)
    {
        if (gradeEntryId <= 0)
        {
            return Task.FromResult<GradeEntry?>(null);
        }

        return _context.GradeEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.GradeEntryId == gradeEntryId,
                cancellationToken);
    }

    public async Task<IReadOnlyList<GradeEntryDisplay>> GetEntryDisplayAsync(
        int gradeSheetId,
        long? gradeEntryId,
        CancellationToken cancellationToken = default)
    {
        var query =
            from entry in _context.GradeEntries.AsNoTracking()
            join sheet in _context.GradeSheets.AsNoTracking()
                on entry.GradeSheetId equals sheet.GradeSheetId
            join section in _context.CourseSections.AsNoTracking()
                on sheet.SectionId equals section.SectionId
            join enrollment in _context.Enrollments.AsNoTracking()
                on entry.EnrollmentId equals enrollment.EnrollmentId
            join student in _context.Students.AsNoTracking()
                on enrollment.StudentId equals student.StudentId
            join component in _context.GradeComponents.AsNoTracking()
                on entry.ComponentId equals component.ComponentId
            where sheet.GradeSheetId == gradeSheetId
                && enrollment.SectionId == sheet.SectionId
                && component.CourseId == section.CourseId
            select new GradeEntryDisplay(entry.GradeEntryId, student.StudentCode, student.FullName, component.ComponentName);

        if (gradeEntryId is long entryId)
            query = query.Where(display => display.GradeEntryId == entryId);

        return await query.ToListAsync(cancellationToken);
    }

    // ==========================================
    // 9. GRADE ENTRY - UPDATE
    // ==========================================

    public void UpdateEntry(GradeEntry gradeEntry)
    {
        ArgumentNullException.ThrowIfNull(gradeEntry);

        if (gradeEntry.GradeEntryId <= 0)
        {
            throw new ArgumentException(
                "GradeEntryId must be positive.",
                nameof(gradeEntry));
        }

        // The Service is responsible for:
        // - Validating the score
        // - Checking permissions
        // - Checking GradeSheet status
        // - Controlling concurrency
        // - Writing GradeChangeHistory
        //
        // The UnitOfWork will save changes.

        _context.GradeEntries.Update(gradeEntry);
    }

    // ==========================================
    // 10. GRADE HISTORY - GET BY ENTRY
    // ==========================================

    public async Task<IReadOnlyList<GradeChangeHistory>>
        GetChangeHistoryByEntryIdAsync(
            long gradeEntryId,
            CancellationToken cancellationToken = default)
    {
        if (gradeEntryId <= 0)
        {
            return Array.Empty<GradeChangeHistory>();
        }

        return await _context.GradeChangeHistories
            .AsNoTracking()
            .Where(x => x.GradeEntryId == gradeEntryId)
            .OrderByDescending(x => x.ChangedAt)
            .ThenByDescending(x => x.HistoryId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 11. GRADE HISTORY - ADD
    // ==========================================

    public async Task AddChangeHistoryAsync(
        GradeChangeHistory history,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(history);

        await _context.GradeChangeHistories.AddAsync(
            history,
            cancellationToken);
    }

    // ==========================================
    // 12. APPROVAL RECORD - GET BY SHEET
    // ==========================================

    public async Task<IReadOnlyList<ApprovalRecord>>
        GetApprovalRecordsBySheetIdAsync(
            int gradeSheetId,
            CancellationToken cancellationToken = default)
    {
        if (gradeSheetId <= 0)
        {
            return Array.Empty<ApprovalRecord>();
        }

        return await _context.ApprovalRecords
            .AsNoTracking()
            .Where(x => x.GradeSheetId == gradeSheetId)
            .OrderByDescending(x => x.DecidedAt)
            .ThenByDescending(x => x.ApprovalRecordId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 13. APPROVAL RECORD - ADD
    // ==========================================

    public async Task AddApprovalRecordAsync(
        ApprovalRecord approvalRecord,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(approvalRecord);

        await _context.ApprovalRecords.AddAsync(
            approvalRecord,
            cancellationToken);
    }

    // ==========================================
    // 14. VALIDATE GRADE ENTRY RELATIONSHIPS
    // ==========================================

    public Task<bool> IsGradeEntryConsistentAsync(
        long gradeEntryId,
        CancellationToken cancellationToken = default)
    {
        if (gradeEntryId <= 0)
        {
            return Task.FromResult(false);
        }

        // A valid GradeEntry must satisfy:
        //
        // 1. GradeEntry -> GradeSheet
        // 2. GradeEntry -> Enrollment
        // 3. Enrollment.SectionId == GradeSheet.SectionId
        // 4. GradeSheet.SectionId -> CourseSection
        // 5. GradeEntry.ComponentId -> GradeComponent
        // 6. GradeComponent.CourseId == CourseSection.CourseId

        var query =
            from entry in _context.GradeEntries.AsNoTracking()

            join sheet in _context.GradeSheets.AsNoTracking()
                on entry.GradeSheetId equals sheet.GradeSheetId

            join enrollment in _context.Enrollments.AsNoTracking()
                on entry.EnrollmentId equals enrollment.EnrollmentId

            join section in _context.CourseSections.AsNoTracking()
                on sheet.SectionId equals section.SectionId

            join component in _context.GradeComponents.AsNoTracking()
                on entry.ComponentId equals component.ComponentId

            where entry.GradeEntryId == gradeEntryId
                && enrollment.SectionId == sheet.SectionId
                && component.CourseId == section.CourseId

            select entry.GradeEntryId;

        return query.AnyAsync(cancellationToken);
    }

    // ==========================================
    // 15. VALIDATE USER ACCOUNT EXISTS
    // ==========================================

    public Task<bool> UserAccountExistsAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            return Task.FromResult(false);
        }

        return _context.UserAccounts
            .AsNoTracking()
            .AnyAsync(
                x => x.UserId == userId,
                cancellationToken);
    }

    // ==========================================
    // 16. GRADE SHEET - UPDATE
    // ==========================================

    public void UpdateSheet(GradeSheet gradeSheet)
    {
        ArgumentNullException.ThrowIfNull(gradeSheet);

        if (gradeSheet.GradeSheetId <= 0)
        {
            throw new ArgumentException(
                "GradeSheetId must be positive.",
                nameof(gradeSheet));
        }

        // GradeSheet.RowVersion is configured
        // with IsRowVersion() in Fluent API.
        //
        // The Service must pass the expected
        // version and handle concurrency errors.

        _context.GradeSheets.Update(gradeSheet);
    }
}
