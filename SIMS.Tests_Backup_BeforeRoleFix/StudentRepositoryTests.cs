
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class StudentRepositoryTests
{
    private static ServiceProvider CreateProvider()
    {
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

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddInfrastructure(configuration);

        return services.BuildServiceProvider(
            validateScopes: true);
    }

    [Fact]
    public async Task Repository_And_UnitOfWork_AreRegistered()
    {
        await using var provider = CreateProvider();

        await using var scope =
            provider.CreateAsyncScope();

        var repository = scope.ServiceProvider
            .GetRequiredService<IStudentRepository>();

        var unitOfWork = scope.ServiceProvider
            .GetRequiredService<IUnitOfWork>();

        Assert.NotNull(repository);
        Assert.NotNull(unitOfWork);
    }

    [Fact]
    public async Task Repository_And_UnitOfWork_AreScoped()
    {
        await using var provider = CreateProvider();

        await using var scope1 =
            provider.CreateAsyncScope();

        var repository1 = scope1.ServiceProvider
            .GetRequiredService<IStudentRepository>();

        var unitOfWork1 = scope1.ServiceProvider
            .GetRequiredService<IUnitOfWork>();

        var db1 = scope1.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        Assert.Same(
            repository1,
            scope1.ServiceProvider
                .GetRequiredService<IStudentRepository>());

        Assert.Same(
            unitOfWork1,
            scope1.ServiceProvider
                .GetRequiredService<IUnitOfWork>());

        Assert.Same(
            db1,
            scope1.ServiceProvider
                .GetRequiredService<SIMSDbContext>());

        await using var scope2 =
            provider.CreateAsyncScope();

        var db2 = scope2.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        Assert.NotSame(db1, db2);
    }

    [Fact]
    public async Task Repository_CanReadStudents()
    {
        await using var provider = CreateProvider();

        await using var scope =
            provider.CreateAsyncScope();

        var repository = scope.ServiceProvider
            .GetRequiredService<IStudentRepository>();

        var db = scope.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        Assert.True(
            await db.Database.CanConnectAsync());

        var students = await repository.GetAllAsync();

        Assert.NotEmpty(students);

        foreach (var student in students)
        {
            Assert.True(student.StudentId > 0);
            Assert.False(
                string.IsNullOrWhiteSpace(
                    student.StudentCode));
        }

        var firstStudent = students.First();

        var byId = await repository.GetByIdAsync(
            firstStudent.StudentId);

        var byCode = await repository.GetByCodeAsync(
            firstStudent.StudentCode);

        Assert.NotNull(byId);
        Assert.NotNull(byCode);

        Assert.Equal(
            firstStudent.StudentId,
            byId!.StudentId);

        Assert.Equal(
            firstStudent.StudentCode,
            byCode!.StudentCode);
    }
}
