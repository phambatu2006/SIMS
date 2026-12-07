
using SIMS.Application.Contracts.AdministrativeClasses;

namespace SIMS.Application.Interfaces.Services;

public interface IAdministrativeClassService
{
    Task<IReadOnlyList<AdministrativeClassDirectoryRow>> GetDirectoryAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 1. Get All Administrative Classes
    // ==========================================

    Task<IReadOnlyList<AdministrativeClassDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Get Administrative Class By ID
    // ==========================================

    Task<AdministrativeClassDto?> GetByIdAsync(
        int classId,
        CancellationToken cancellationToken = default);
}
