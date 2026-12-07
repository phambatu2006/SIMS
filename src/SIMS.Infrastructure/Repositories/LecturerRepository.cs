
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.IdentityAcademic;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class LecturerRepository : ILecturerRepository
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public LecturerRepository(SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 3. Get Lecturer By ID
    // ==========================================

    public async Task<Lecturer?> GetByIdAsync(
        int lecturerId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Lecturers
            .FirstOrDefaultAsync(
                l => l.LecturerId == lecturerId,
                cancellationToken);
    }

    // ==========================================
    // 4. Get Lecturer By Code
    // ==========================================

    public async Task<Lecturer?> GetByCodeAsync(
        string lecturerCode,
        CancellationToken cancellationToken = default)
    {
        return await _context.Lecturers
            .FirstOrDefaultAsync(
                l => l.LecturerCode == lecturerCode,
                cancellationToken);
    }

    // ==========================================
    // 5. Get All Lecturers
    // ==========================================

    public async Task<IReadOnlyList<Lecturer>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Lecturers
            .AsNoTracking()
            .OrderBy(l => l.LecturerId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 6. Search and Filter Lecturers
    // ==========================================

    public async Task<IReadOnlyList<Lecturer>> SearchAsync(
        string? keyword,
        int? facultyId,
        string? status,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Lecturer> query = _context.Lecturers
            .AsNoTracking();

        // Search by lecturer code, name or email.
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var searchTerm = keyword.Trim();

            query = query.Where(l =>
                l.LecturerCode.Contains(searchTerm) ||
                l.FullName.Contains(searchTerm) ||
                l.Email.Contains(searchTerm));
        }

        // Filter by faculty.
        if (facultyId.HasValue)
        {
            query = query.Where(l =>
                l.FacultyId == facultyId.Value);
        }

        // Filter by lecturer status.
        if (!string.IsNullOrWhiteSpace(status))
        {
            var selectedStatus = status.Trim();

            query = query.Where(l =>
                l.Status == selectedStatus);
        }

        // Sort and execute.
        return await query
            .OrderBy(l => l.LecturerId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 7. Check Lecturer Code Exists
    // ==========================================

    public async Task<bool> CodeExistsAsync(
        string lecturerCode,
        int? excludeLecturerId = null,
        CancellationToken cancellationToken = default)
    {
        return await _context.Lecturers
            .AsNoTracking()
            .AnyAsync(
                l => l.LecturerCode == lecturerCode &&
                    (!excludeLecturerId.HasValue ||
                     l.LecturerId != excludeLecturerId.Value),
                cancellationToken);
    }

    // ==========================================
    // 8. Check Email Exists
    // ==========================================

    public async Task<bool> EmailExistsAsync(
        string email,
        int? excludeLecturerId = null,
        CancellationToken cancellationToken = default)
    {
        return await _context.Lecturers
            .AsNoTracking()
            .AnyAsync(
                l => l.Email == email &&
                    (!excludeLecturerId.HasValue ||
                     l.LecturerId != excludeLecturerId.Value),
                cancellationToken);
    }

    // ==========================================
    // 9. Check Faculty Exists
    // ==========================================

    public async Task<bool> FacultyExistsAsync(
        int facultyId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Faculties
            .AsNoTracking()
            .AnyAsync(
                f => f.FacultyId == facultyId,
                cancellationToken);
    }

    // ==========================================
    // 10. Add Lecturer
    // ==========================================

    public async Task AddAsync(
        Lecturer lecturer,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lecturer);

        await _context.Lecturers.AddAsync(
            lecturer,
            cancellationToken);
    }

    // ==========================================
    // 11. Update Lecturer
    // ==========================================

    public void Update(Lecturer lecturer)
    {
        ArgumentNullException.ThrowIfNull(lecturer);

        _context.Lecturers.Update(lecturer);
    }

    // ==========================================
    // 12. Remove Lecturer
    // ==========================================

    public void Remove(Lecturer lecturer)
    {
        ArgumentNullException.ThrowIfNull(lecturer);

        _context.Lecturers.Remove(lecturer);
    }
}
