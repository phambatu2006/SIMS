
using SIMS.Application.Contracts.CourseSections;

namespace SIMS.Application.Interfaces.Services;

public interface ICourseSectionService
{
    // ==========================================
    // 1. Get All Course Sections
    // ==========================================

    Task<IReadOnlyList<CourseSectionDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Get Course Section By ID
    // ==========================================

    Task<CourseSectionDto?> GetByIdAsync(
        int sectionId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Get Course Section By Code
    // ==========================================

    Task<CourseSectionDto?> GetByCodeAsync(
        string sectionCode,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Search and Filter Course Sections
    // ==========================================

    Task<IReadOnlyList<CourseSectionDto>> SearchAsync(
        string? keyword,
        int? courseId,
        int? semesterId,
        int? lecturerId,
        string? status,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 5. Create Course Section
    // ==========================================

    Task<CourseSectionDto> CreateAsync(
        CreateCourseSectionRequest request,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 6. Update Course Section
    // ==========================================

    Task<bool> UpdateAsync(
        UpdateCourseSectionRequest request,
        CancellationToken cancellationToken = default);
}
