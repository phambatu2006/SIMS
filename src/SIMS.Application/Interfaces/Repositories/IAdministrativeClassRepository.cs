
using SIMS.Application.Contracts.AdministrativeClasses;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Application.Interfaces.Repositories;

public interface IAdministrativeClassRepository
{
    Task<IReadOnlyList<AdministrativeClassDirectoryRow>> GetDirectoryAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 1. Get All Administrative Classes
    // ==========================================

    Task<IReadOnlyList<AdministrativeClass>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Get Administrative Class By ID
    // ==========================================

    Task<AdministrativeClass?> GetByIdAsync(
        int classId,
        CancellationToken cancellationToken = default);
}
