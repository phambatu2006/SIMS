
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.CourseEnrollment;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class CourseSectionRepository
    : ICourseSectionRepository
{
    // ==========================================
    // 1. Dependency
    // ==========================================

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public CourseSectionRepository(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 3. Get All Course Sections
    // ==========================================

    public async Task<IReadOnlyList<CourseSection>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.CourseSections
            .AsNoTracking()
            .OrderBy(s => s.SectionCode)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 4. Get Course Section By ID
    // ==========================================

    public async Task<CourseSection?> GetByIdAsync(
        int sectionId,
        CancellationToken cancellationToken = default)
    {
        return await _context.CourseSections
            .FirstOrDefaultAsync(
                s => s.SectionId == sectionId,
                cancellationToken);
    }

    // ==========================================
    // 5. Get Course Section By Code
    // ==========================================

    public async Task<CourseSection?> GetByCodeAsync(
        string sectionCode,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sectionCode);

        var normalizedCode = sectionCode.Trim();

        return await _context.CourseSections
            .AsNoTracking()
            .FirstOrDefaultAsync(
                s => s.SectionCode == normalizedCode,
                cancellationToken);
    }

    // ==========================================
    // 6. Search and Filter Course Sections
    // ==========================================

    public async Task<IReadOnlyList<CourseSection>> SearchAsync(
        string? keyword,
        int? courseId,
        int? semesterId,
        int? lecturerId,
        string? status,
        CancellationToken cancellationToken = default)
    {
        IQueryable<CourseSection> query =
            _context.CourseSections.AsNoTracking();

        // --------------------------------------
        // Search by Section Code
        // --------------------------------------

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var searchText = keyword.Trim();

            query = query.Where(s =>
                s.SectionCode.Contains(searchText));
        }

        // --------------------------------------
        // Filter by Course
        // --------------------------------------

        if (courseId.HasValue)
        {
            query = query.Where(s =>
                s.CourseId == courseId.Value);
        }

        // --------------------------------------
        // Filter by Semester
        // --------------------------------------

        if (semesterId.HasValue)
        {
            query = query.Where(s =>
                s.SemesterId == semesterId.Value);
        }

        // --------------------------------------
        // Filter by Lecturer
        // --------------------------------------

        if (lecturerId.HasValue)
        {
            query = query.Where(s =>
                s.LecturerId == lecturerId.Value);
        }

        // --------------------------------------
        // Filter by Status
        // --------------------------------------

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = status.Trim();

            query = query.Where(s =>
                s.Status == normalizedStatus);
        }

        // --------------------------------------
        // Sort and Execute Query
        // --------------------------------------

        return await query
            .OrderBy(s => s.SectionCode)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 7. Check Duplicate Section Code
    // ==========================================

    public async Task<bool> CodeExistsAsync(
        string sectionCode,
        int? excludeSectionId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sectionCode);

        var normalizedCode = sectionCode.Trim();

        return await _context.CourseSections
            .AsNoTracking()
            .AnyAsync(
                s => s.SectionCode == normalizedCode &&
                    (!excludeSectionId.HasValue ||
                     s.SectionId != excludeSectionId.Value),
                cancellationToken);
    }

    // ==========================================
    // 8. Check Course Exists
    // ==========================================

    public async Task<bool> CourseExistsAsync(
        int courseId,
        CancellationToken cancellationToken = default)
    {
        if (courseId <= 0)
        {
            return false;
        }

        return await _context.Courses
            .AsNoTracking()
            .AnyAsync(
                c => c.CourseId == courseId,
                cancellationToken);
    }

    // ==========================================
    // 9. Check Semester Exists
    // ==========================================

    public async Task<bool> SemesterExistsAsync(
        int semesterId,
        CancellationToken cancellationToken = default)
    {
        if (semesterId <= 0)
        {
            return false;
        }

        return await _context.Semesters
            .AsNoTracking()
            .AnyAsync(
                s => s.SemesterId == semesterId,
                cancellationToken);
    }

    // ==========================================
    // 10. Check Lecturer Exists
    // ==========================================

    public async Task<bool> LecturerExistsAsync(
        int lecturerId,
        CancellationToken cancellationToken = default)
    {
        if (lecturerId <= 0)
        {
            return false;
        }

        return await _context.Lecturers
            .AsNoTracking()
            .AnyAsync(
                l => l.LecturerId == lecturerId,
                cancellationToken);
    }

    // ==========================================
    // 11. Add Course Section
    // ==========================================

    public async Task AddAsync(
        CourseSection section,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(section);

        await _context.CourseSections.AddAsync(
            section,
            cancellationToken);
    }

    // ==========================================
    // 12. Update Course Section
    // ==========================================

    public void Update(CourseSection section)
    {
        ArgumentNullException.ThrowIfNull(section);

        _context.CourseSections.Update(section);
    }
}
