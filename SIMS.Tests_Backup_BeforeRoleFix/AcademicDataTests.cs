
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class AcademicDataTests
{
    [Fact]
    public async Task AcademicEntities_CanReadSeedData()
    {
        // 1. Cấu hình database thử nghiệm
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

        // 2. Đăng ký Dependency Injection
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);

        await using var provider =
            services.BuildServiceProvider();

        await using var scope =
            provider.CreateAsyncScope();

        // 3. Lấy DbContext
        var dbContext = scope.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        // 4. Đọc dữ liệu từ SQL Server
        var facultyCount = await dbContext.Faculties
            .AsNoTracking()
            .CountAsync();

        var majorCount = await dbContext.Majors
            .AsNoTracking()
            .CountAsync();

        var studentCount = await dbContext.Students
            .AsNoTracking()
            .CountAsync();

        var lecturerCount = await dbContext.Lecturers
            .AsNoTracking()
            .CountAsync();

        var classCount = await dbContext.AdministrativeClasses
            .AsNoTracking()
            .CountAsync();

        // 5. Kiểm tra dữ liệu mẫu tồn tại
        Assert.True(facultyCount >= 2);
        Assert.True(majorCount >= 3);
        Assert.True(studentCount >= 8);
        Assert.True(lecturerCount >= 3);
        Assert.True(classCount >= 4);
    }
}
