
using SIMS.Application.Contracts.RegistrationPeriods;

namespace SIMS.Application.Interfaces.Services;

public interface IRegistrationPeriodService
{
    // ==========================================
    // 1. Get All
    // ==========================================

    Task<IReadOnlyList<RegistrationPeriodDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Get By ID
    // ==========================================

    Task<RegistrationPeriodDto?> GetByIdAsync(
        int registrationPeriodId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Search
    // ==========================================

    Task<IReadOnlyList<RegistrationPeriodDto>> SearchAsync(
        int? semesterId,
        string? status,
        string? keyword,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Create
    // ==========================================

    Task<RegistrationPeriodDto> CreateAsync(
        CreateRegistrationPeriodRequest request,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 5. Update Information
    // ==========================================

    Task<bool> UpdateAsync(
        UpdateRegistrationPeriodRequest request,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 6. Update Status
    // ==========================================

    Task<bool> UpdateStatusAsync(
        UpdateRegistrationPeriodStatusRequest request,
        CancellationToken cancellationToken = default);
}
