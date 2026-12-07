
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class AcademicRelationshipsTests
{
    [Fact]
    public async Task AcademicEntities_HaveValidRelationships()
    {
        // Cấu hình database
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

        // 1. Kiểm tra Major -> Faculty
        var invalidMajors = await db.Majors
            .AsNoTracking()
            .CountAsync(m => !db.Faculties
                .Any(f => f.FacultyId == m.FacultyId));

        // 2. Kiểm tra AdministrativeClass -> Major
        var invalidClasses = await db.AdministrativeClasses
            .AsNoTracking()
            .CountAsync(c => !db.Majors
                .Any(m => m.MajorId == c.MajorId));

        // 3. Kiểm tra Student -> AdministrativeClass
        var invalidStudents = await db.Students
            .AsNoTracking()
            .CountAsync(s => !db.AdministrativeClasses
                .Any(c => c.ClassId == s.ClassId));

        // 4. Kiểm tra Lecturer -> Faculty
        var invalidLecturers = await db.Lecturers
            .AsNoTracking()
            .CountAsync(l => !db.Faculties
                .Any(f => f.FacultyId == l.FacultyId));

        Assert.Equal(0, invalidMajors);
        Assert.Equal(0, invalidClasses);
        Assert.Equal(0, invalidStudents);
        Assert.Equal(0, invalidLecturers);
    }
}
