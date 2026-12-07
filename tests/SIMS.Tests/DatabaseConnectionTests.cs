
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class DatabaseConnectionTests
{
    [Fact]
    public async Task SIMSDbContext_CanConnectToDatabase()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:SIMSConnection"] =
                    "Server=.\\SQLEXPRESS;Database=SIMSDB;Trusted_Connection=True;TrustServerCertificate=True;"
            })
            .Build();

        var services = new ServiceCollection();

        services.AddInfrastructure(configuration);

        await using var provider = services.BuildServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        bool canConnect = await dbContext.Database.CanConnectAsync();

        Assert.True(canConnect,
            "Cannot connect to SQL Server database SIMSDB.");
    }
}
