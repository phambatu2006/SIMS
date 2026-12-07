
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.CourseEnrollment;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class EnrollmentRepository
    : IEnrollmentRepository
{
    // ==========================================
    // 1. Dependency
    // ==========================================

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public EnrollmentRepository(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 3. Get All Enrollments
    // ==========================================

    public async Task<IReadOnlyList<Enrollment>>
        GetAllAsync(
            CancellationToken cancellationToken = default)
    {
        return await _context.Enrollments
            .AsNoTracking()
            .OrderByDescending(e => e.RegisteredAt)
            .ThenByDescending(e => e.EnrollmentId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 4. Get Enrollment By ID
    // ==========================================

    public async Task<Enrollment?> GetByIdAsync(
        long enrollmentId,
        CancellationToken cancellationToken = default)
    {
        if (enrollmentId <= 0)
        {
            return null;
        }

        // Tracking enabled for Update operations.
        return await _context.Enrollments
            .FirstOrDefaultAsync(
                e => e.EnrollmentId == enrollmentId,
                cancellationToken);
    }

    // ==========================================
    // 5. Search and Filter Enrollments
    // ==========================================

    public async Task<IReadOnlyList<Enrollment>>
        SearchAsync(
            int? studentId,
            int? sectionId,
            string? status,
            CancellationToken cancellationToken = default)
    {
        IQueryable<Enrollment> query =
            _context.Enrollments.AsNoTracking();

        // Filter by Student
        if (studentId.HasValue)
        {
            query = query.Where(e =>
                e.StudentId == studentId.Value);
        }

        // Filter by Course Section
        if (sectionId.HasValue)
        {
            query = query.Where(e =>
                e.SectionId == sectionId.Value);
        }

        // Filter by Registration Status
        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = status.Trim();

            query = query.Where(e =>
                e.RegistrationStatus == normalizedStatus);
        }

        return await query
            .OrderByDescending(e => e.RegisteredAt)
            .ThenByDescending(e => e.EnrollmentId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 6. Check Student Exists
    // ==========================================

    public async Task<bool> StudentExistsAsync(
        int studentId,
        CancellationToken cancellationToken = default)
    {
        if (studentId <= 0)
        {
            return false;
        }

        return await _context.Students
            .AsNoTracking()
            .AnyAsync(
                s => s.StudentId == studentId,
                cancellationToken);
    }

    // ==========================================
    // 7. Check Course Section Exists
    // ==========================================

    public async Task<bool> SectionExistsAsync(
        int sectionId,
        CancellationToken cancellationToken = default)
    {
        if (sectionId <= 0)
        {
            return false;
        }

        return await _context.CourseSections
            .AsNoTracking()
            .AnyAsync(
                s => s.SectionId == sectionId,
                cancellationToken);
    }

    // ==========================================
    // 8. Get Course Section
    // ==========================================

    public async Task<CourseSection?> GetSectionAsync(
        int sectionId,
        CancellationToken cancellationToken = default)
    {
        if (sectionId <= 0)
        {
            return null;
        }

        return await _context.CourseSections
            .AsNoTracking()
            .FirstOrDefaultAsync(
                s => s.SectionId == sectionId,
                cancellationToken);
    }

    // ==========================================
    // 9. Check Active Duplicate Enrollment
    // ==========================================

    public async Task<bool> ActiveEnrollmentExistsAsync(
        int studentId,
        int sectionId,
        long? excludeEnrollmentId = null,
        CancellationToken cancellationToken = default)
    {
        if (studentId <= 0 || sectionId <= 0)
        {
            return false;
        }

        // Matches existing filtered unique index:
        // UX_Enrollment_StudentSection_Active
        // Registered / Completed

        return await _context.Enrollments
            .AsNoTracking()
            .AnyAsync(
                e =>
                    e.StudentId == studentId &&
                    e.SectionId == sectionId &&
                    (
                        e.RegistrationStatus == "Registered" ||
                        e.RegistrationStatus == "Completed"
                    ) &&
                    (
                        !excludeEnrollmentId.HasValue ||
                        e.EnrollmentId !=
                            excludeEnrollmentId.Value
                    ),
                cancellationToken);
    }

    // ==========================================
    // 10. Count Registered Students
    // ==========================================

    public async Task<int> CountRegisteredAsync(
        int sectionId,
        CancellationToken cancellationToken = default)
    {
        if (sectionId <= 0)
        {
            return 0;
        }

        // Only current Registered enrollments
        // are counted against Capacity.
        // Other business rules belong to Service.

        return await _context.Enrollments
            .AsNoTracking()
            .CountAsync(
                e =>
                    e.SectionId == sectionId &&
                    e.RegistrationStatus == "Registered",
                cancellationToken);
    }

    // ==========================================
    // 11. Get Registration Periods
    // ==========================================

    public async Task<IReadOnlyList<RegistrationPeriod>>
        GetRegistrationPeriodsAsync(
            int semesterId,
            CancellationToken cancellationToken = default)
    {
        if (semesterId <= 0)
        {
            return Array.Empty<RegistrationPeriod>();
        }

        return await _context.RegistrationPeriods
            .AsNoTracking()
            .Where(p => p.SemesterId == semesterId)
            .OrderBy(p => p.StartAt)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 12. Add Enrollment
    // ==========================================

    public async Task AddAsync(
        Enrollment enrollment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(enrollment);

        await _context.Enrollments.AddAsync(
            enrollment,
            cancellationToken);
    }

    // ==========================================
    // 13. Update Enrollment
    // ==========================================

    public void Update(Enrollment enrollment)
    {
        ArgumentNullException.ThrowIfNull(enrollment);

        _context.Enrollments.Update(enrollment);
    }
}
