
using SIMS.Application.Contracts.Faculties;

namespace SIMS.Application.Interfaces.Services;

public interface IFacultyService
{
    // ==========================================
    // 1. Get All Faculties
    // ==========================================

    Task<IReadOnlyList<FacultyDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Get Faculty By ID
    // ==========================================

    Task<FacultyDto?> GetByIdAsync(
        int facultyId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Search Faculties
    // ==========================================

    Task<IReadOnlyList<FacultyDto>> SearchAsync(
        string? keyword,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Create Faculty
    // ==========================================

    Task<FacultyDto> CreateAsync(
        CreateFacultyRequest request,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 5. Update Faculty
    // ==========================================

    Task<bool> UpdateAsync(
        UpdateFacultyRequest request,
        CancellationToken cancellationToken = default);
}
