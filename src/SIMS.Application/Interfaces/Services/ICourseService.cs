
using SIMS.Application.Contracts.Courses;

namespace SIMS.Application.Interfaces.Services;

public interface ICourseService
{
    // ==========================================
    // 1. Get All Courses
    // ==========================================

    Task<IReadOnlyList<CourseDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Get Course By ID
    // ==========================================

    Task<CourseDto?> GetByIdAsync(
        int courseId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Get Course By Code
    // ==========================================

    Task<CourseDto?> GetByCodeAsync(
        string courseCode,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Search Courses
    // ==========================================

    Task<IReadOnlyList<CourseDto>> SearchAsync(
        string? keyword,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 5. Create Course
    // ==========================================

    Task<CourseDto> CreateAsync(
        CreateCourseRequest request,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 6. Update Course
    // ==========================================

    Task<bool> UpdateAsync(
        UpdateCourseRequest request,
        CancellationToken cancellationToken = default);
}
