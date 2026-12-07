
using SIMS.Application.Contracts.Common;
using SIMS.Application.Contracts.Students;
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Application.Interfaces.Repositories;

public interface IStudentRepository
{
    // ==========================================
    // 1. Read Operations
    // ==========================================

    Task<Student?> GetByIdAsync(
        int studentId,
        CancellationToken cancellationToken = default);

    Task<Student?> GetByCodeAsync(
        string studentCode,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Student>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Search & Filter Operations
    // ==========================================

    Task<IReadOnlyList<Student>> SearchAsync(
        StudentSearchRequest request,
        CancellationToken cancellationToken = default);

    Task<PaginatedList<Student>> GetPageAsync(
        StudentSearchRequest request,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Validation Queries
    // ==========================================

    Task<bool> EmailExistsAsync(
        string email,
        int? excludeStudentId = null,
        CancellationToken cancellationToken = default);

    Task<bool> ClassExistsAsync(
        int classId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Create Operation
    // ==========================================

    Task AddAsync(
        Student student,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 5. Update Operation
    // ==========================================

    void Update(Student student);

    // ==========================================
    // 6. Delete Operation
    // ==========================================

    void Remove(Student student);
}
