
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Contracts.Common;
using SIMS.Application.Contracts.Students;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.IdentityAcademic;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class StudentRepository : IStudentRepository
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly SIMSDbContext _context;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public StudentRepository(SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(nameof(context));
    }

    // ==========================================
    // 3. Get Student By ID
    // ==========================================

    public async Task<Student?> GetByIdAsync(
        int studentId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Students
            .FirstOrDefaultAsync(
                s => s.StudentId == studentId,
                cancellationToken);
    }

    // ==========================================
    // 4. Get Student By Code
    // ==========================================

    public async Task<Student?> GetByCodeAsync(
        string studentCode,
        CancellationToken cancellationToken = default)
    {
        return await _context.Students
            .FirstOrDefaultAsync(
                s => s.StudentCode == studentCode,
                cancellationToken);
    }

    // ==========================================
    // 5. Get All Students
    // ==========================================

    public async Task<IReadOnlyList<Student>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Students
            .AsNoTracking()
            .OrderBy(s => s.StudentId)
            .ToListAsync(cancellationToken);
    }

    // ==========================================
    // 6. Search & Filter Students
    // ==========================================

    public async Task<IReadOnlyList<Student>> SearchAsync(
        StudentSearchRequest request,
        CancellationToken cancellationToken = default)
    {
        return await BuildSearchQuery(request)
            .OrderBy(student => student.StudentId)
            .ToListAsync(cancellationToken);
    }

    public async Task<PaginatedList<Student>> GetPageAsync(
        StudentSearchRequest request,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);

        var query = BuildSearchQuery(request);
        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = PaginatedList<Student>.GetPageCount(totalCount, pageSize);
        pageNumber = Math.Clamp(pageNumber, 1, Math.Max(1, totalPages));

        var students = await query
            .OrderBy(student => student.StudentId)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PaginatedList<Student>(students, totalCount, pageNumber, pageSize);
    }

    private IQueryable<Student> BuildSearchQuery(StudentSearchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Step 1: Start a read-only database query.
        IQueryable<Student> query = _context.Students
            .AsNoTracking();

        // ======================================
        // Step 2: Search by Keyword
        // ======================================

        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();

            query = query.Where(s =>
                s.StudentCode.Contains(keyword) ||
                s.FullName.Contains(keyword) ||
                s.Email.Contains(keyword));
        }

        // ======================================
        // Step 3: Filter by Administrative Class
        // ======================================

        if (request.ClassId.HasValue)
        {
            var classId = request.ClassId.Value;

            query = query.Where(s =>
                s.ClassId == classId);
        }

        // ======================================
        // Step 4: Filter by Student Status
        // ======================================

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var status = request.Status.Trim();

            query = query.Where(s =>
                s.Status == status);
        }

        return query;
    }

    // ==========================================
    // 7. Check Email Exists
    // ==========================================

    public async Task<bool> EmailExistsAsync(
        string email,
        int? excludeStudentId = null,
        CancellationToken cancellationToken = default)
    {
        return await _context.Students
            .AsNoTracking()
            .AnyAsync(
                s => s.Email == email &&
                     (!excludeStudentId.HasValue ||
                      s.StudentId != excludeStudentId.Value),
                cancellationToken);
    }

    // ==========================================
    // 8. Check Administrative Class Exists
    // ==========================================

    public async Task<bool> ClassExistsAsync(
        int classId,
        CancellationToken cancellationToken = default)
    {
        return await _context.AdministrativeClasses
            .AsNoTracking()
            .AnyAsync(
                c => c.ClassId == classId,
                cancellationToken);
    }

    // ==========================================
    // 9. Add Student
    // ==========================================

    public async Task AddAsync(
        Student student,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(student);

        await _context.Students.AddAsync(
            student,
            cancellationToken);
    }

    // ==========================================
    // 10. Update Student
    // ==========================================

    public void Update(Student student)
    {
        ArgumentNullException.ThrowIfNull(student);

        _context.Students.Update(student);
    }

    // ==========================================
    // 11. Remove Student
    // ==========================================

    public void Remove(Student student)
    {
        ArgumentNullException.ThrowIfNull(student);

        _context.Students.Remove(student);
    }
}
