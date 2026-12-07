
using SIMS.Domain.IdentityAcademic;

namespace SIMS.Application.Interfaces.Repositories;

public interface IFacultyRepository
{
    // ==========================================
    // 1. Get All Faculties
    // ==========================================

    Task<IReadOnlyList<Faculty>> GetAllAsync(
        CancellationToken cancellationToken = default);

    // ==========================================
    // 2. Get Faculty By ID
    // ==========================================

    Task<Faculty?> GetByIdAsync(
        int facultyId,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 3. Search Faculties
    // ==========================================

    Task<IReadOnlyList<Faculty>> SearchAsync(
        string? keyword,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 4. Check Duplicate Faculty Name
    // ==========================================

    Task<bool> NameExistsAsync(
        string facultyName,
        int? excludeFacultyId = null,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 5. Add Faculty
    // ==========================================

    Task AddAsync(
        Faculty faculty,
        CancellationToken cancellationToken = default);

    // ==========================================
    // 6. Update Faculty
    // ==========================================

    void Update(Faculty faculty);
}
