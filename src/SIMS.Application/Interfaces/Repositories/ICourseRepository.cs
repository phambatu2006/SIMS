
using SIMS.Domain.CourseEnrollment;

namespace SIMS.Application.Interfaces.Repositories;

public interface ICourseRepository
{
    // ==========================================
    // 1. Get All Courses
    // ==========================================

    Task<IReadOnlyList<Course>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Get Course By ID
    // ==========================================

    Task<Course?> GetByIdAsync(
        int courseId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Get Course By Code
    // ==========================================

    Task<Course?> GetByCodeAsync(
        string courseCode,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Search Courses
    // ==========================================

    Task<IReadOnlyList<Course>> SearchAsync(
        string? keyword,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 5. Check Duplicate Course Code
    // ==========================================

    Task<bool> CodeExistsAsync(
        string courseCode,
        int? excludeCourseId = null,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 6. Add Course
    // ==========================================

    Task AddAsync(
        Course course,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 7. Update Course
    // ==========================================

    void Update(Course course);
}
