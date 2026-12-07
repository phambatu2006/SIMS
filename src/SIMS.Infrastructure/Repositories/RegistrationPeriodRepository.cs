
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.CourseEnrollment;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class RegistrationPeriodRepository
    : IRegistrationPeriodRepository
{
    // ==========================================
    // 1. Dependency
    // ==========================================

    private readonly SIMSDbContext _context;

    public RegistrationPeriodRepository(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 2. Get All
    // ==========================================

    public async Task<IReadOnlyList<RegistrationPeriod>>
        GetAllAsync(
            CancellationToken cancellationToken = default)
    {
        return await _context.RegistrationPeriods
            .AsNoTracking()
            .OrderByDescending(x => x.StartAt)
            .ThenByDescending(x => x.RegistrationPeriodId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 3. Get By ID
    // ==========================================

    public Task<RegistrationPeriod?> GetByIdAsync(
        int registrationPeriodId,
        CancellationToken cancellationToken = default)
    {
        if (registrationPeriodId <= 0)
        {
            return Task.FromResult<RegistrationPeriod?>(
                null);
        }

        // No tracking is important:
        // the Service may read once before
        // locking and again after locking.
        // The second read must not reuse
        // a previously tracked Entity.

        return _context.RegistrationPeriods
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.RegistrationPeriodId
                    == registrationPeriodId,
                cancellationToken);
    }

    // ==========================================
    // 4. Search
    // ==========================================

    public async Task<IReadOnlyList<RegistrationPeriod>>
        SearchAsync(
            int? semesterId,
            string? status,
            string? keyword,
            CancellationToken cancellationToken = default)
    {
        var query = _context.RegistrationPeriods
            .AsNoTracking()
            .AsQueryable();

        if (semesterId.HasValue)
        {
            query = query.Where(x =>
                x.SemesterId == semesterId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus =
                status.Trim();

            query = query.Where(x =>
                x.Status == normalizedStatus);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var normalizedKeyword =
                keyword.Trim();

            query = query.Where(x =>
                x.PeriodName.Contains(
                    normalizedKeyword));
        }

        return await query
            .OrderByDescending(x => x.StartAt)
            .ThenByDescending(x => x.RegistrationPeriodId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 5. Semester Exists
    // ==========================================

    public Task<bool> SemesterExistsAsync(
        int semesterId,
        CancellationToken cancellationToken = default)
    {
        return _context.Semesters
            .AsNoTracking()
            .AnyAsync(
                x => x.SemesterId == semesterId,
                cancellationToken);
    }

    // ==========================================
    // 6. Check Time Overlap
    // ==========================================

    public Task<bool> HasOverlappingPeriodAsync(
        int semesterId,
        DateTime startAt,
        DateTime endAt,
        int? excludeRegistrationPeriodId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.RegistrationPeriods
            .AsNoTracking()
            .Where(x =>
                x.SemesterId == semesterId
                && x.StartAt < endAt
                && startAt < x.EndAt);

        if (excludeRegistrationPeriodId.HasValue)
        {
            var excludedId =
                excludeRegistrationPeriodId.Value;

            query = query.Where(x =>
                x.RegistrationPeriodId != excludedId);
        }

        return query.AnyAsync(
            cancellationToken);
    }

    // ==========================================
    // 7. Check Another Open Period
    // ==========================================

    public Task<bool> HasOtherOpenPeriodAsync(
        int semesterId,
        int? excludeRegistrationPeriodId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.RegistrationPeriods
            .AsNoTracking()
            .Where(x =>
                x.SemesterId == semesterId
                && x.Status == "Open");

        if (excludeRegistrationPeriodId.HasValue)
        {
            var excludedId =
                excludeRegistrationPeriodId.Value;

            query = query.Where(x =>
                x.RegistrationPeriodId != excludedId);
        }

        return query.AnyAsync(
            cancellationToken);
    }

    // ==========================================
    // 8. Add
    // ==========================================

    public async Task AddAsync(
        RegistrationPeriod registrationPeriod,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(
            registrationPeriod);

        await _context.RegistrationPeriods.AddAsync(
            registrationPeriod,
            cancellationToken);
    }

    // ==========================================
    // 9. Update
    // ==========================================

    public void Update(
        RegistrationPeriod registrationPeriod)
    {
        ArgumentNullException.ThrowIfNull(
            registrationPeriod);

        // Attach the detached Entity returned
        // by GetByIdAsync, then mark it Modified.

        _context.RegistrationPeriods.Update(
            registrationPeriod);
    }
}
