
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Contracts.AdministrativeClasses;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.IdentityAcademic;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class AdministrativeClassRepository
    : IAdministrativeClassRepository
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public AdministrativeClassRepository(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(nameof(context));
    }

    // ==========================================
    // 3. Get All Administrative Classes
    // ==========================================

    public async Task<IReadOnlyList<AdministrativeClass>>
        GetAllAsync(
            CancellationToken cancellationToken = default)
    {
        return await _context.AdministrativeClasses
            .AsNoTracking()
            .OrderBy(c => c.ClassName)
            .ThenBy(c => c.ClassId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AdministrativeClassDirectoryRow>> GetDirectoryAsync(
        CancellationToken cancellationToken = default)
    {
        var directory =
            from administrativeClass in _context.AdministrativeClasses.AsNoTracking()
            join major in _context.Majors on administrativeClass.MajorId equals major.MajorId
            join faculty in _context.Faculties on major.FacultyId equals faculty.FacultyId
            orderby administrativeClass.ClassName, administrativeClass.ClassId
            select new AdministrativeClassDirectoryRow(
                administrativeClass.ClassId,
                administrativeClass.ClassName,
                major.MajorName,
                faculty.FacultyName,
                _context.Students.Count(student => student.ClassId == administrativeClass.ClassId));

        return await directory.ToListAsync(cancellationToken);
    }

    // ==========================================
    // 4. Get Administrative Class By ID
    // ==========================================

    public async Task<AdministrativeClass?> GetByIdAsync(
        int classId,
        CancellationToken cancellationToken = default)
    {
        if (classId <= 0)
        {
            return null;
        }

        return await _context.AdministrativeClasses
            .AsNoTracking()
            .FirstOrDefaultAsync(
                c => c.ClassId == classId,
                cancellationToken);
    }
}
