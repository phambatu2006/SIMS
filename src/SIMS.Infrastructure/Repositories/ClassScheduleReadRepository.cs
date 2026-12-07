using Microsoft.EntityFrameworkCore;
using SIMS.Application.Contracts.Schedules;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class ClassScheduleReadRepository : IClassScheduleReadRepository
{
    private readonly SIMSDbContext _db;

    public ClassScheduleReadRepository(SIMSDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<ClassScheduleDto>> GetBySectionIdsAsync(
        IReadOnlyCollection<int> sectionIds,
        CancellationToken cancellationToken = default)
    {
        if (sectionIds == null || sectionIds.Count == 0)
            return Array.Empty<ClassScheduleDto>();

        var ids = sectionIds.Distinct().ToArray();
        return await _db.ClassSchedules.AsNoTracking()
            .Where(x => ids.Contains(x.SectionId))
            .OrderBy(x => x.DayOfWeek)
            .ThenBy(x => x.StartTime)
            .Select(x => new ClassScheduleDto
            {
                ScheduleId = x.ScheduleId,
                SectionId = x.SectionId,
                DayOfWeek = x.DayOfWeek,
                StartTime = x.StartTime,
                EndTime = x.EndTime,
                Room = x.Room
            }).ToListAsync(cancellationToken);
    }
}
