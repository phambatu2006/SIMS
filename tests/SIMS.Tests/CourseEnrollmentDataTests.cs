
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class CourseEnrollmentDataTests
{
    [Fact]
    public async Task CourseEnrollmentEntities_CanReadSeedData()
    {
        // Cấu hình kết nối database thử nghiệm.
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:SIMSConnection"] =
                    "Server=.\\SQLEXPRESS;" +
                    "Database=SIMSDB;" +
                    "Trusted_Connection=True;" +
                    "TrustServerCertificate=True;"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);

        await using var provider = services.BuildServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        // Đọc dữ liệu thực tế từ SQL Server.
        var courses = await db.Courses
            .AsNoTracking()
            .CountAsync();

        var semesters = await db.Semesters
            .AsNoTracking()
            .CountAsync();

        var registrationPeriods = await db.RegistrationPeriods
            .AsNoTracking()
            .CountAsync();

        var sections = await db.CourseSections
            .AsNoTracking()
            .CountAsync();

        var schedules = await db.ClassSchedules
            .AsNoTracking()
            .CountAsync();

        var enrollments = await db.Enrollments
            .AsNoTracking()
            .CountAsync();

        // Kiểm tra dữ liệu mẫu.
        Assert.True(courses >= 6);
        Assert.True(semesters >= 2);
        Assert.True(registrationPeriods >= 2);
        Assert.True(sections >= 6);
        Assert.True(schedules >= 1);
        Assert.True(enrollments >= 12);
    }
}
