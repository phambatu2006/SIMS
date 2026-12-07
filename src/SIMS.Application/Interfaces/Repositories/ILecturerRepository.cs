
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Application.Interfaces.Repositories;

public interface ILecturerRepository
{
    // ==========================================
    // 1. Read Operations
    // ==========================================

    Task<Lecturer?> GetByIdAsync(
        int lecturerId,
        CancellationToken cancellationToken = default);

    Task<Lecturer?> GetByCodeAsync(
        string lecturerCode,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Lecturer>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Search and Filter Operations
    // ==========================================

    Task<IReadOnlyList<Lecturer>> SearchAsync(
        string? keyword,
        int? facultyId,
        string? status,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Validation Queries
    // ==========================================

    Task<bool> CodeExistsAsync(
        string lecturerCode,
        int? excludeLecturerId = null,
        CancellationToken cancellationToken = default);

    Task<bool> EmailExistsAsync(
        string email,
        int? excludeLecturerId = null,
        CancellationToken cancellationToken = default);

    Task<bool> FacultyExistsAsync(
        int facultyId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Create Operation
    // ==========================================

    Task AddAsync(
        Lecturer lecturer,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 5. Update Operation
    // ==========================================

    void Update(Lecturer lecturer);

    // ==========================================
    // 6. Delete Operation
    // ==========================================

    void Remove(Lecturer lecturer);
}
