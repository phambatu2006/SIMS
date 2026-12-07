using Microsoft.EntityFrameworkCore;
using SIMS.Application.Reporting;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Infrastructure.Repositories;

public sealed class AcademicReportQuery(SIMSDbContext context) : IAcademicReportQuery
{
    public async Task<AcademicReport> GetAsync(CancellationToken cancellationToken = default)
    {
        var faculties = await context.Faculties.AsNoTracking()
            .OrderBy(faculty => faculty.FacultyName).ThenBy(faculty => faculty.FacultyId)
            .Select(faculty => new { faculty.FacultyId, faculty.FacultyName })
            .ToListAsync(cancellationToken);

        var classes = await (
            from administrativeClass in context.AdministrativeClasses.AsNoTracking()
            join major in context.Majors.AsNoTracking() on administrativeClass.MajorId equals major.MajorId
            join faculty in context.Faculties.AsNoTracking() on major.FacultyId equals faculty.FacultyId
            orderby faculty.FacultyName, administrativeClass.ClassName, administrativeClass.ClassId
            select new { administrativeClass.ClassId, administrativeClass.ClassName, faculty.FacultyId, faculty.FacultyName })
            .ToListAsync(cancellationToken);

        var studentCounts = await context.Students.AsNoTracking()
            .GroupBy(student => student.ClassId)
            .Select(group => new { ClassId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.ClassId, row => row.Count, cancellationToken);

        var gradesByClass = await BuildScoreAggregates(context)
            .ToDictionaryAsync(row => row.ClassId, cancellationToken);

        var classResults = classes.Select(row =>
        {
            var scores = gradesByClass.GetValueOrDefault(row.ClassId);
            return new
            {
                row.FacultyId,
                ScoreSum = scores?.ScoreSum ?? 0m,
                Row = new AcademicReportRow(row.ClassName, row.FacultyName,
                    studentCounts.GetValueOrDefault(row.ClassId), scores?.ScoreCount ?? 0, scores?.Average)
            };
        }).ToList();

        var classesByFaculty = classResults.ToLookup(row => row.FacultyId);
        var facultyResults = faculties.Select(faculty =>
        {
            var rows = classesByFaculty[faculty.FacultyId];
            return Summarize(faculty.FacultyName, rows.Select(row => row.Row), rows.Sum(row => row.ScoreSum));
        }).ToList();

        var classRows = classResults.Select(row => row.Row).ToList();
        var total = Summarize("Total", classRows, classResults.Sum(row => row.ScoreSum));
        return new AcademicReport(total, facultyResults, classRows);
    }

    internal static IQueryable<ClassScoreAggregate> BuildScoreAggregates(SIMSDbContext context)
    {
        var publishedScores =
            from entry in context.GradeEntries.AsNoTracking()
            join sheet in context.GradeSheets.AsNoTracking() on entry.GradeSheetId equals sheet.GradeSheetId
            join enrollment in context.Enrollments.AsNoTracking() on entry.EnrollmentId equals enrollment.EnrollmentId
            join student in context.Students.AsNoTracking() on enrollment.StudentId equals student.StudentId
            join section in context.CourseSections.AsNoTracking() on sheet.SectionId equals section.SectionId
            join component in context.GradeComponents.AsNoTracking() on entry.ComponentId equals component.ComponentId
            where sheet.Status == "Published" && entry.Score.HasValue
                && enrollment.SectionId == sheet.SectionId && component.CourseId == section.CourseId
            select new { student.ClassId, Score = entry.Score.GetValueOrDefault() };

        return publishedScores.GroupBy(row => row.ClassId)
            .Select(group => new ClassScoreAggregate(
                group.Key, group.Count(), group.Sum(row => row.Score), group.Average(row => row.Score)));
    }

    private static AcademicReportRow Summarize(string name, IEnumerable<AcademicReportRow> rows, decimal scoreSum)
    {
        var students = 0;
        var scores = 0;
        foreach (var row in rows)
        {
            students += row.StudentCount;
            scores += row.PublishedScoreCount;
        }

        return new AcademicReportRow(name, null, students, scores, scores == 0 ? null : scoreSum / scores);
    }

    internal sealed record ClassScoreAggregate(int ClassId, int ScoreCount, decimal ScoreSum, decimal Average);
}
