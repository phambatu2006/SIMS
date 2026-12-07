
using SIMS.Domain.CourseEnrollment;

namespace SIMS.Application.Interfaces.Repositories;

public interface IRegistrationPeriodRepository
{
    // ==========================================
    // 1. Get All Registration Periods
    // ==========================================

    Task<IReadOnlyList<RegistrationPeriod>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Get By ID
    // ==========================================

    Task<RegistrationPeriod?> GetByIdAsync(
        int registrationPeriodId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Search and Filter
    // ==========================================

    Task<IReadOnlyList<RegistrationPeriod>> SearchAsync(
        int? semesterId,
        string? status,
        string? keyword,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Check Semester Exists
    // ==========================================

    Task<bool> SemesterExistsAsync(
        int semesterId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 5. Check Overlapping Time Periods
    // ==========================================

    Task<bool> HasOverlappingPeriodAsync(
        int semesterId,
        DateTime startAt,
        DateTime endAt,
        int? excludeRegistrationPeriodId = null,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 6. Check Other Open Periods
    // ==========================================

    Task<bool> HasOtherOpenPeriodAsync(
        int semesterId,
        int? excludeRegistrationPeriodId = null,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 7. Add New Registration Period
    // ==========================================

    Task AddAsync(
        RegistrationPeriod registrationPeriod,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 8. Update Registration Period
    // ==========================================

    void Update(
        RegistrationPeriod registrationPeriod);
}
