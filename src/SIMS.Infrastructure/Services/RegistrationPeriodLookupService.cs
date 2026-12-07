
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Services;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Services;

public sealed class RegistrationPeriodLookupService
    : IRegistrationPeriodLookupService
{
    // ==========================================
    // 1. Dependency
    // ==========================================

    private readonly SIMSDbContext _context;

    public RegistrationPeriodLookupService(
        SIMSDbContext context)
    {
        _context = context ??
            throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 2. Get Semester Dropdown
    // ==========================================

    public async Task<IReadOnlyList<RegistrationPeriodSemesterItem>>
        GetSemestersAsync(
            CancellationToken cancellationToken = default)
    {
        var semesters = await _context.Semesters
            .AsNoTracking()
            .OrderByDescending(x => x.StartDate)
            .ThenByDescending(x => x.SemesterId)
            .Select(x => new
            {
                x.SemesterId,
                x.SemesterName,
                x.StartDate,
                x.EndDate
            })
            .ToListAsync(cancellationToken);

        return semesters
            .Select(x => new RegistrationPeriodSemesterItem(
                x.SemesterId,
                $"{x.SemesterName} " +
                $"({x.StartDate:dd/MM/yyyy} - " +
                $"{x.EndDate:dd/MM/yyyy})"))
            .ToList();
    }
}
