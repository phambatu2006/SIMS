
using SIMS.Domain.CourseEnrollment;

namespace SIMS.Application.Interfaces.Repositories;

public interface ICourseSectionRepository
{
    // ==========================================
    // 1. Get All Course Sections
    // ==========================================

    Task<IReadOnlyList<CourseSection>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Get Course Section By ID
    // ==========================================

    Task<CourseSection?> GetByIdAsync(
        int sectionId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Get Course Section By Code
    // ==========================================

    Task<CourseSection?> GetByCodeAsync(
        string sectionCode,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Search and Filter Course Sections
    // ==========================================

    Task<IReadOnlyList<CourseSection>> SearchAsync(
        string? keyword,
        int? courseId,
        int? semesterId,
        int? lecturerId,
        string? status,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 5. Check Duplicate Section Code
    // ==========================================

    Task<bool> CodeExistsAsync(
        string sectionCode,
        int? excludeSectionId = null,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 6. Check Course Exists
    // ==========================================

    Task<bool> CourseExistsAsync(
        int courseId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 7. Check Semester Exists
    // ==========================================

    Task<bool> SemesterExistsAsync(
        int semesterId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 8. Check Lecturer Exists
    // ==========================================

    Task<bool> LecturerExistsAsync(
        int lecturerId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 9. Add Course Section
    // ==========================================

    Task AddAsync(
        CourseSection section,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 10. Update Course Section
    // ==========================================

    void Update(CourseSection section);
}
