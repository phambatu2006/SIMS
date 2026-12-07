
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class CourseEnrollmentRelationshipsTests
{
    [Fact]
    public async Task CourseEnrollment_HasValidForeignKeyRelationships()
    {
        // 1. Cấu hình kết nối SQL Server.
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:SIMSConnection"] =
                        "Server=.\\SQLEXPRESS;" +
                        "Database=SIMSDB;" +
                        "Trusted_Connection=True;" +
                        "TrustServerCertificate=True;"
                })
            .Build();

        // 2. Khởi tạo Dependency Injection.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);

        await using var provider =
            services.BuildServiceProvider();

        await using var scope =
            provider.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        // 3. RegistrationPeriod -> Semester
        var invalidPeriods = await db.RegistrationPeriods
            .AsNoTracking()
            .CountAsync(r => !db.Semesters
                .Any(s => s.SemesterId == r.SemesterId));

        // 4. CourseSection -> Course
        var invalidSectionCourses = await db.CourseSections
            .AsNoTracking()
            .CountAsync(s => !db.Courses
                .Any(c => c.CourseId == s.CourseId));

        // 5. CourseSection -> Semester
        var invalidSectionSemesters = await db.CourseSections
            .AsNoTracking()
            .CountAsync(s => !db.Semesters
                .Any(x => x.SemesterId == s.SemesterId));

        // 6. CourseSection -> Lecturer
        var invalidSectionLecturers = await db.CourseSections
            .AsNoTracking()
            .CountAsync(s => !db.Lecturers
                .Any(l => l.LecturerId == s.LecturerId));

        // 7. ClassSchedule -> CourseSection
        var invalidSchedules = await db.ClassSchedules
            .AsNoTracking()
            .CountAsync(s => !db.CourseSections
                .Any(c => c.SectionId == s.SectionId));

        // 8. Enrollment -> Student
        var invalidEnrollmentStudents = await db.Enrollments
            .AsNoTracking()
            .CountAsync(e => !db.Students
                .Any(s => s.StudentId == e.StudentId));

        // 9. Enrollment -> CourseSection
        var invalidEnrollmentSections = await db.Enrollments
            .AsNoTracking()
            .CountAsync(e => !db.CourseSections
                .Any(s => s.SectionId == e.SectionId));

        // 10. Tất cả khóa ngoại phải hợp lệ.
        Assert.Equal(0, invalidPeriods);
        Assert.Equal(0, invalidSectionCourses);
        Assert.Equal(0, invalidSectionSemesters);
        Assert.Equal(0, invalidSectionLecturers);
        Assert.Equal(0, invalidSchedules);
        Assert.Equal(0, invalidEnrollmentStudents);
        Assert.Equal(0, invalidEnrollmentSections);
    }
}
