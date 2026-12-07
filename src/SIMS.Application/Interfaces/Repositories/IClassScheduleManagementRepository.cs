using SIMS.Application.Contracts.Schedules;

namespace SIMS.Application.Interfaces.Repositories;

public interface IClassScheduleManagementRepository
{
    Task<IReadOnlyList<ClassScheduleDto>> GetAllAsync(CancellationToken ct = default);
    Task<ManageClassScheduleRequest?> GetForEditAsync(int id, CancellationToken ct = default);
    Task<int> CreateAsync(ManageClassScheduleRequest request, CancellationToken ct = default);
    Task<bool> UpdateAsync(ManageClassScheduleRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(int id, CancellationToken ct = default);
}
