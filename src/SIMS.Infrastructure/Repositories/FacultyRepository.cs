
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.IdentityAcademic;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class FacultyRepository : IFacultyRepository
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public FacultyRepository(SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(
                nameof(context));
    }

    // ==========================================
    // 3. Get All Faculties
    // ==========================================

    public async Task<IReadOnlyList<Faculty>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Faculties
            .AsNoTracking()
            .OrderBy(f => f.FacultyName)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 4. Get Faculty By ID
    // ==========================================

    public async Task<Faculty?> GetByIdAsync(
        int facultyId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Faculties
            .FirstOrDefaultAsync(
                f => f.FacultyId == facultyId,
                cancellationToken);
    }

    // ==========================================
    // 5. Search Faculties By Name
    // ==========================================

    public async Task<IReadOnlyList<Faculty>> SearchAsync(
        string? keyword,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Faculty> query = _context.Faculties
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var searchText = keyword.Trim();

            query = query.Where(f =>
                f.FacultyName.Contains(searchText));
        }

        return await query
            .OrderBy(f => f.FacultyName)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 6. Check Duplicate Faculty Name
    // ==========================================

    public async Task<bool> NameExistsAsync(
        string facultyName,
        int? excludeFacultyId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(facultyName);

        var normalizedName = facultyName.Trim();

        return await _context.Faculties
            .AsNoTracking()
            .AnyAsync(
                f => f.FacultyName == normalizedName &&
                     (!excludeFacultyId.HasValue ||
                      f.FacultyId != excludeFacultyId.Value),
                cancellationToken);
    }

    // ==========================================
    // 7. Add Faculty
    // ==========================================

    public async Task AddAsync(
        Faculty faculty,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(faculty);

        await _context.Faculties.AddAsync(
            faculty,
            cancellationToken);
    }

    // ==========================================
    // 8. Update Faculty
    // ==========================================

    public void Update(Faculty faculty)
    {
        ArgumentNullException.ThrowIfNull(faculty);

        _context.Faculties.Update(faculty);
    }
}
