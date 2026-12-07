
using SIMS.Domain.CourseEnrollment;

namespace SIMS.Application.Interfaces.Repositories;

public interface IEnrollmentRepository
{
    // ==========================================
    // 1. Get All Enrollments
    // ==========================================

    Task<IReadOnlyList<Enrollment>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Get Enrollment By ID
    // ==========================================

    Task<Enrollment?> GetByIdAsync(
        long enrollmentId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Search and Filter Enrollments
    // ==========================================

    Task<IReadOnlyList<Enrollment>> SearchAsync(
        int? studentId,
        int? sectionId,
        string? status,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Check Student Exists
    // ==========================================

    Task<bool> StudentExistsAsync(
        int studentId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 5. Check Course Section Exists
    // ==========================================

    Task<bool> SectionExistsAsync(
        int sectionId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 6. Get Course Section
    // ==========================================

    Task<CourseSection?> GetSectionAsync(
        int sectionId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 7. Check Active Duplicate
    // ==========================================

    Task<bool> ActiveEnrollmentExistsAsync(
        int studentId,
        int sectionId,
        long? excludeEnrollmentId = null,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 8. Count Registered Students
    // ==========================================

    Task<int> CountRegisteredAsync(
        int sectionId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 9. Get Registration Periods
    // ==========================================

    Task<IReadOnlyList<RegistrationPeriod>>
        GetRegistrationPeriodsAsync(
            int semesterId,
            CancellationToken cancellationToken = default);

    // ==========================================
    // 10. Add Enrollment
    // ==========================================

    Task AddAsync(
        Enrollment enrollment,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 11. Update Enrollment
    // ==========================================

    void Update(Enrollment enrollment);
}
