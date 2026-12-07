using Microsoft.EntityFrameworkCore;
using SIMS.Application.Contracts.AdministrativeClasses;
using SIMS.Application.Services;
using SIMS.Domain.IdentityAcademic;
using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;

namespace SIMS.Tests;

public sealed class AdministrativeClassDirectoryTests
{
    [Fact]
    public async Task DirectoryShowsActualMajorAndFacultyAndCountsOnlyStudentsInEachClass()
    {
        var options = new DbContextOptionsBuilder<SIMSDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var database = new SIMSDbContext(options);

        database.Faculties.AddRange(
            new Faculty { FacultyId = 1, FacultyName = "Computing" },
            new Faculty { FacultyId = 2, FacultyName = "Business" });
        database.Majors.AddRange(
            new Major { MajorId = 1, FacultyId = 1, MajorName = "Software Engineering" },
            new Major { MajorId = 2, FacultyId = 2, MajorName = "Business Administration" });
        database.AdministrativeClasses.AddRange(
            new AdministrativeClass { ClassId = 1, ClassName = "SE26A", MajorId = 1 },
            new AdministrativeClass { ClassId = 2, ClassName = "BA26A", MajorId = 2 },
            new AdministrativeClass { ClassId = 3, ClassName = "SE26B", MajorId = 1 });
        database.Students.AddRange(
            new Student { StudentCode = "S01", FullName = "Student A", Email = "s01@example.com", ClassId = 1, Status = "Active" },
            new Student { StudentCode = "S02", FullName = "Student B", Email = "s02@example.com", ClassId = 1, Status = "Graduated" },
            new Student { StudentCode = "S03", FullName = "Student C", Email = "s03@example.com", ClassId = 2, Status = "Active" });
        await database.SaveChangesAsync();

        var service = new AdministrativeClassService(new AdministrativeClassRepository(database));

        var directory = await service.GetDirectoryAsync();

        Assert.Equal<AdministrativeClassDirectoryRow>(
            [
                new(2, "BA26A", "Business Administration", "Business", 1),
                new(1, "SE26A", "Software Engineering", "Computing", 2),
                new(3, "SE26B", "Software Engineering", "Computing", 0)
            ],
            directory);
    }
}
