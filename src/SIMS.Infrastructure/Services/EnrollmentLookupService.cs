
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Services;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Services;

public sealed class EnrollmentLookupService
    : IEnrollmentLookupService
{
    private readonly SIMSDbContext _context;

    public EnrollmentLookupService(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 1. Student Dropdown
    // ==========================================

    public async Task<IReadOnlyList<EnrollmentLookupItem>>
        GetStudentsAsync(
            CancellationToken cancellationToken = default)
    {
        var studentIds = await _context.Students
            .AsNoTracking()
            .OrderBy(x => x.StudentId)
            .Select(x => x.StudentId)
            .ToListAsync(cancellationToken);

        return studentIds
            .Select(id => new EnrollmentLookupItem(
                id,
                $"Student #{id}"))
            .ToList();
    }

    // ==========================================
    // 2. CourseSection Dropdown
    // ==========================================

    public async Task<IReadOnlyList<EnrollmentLookupItem>>
        GetSectionsAsync(
            CancellationToken cancellationToken = default)
    {
        var sections = await _context.CourseSections
            .AsNoTracking()
            .OrderBy(x => x.SectionCode)
            .Select(x => new
            {
                x.SectionId,
                x.SectionCode,
                x.Capacity,
                x.Status
            })
            .ToListAsync(cancellationToken);

        return sections
            .Select(x => new EnrollmentLookupItem(
                x.SectionId,
                $"{x.SectionCode} - {x.Status} " +
                $"(Capacity: {x.Capacity})"))
            .ToList();
    }
}
