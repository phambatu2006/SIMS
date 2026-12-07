
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.CourseEnrollment;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class CourseRepository : ICourseRepository
{
    // ==========================================
    // 1. Dependency
    // ==========================================

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public CourseRepository(SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 3. Get All Courses
    // ==========================================

    public async Task<IReadOnlyList<Course>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Courses
            .AsNoTracking()
            .OrderBy(c => c.CourseCode)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 4. Get Course By ID
    // ==========================================

    public async Task<Course?> GetByIdAsync(
        int courseId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Courses
            .FirstOrDefaultAsync(
                c => c.CourseId == courseId,
                cancellationToken);
    }

    // ==========================================
    // 5. Get Course By Code
    // ==========================================

    public async Task<Course?> GetByCodeAsync(
        string courseCode,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(courseCode);

        var normalizedCode = courseCode.Trim();

        return await _context.Courses
            .AsNoTracking()
            .FirstOrDefaultAsync(
                c => c.CourseCode == normalizedCode,
                cancellationToken);
    }

    // ==========================================
    // 6. Search Courses
    // ==========================================

    public async Task<IReadOnlyList<Course>> SearchAsync(
        string? keyword,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Course> query = _context.Courses
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var searchText = keyword.Trim();

            query = query.Where(c =>
                c.CourseCode.Contains(searchText) ||
                c.CourseName.Contains(searchText));
        }

        return await query
            .OrderBy(c => c.CourseCode)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 7. Check Duplicate Course Code
    // ==========================================

    public async Task<bool> CodeExistsAsync(
        string courseCode,
        int? excludeCourseId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(courseCode);

        var normalizedCode = courseCode.Trim();

        return await _context.Courses
            .AsNoTracking()
            .AnyAsync(
                c => c.CourseCode == normalizedCode &&
                     (!excludeCourseId.HasValue ||
                      c.CourseId != excludeCourseId.Value),
                cancellationToken);
    }

    // ==========================================
    // 8. Add Course
    // ==========================================

    public async Task AddAsync(
        Course course,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(course);

        await _context.Courses.AddAsync(
            course,
            cancellationToken);
    }

    // ==========================================
    // 9. Update Course
    // ==========================================

    public void Update(Course course)
    {
        ArgumentNullException.ThrowIfNull(course);

        _context.Courses.Update(course);
    }
}
