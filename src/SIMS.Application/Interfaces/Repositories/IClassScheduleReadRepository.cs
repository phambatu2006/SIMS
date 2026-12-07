using SIMS.Application.Contracts.Schedules;

namespace SIMS.Application.Interfaces.Repositories;

public interface IClassScheduleReadRepository
{
    Task<IReadOnlyList<ClassScheduleDto>> GetBySectionIdsAsync(
        IReadOnlyCollection<int> sectionIds,
        CancellationToken cancellationToken = default);
}
