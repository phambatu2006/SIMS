using System.ComponentModel.DataAnnotations;
using System.Data;
using Microsoft.EntityFrameworkCore;
using SIMS.Application.Contracts.Schedules;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Domain.CourseEnrollment;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class ClassScheduleManagementRepository : IClassScheduleManagementRepository
{
    private readonly SIMSDbContext _db;

    public ClassScheduleManagementRepository(SIMSDbContext db)
        => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<IReadOnlyList<ClassScheduleDto>> GetAllAsync(CancellationToken ct = default)
        => await _db.ClassSchedules.AsNoTracking()
            .OrderBy(x => x.SectionId).ThenBy(x => x.DayOfWeek).ThenBy(x => x.StartTime)
            .Select(x => new ClassScheduleDto
            {
                ScheduleId = x.ScheduleId,
                SectionId = x.SectionId,
                DayOfWeek = x.DayOfWeek,
                StartTime = x.StartTime,
                EndTime = x.EndTime,
                Room = x.Room
            }).ToListAsync(ct);

    public async Task<ManageClassScheduleRequest?> GetForEditAsync(int id, CancellationToken ct = default)
        => await _db.ClassSchedules.AsNoTracking().Where(x => x.ScheduleId == id)
            .Select(x => new ManageClassScheduleRequest
            {
                ScheduleId = x.ScheduleId,
                SectionId = x.SectionId,
                DayOfWeek = x.DayOfWeek,
                StartTime = x.StartTime,
                EndTime = x.EndTime,
                Room = x.Room
            }).FirstOrDefaultAsync(ct);

    public async Task<int> CreateAsync(ManageClassScheduleRequest request, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await EnsureNoConflictAsync(request, 0, ct);
        var entity = new ClassSchedule
        {
            SectionId = request.SectionId,
            DayOfWeek = (byte)request.DayOfWeek,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            Room = request.Room.Trim()
        };
        _db.ClassSchedules.Add(entity);
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return entity.ScheduleId;
    }

    public async Task<bool> UpdateAsync(ManageClassScheduleRequest request, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var entity = await _db.ClassSchedules.FirstOrDefaultAsync(x => x.ScheduleId == request.ScheduleId, ct);
        if (entity is null) return false;
        await EnsureNoConflictAsync(request, entity.ScheduleId, ct);
        entity.SectionId = request.SectionId;
        entity.DayOfWeek = (byte)request.DayOfWeek;
        entity.StartTime = request.StartTime;
        entity.EndTime = request.EndTime;
        entity.Room = request.Room.Trim();
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        var entity = await _db.ClassSchedules.FirstOrDefaultAsync(x => x.ScheduleId == id, ct);
        if (entity is null) return false;
        _db.ClassSchedules.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return true;
    }

    private async Task EnsureNoConflictAsync(ManageClassScheduleRequest request, int exceptId, CancellationToken ct)
    {
        var selected = await _db.CourseSections.AsNoTracking()
            .FirstOrDefaultAsync(x => x.SectionId == request.SectionId, ct);
        if (selected is null) throw new ValidationException("Course section does not exist.");

        var room = request.Room.Trim().ToUpper();
        var overlapping = await (
            from s in _db.ClassSchedules.AsNoTracking()
            join cs in _db.CourseSections.AsNoTracking() on s.SectionId equals cs.SectionId
            where s.ScheduleId != exceptId
                && s.DayOfWeek == (byte)request.DayOfWeek
                && s.StartTime < request.EndTime && request.StartTime < s.EndTime
                && cs.SemesterId == selected.SemesterId
                && (s.SectionId == request.SectionId
                    || s.Room.ToUpper() == room
                    || cs.LecturerId == selected.LecturerId)
            select new { s.SectionId, s.Room, cs.LecturerId }
        ).FirstOrDefaultAsync(ct);

        if (overlapping is not null)
        {
            if (overlapping.SectionId == request.SectionId)
                throw new ValidationException("This section already has an overlapping class time.");
            if (string.Equals(overlapping.Room.Trim(), request.Room.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new ValidationException("The room is already occupied at that time in this semester.");
            throw new ValidationException("The lecturer already teaches another class at that time in this semester.");
        }
    }
}
