
using Microsoft.EntityFrameworkCore;

using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class StudentPublishedGradeRepository
    : IStudentPublishedGradeRepository
{
    private readonly SIMSDbContext _context;

    public StudentPublishedGradeRepository(
        SIMSDbContext context)
    {
        _context = context
            ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<IReadOnlyList<StudentPublishedGradeDto>>
        GetPublishedGradesByUserIdAsync(
            int userId,
            CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            return Array.Empty<StudentPublishedGradeDto>();
        }

        var grades = await (
            from user in _context.UserAccounts.AsNoTracking()

            join enrollment in _context.Enrollments.AsNoTracking()
                on user.StudentId equals (int?)enrollment.StudentId

            join entry in _context.GradeEntries.AsNoTracking()
                on enrollment.EnrollmentId equals entry.EnrollmentId

            join sheet in _context.GradeSheets.AsNoTracking()
                on entry.GradeSheetId equals sheet.GradeSheetId

            join section in _context.CourseSections.AsNoTracking()
                on sheet.SectionId equals section.SectionId

            join component in _context.GradeComponents.AsNoTracking()
                on entry.ComponentId equals component.ComponentId

            where user.UserId == userId
                  && user.StudentId.HasValue
                  && enrollment.SectionId == sheet.SectionId
                  && component.CourseId == section.CourseId
                  && sheet.Status == "Published"

            orderby sheet.GradeSheetId,
                    component.ComponentId

            select new StudentPublishedGradeDto
            {
                GradeEntryId = entry.GradeEntryId,
                GradeSheetId = sheet.GradeSheetId,
                SectionId = sheet.SectionId,
                SectionCode = section.SectionCode,
                ComponentName = component.ComponentName,
                Weight = component.Weight,
                Score = entry.Score,
                PublishedAt = sheet.PublishedAt
            }
        ).ToListAsync(cancellationToken);

        return grades;
    }
}
