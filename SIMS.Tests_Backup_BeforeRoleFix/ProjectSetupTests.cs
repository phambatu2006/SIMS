using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SIMS.Application;
using SIMS.Infrastructure;
using System.Xml.Linq;
using Microsoft.Extensions.Configuration;

namespace SIMS.Tests;

public sealed class ProjectSetupTests
{
    [Fact]
    public async Task CompositionRoot_ResolvesHealthService()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder()
    .AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["ConnectionStrings:SIMSConnection"] =
            "Server=.\\SQLEXPRESS;Database=SIMSDB;Trusted_Connection=True;TrustServerCertificate=True;"
    })
    .Build();

        services.AddInfrastructure(configuration);
        await using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        var report = await provider.GetRequiredService<HealthCheckService>()
            .CheckHealthAsync();

        Assert.Equal(HealthStatus.Healthy, report.Status);
        Assert.Empty(report.Entries); // No database readiness check exists in phase 1.
    }

    [Theory]
    [InlineData("Domain", new string[0])]
    [InlineData("Application", new[] { "SIMS.Domain" })]
    [InlineData("Infrastructure", new[] { "SIMS.Application", "SIMS.Domain" })]
    [InlineData("Web", new[] { "SIMS.Application", "SIMS.Infrastructure" })]
    public void ProjectReferences_FollowPackageDiagram(string layer, string[] expected)
    {
        var root = FindSolutionRoot();
        var document = XDocument.Load(Path.Combine(root, "src", $"SIMS.{layer}", $"SIMS.{layer}.csproj"));
        var actual = document.Descendants("ProjectReference")
            .Select(element => Path.GetFileNameWithoutExtension(
                element.Attribute("Include")!.Value.Replace('\\', Path.DirectorySeparatorChar)))
            .OrderBy(name => name).ToArray();

        Assert.Equal(expected.OrderBy(name => name).ToArray(), actual);
    }

    private static string FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "SIMS.sln")))
                return directory.FullName;
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("SIMS.sln was not found.");
    }
}
