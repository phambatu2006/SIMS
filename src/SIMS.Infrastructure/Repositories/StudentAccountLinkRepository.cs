
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Contracts.Accounts;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class StudentAccountLinkRepository
    : IStudentAccountLinkRepository
{
    private readonly SIMSDbContext _db;

    public StudentAccountLinkRepository(
        SIMSDbContext db)
    {
        _db = db ??
            throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<AvailableStudentProfileDto>>
        GetAvailableStudentsAsync(
            CancellationToken cancellationToken = default)
    {
        return await _db.Students
            .AsNoTracking()
            .Where(student =>
                !_db.UserAccounts.Any(account =>
                    account.StudentId == student.StudentId))
            .OrderBy(student => student.StudentCode)
            .Select(student => new AvailableStudentProfileDto
            {
                StudentId = student.StudentId,
                StudentCode = student.StudentCode,
                FullName = student.FullName
            })
            .ToListAsync(cancellationToken);
    }

    public Task<bool> HasActiveStudentRoleAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        return _db.UserRoleAssignments
            .AsNoTracking()
            .AnyAsync(assignment =>
                assignment.UserId == userId &&
                assignment.Status == "Active" &&
                _db.Roles.Any(role =>
                    role.RoleId == assignment.RoleId &&
                    role.RoleName == "Student"),
                cancellationToken);
    }

    public Task<bool> StudentExistsAsync(
        int studentId,
        CancellationToken cancellationToken = default)
    {
        return _db.Students
            .AsNoTracking()
            .AnyAsync(student =>
                student.StudentId == studentId,
                cancellationToken);
    }

    public Task<bool> StudentAlreadyLinkedAsync(
        int studentId,
        CancellationToken cancellationToken = default)
    {
        return _db.UserAccounts
            .AsNoTracking()
            .AnyAsync(account =>
                account.StudentId == studentId,
                cancellationToken);
    }
}
