
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Services;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Services;

public sealed class CourseSectionLookupService
    : ICourseSectionLookupService
{
    private readonly SIMSDbContext _context;

    public CourseSectionLookupService(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 1. Course dropdown
    // ==========================================

    public async Task<IReadOnlyList<CourseSectionLookupItem>>
        GetCoursesAsync(
            CancellationToken cancellationToken = default)
    {
        var courses = await _context.Courses
            .AsNoTracking()
            .OrderBy(x => x.CourseCode)
            .Select(x => new
            {
                x.CourseId,
                x.CourseCode,
                x.CourseName
            })
            .ToListAsync(cancellationToken);

        return courses
            .Select(x => new CourseSectionLookupItem(
                x.CourseId,
                $"{x.CourseCode} - {x.CourseName}"))
            .ToList();
    }

    // ==========================================
    // 2. Semester dropdown
    // ==========================================

    public async Task<IReadOnlyList<CourseSectionLookupItem>>
        GetSemestersAsync(
            CancellationToken cancellationToken = default)
    {
        var semesters = await _context.Semesters
            .AsNoTracking()
            .OrderByDescending(x => x.StartDate)
            .Select(x => new
            {
                x.SemesterId,
                x.SemesterName
            })
            .ToListAsync(cancellationToken);

        return semesters
            .Select(x => new CourseSectionLookupItem(
                x.SemesterId,
                x.SemesterName))
            .ToList();
    }

    // ==========================================
    // 3. Lecturer dropdown
    // ==========================================

    public async Task<IReadOnlyList<CourseSectionLookupItem>>
        GetLecturersAsync(
            CancellationToken cancellationToken = default)
    {
        var lecturers = await _context.Lecturers
            .AsNoTracking()
            .OrderBy(x => x.FullName)
            .Select(x => new
            {
                x.LecturerId,
                x.LecturerCode,
                x.FullName
            })
            .ToListAsync(cancellationToken);

        return lecturers
            .Select(x => new CourseSectionLookupItem(
                x.LecturerId,
                $"{x.LecturerCode} - {x.FullName}"))
            .ToList();
    }
}
