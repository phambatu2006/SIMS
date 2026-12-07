
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Contracts.Accounts;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class LecturerAccountLinkRepository
    : ILecturerAccountLinkRepository
{
    private readonly SIMSDbContext _db;

    public LecturerAccountLinkRepository(
        SIMSDbContext db)
    {
        _db = db ??
            throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<AvailableLecturerProfileDto>>
        GetAvailableLecturersAsync(
            CancellationToken cancellationToken = default)
    {
        return await _db.Lecturers
            .AsNoTracking()
            .Where(lecturer =>
                !_db.UserAccounts.Any(account =>
                    account.LecturerId == lecturer.LecturerId))
            .OrderBy(lecturer => lecturer.LecturerCode)
            .Select(lecturer =>
                new AvailableLecturerProfileDto
                {
                    LecturerId = lecturer.LecturerId,
                    LecturerCode = lecturer.LecturerCode,
                    FullName = lecturer.FullName
                })
            .ToListAsync(cancellationToken);
    }

    public Task<bool> HasActiveLecturerRoleAsync(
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
                    role.RoleName == "Lecturer"),
                cancellationToken);
    }

    public Task<bool> LecturerExistsAsync(
        int lecturerId,
        CancellationToken cancellationToken = default)
    {
        return _db.Lecturers
            .AsNoTracking()
            .AnyAsync(lecturer =>
                lecturer.LecturerId == lecturerId,
                cancellationToken);
    }

    public Task<bool> LecturerAlreadyLinkedAsync(
        int lecturerId,
        CancellationToken cancellationToken = default)
    {
        return _db.UserAccounts
            .AsNoTracking()
            .AnyAsync(account =>
                account.LecturerId == lecturerId,
                cancellationToken);
    }
}
