
using SIMS.Application.Contracts.Lecturers;

namespace SIMS.Application.Interfaces.Services;

public interface ILecturerService
{
    // ==========================================
    // 1. Get All Lecturers
    // ==========================================

    Task<IReadOnlyList<LecturerDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Get Lecturer By ID
    // ==========================================

    Task<LecturerDto?> GetByIdAsync(
        int lecturerId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Get Lecturer By Code
    // ==========================================

    Task<LecturerDto?> GetByCodeAsync(
        string lecturerCode,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Search and Filter
    // ==========================================

    Task<IReadOnlyList<LecturerDto>> SearchAsync(
        string? keyword,
        int? facultyId,
        string? status,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 5. Create Lecturer
    // ==========================================

    Task<LecturerDto> CreateAsync(
        CreateLecturerRequest request,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 6. Update Lecturer
    // ==========================================

    Task<bool> UpdateAsync(
        UpdateLecturerRequest request,
        CancellationToken cancellationToken = default);
}
