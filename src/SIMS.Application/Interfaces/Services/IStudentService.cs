
using SIMS.Application.Contracts.Common;
using SIMS.Application.Contracts.Students;

namespace SIMS.Application.Interfaces.Services;

public interface IStudentService
{
    // ==========================================
    // 1. Get All Students
    // ==========================================

    Task<IReadOnlyList<StudentDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Get Student By ID
    // ==========================================

    Task<StudentDto?> GetByIdAsync(
        int studentId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Get Student By Code
    // ==========================================

    Task<StudentDto?> GetByCodeAsync(
        string studentCode,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Search & Filter Students
    // ==========================================

    Task<IReadOnlyList<StudentDto>> SearchAsync(
        StudentSearchRequest request,
        CancellationToken cancellationToken = default);

    Task<PaginatedList<StudentDto>> GetPageAsync(
        StudentSearchRequest request,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 5. Create Student
    // ==========================================

    Task<StudentDto> CreateAsync(
        CreateStudentRequest request,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 6. Update Student
    // ==========================================

    Task<bool> UpdateAsync(
        UpdateStudentRequest request,
        CancellationToken cancellationToken = default);
}
