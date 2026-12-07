using System.IO.Compression;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Xml.Linq;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SIMS.Application.Authorization;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Reporting;
using SIMS.Domain.CourseEnrollment;
using SIMS.Domain.Grading;
using SIMS.Domain.IdentityAcademic;
using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;
using SIMS.Web.Controllers;

namespace SIMS.Tests;

public sealed class AcademicReportTests
{
    private static readonly string[] ReportPermissions = [StudentPermissions.View, GradePermissions.View];

    [Fact]
    public void PublishedScoreGrouping_TranslatesToSqlServer()
    {
        var options = new DbContextOptionsBuilder<SIMSDbContext>()
            .UseSqlServer("Server=localhost;Database=SIMSDB;Integrated Security=true").Options;
        using var database = new SIMSDbContext(options);

        var sql = AcademicReportQuery.BuildScoreAggregates(database).ToQueryString();

        Assert.Contains("GROUP BY", sql);
        Assert.Contains("COUNT(*)", sql);
        Assert.Contains("AVG(", sql);
        Assert.Contains("Published", sql);
    }

    [Fact]
    public async Task Totals_UseAllStudentRecordsAndOnlyConsistentPublishedScores()
    {
        var options = new DbContextOptionsBuilder<SIMSDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var database = new SIMSDbContext(options);
        database.AddRange(
            new Faculty { FacultyId = 1, FacultyName = "Engineering" },
            new Faculty { FacultyId = 2, FacultyName = "Science" },
            new Major { MajorId = 1, FacultyId = 1 },
            new AdministrativeClass { ClassId = 1, MajorId = 1, ClassName = "Class 1" },
            new AdministrativeClass { ClassId = 2, MajorId = 1, ClassName = "Class 2" },
            new AdministrativeClass { ClassId = 3, MajorId = 1, ClassName = "Class 3" },
            new Student { StudentId = 1, ClassId = 1 },
            new Student { StudentId = 2, ClassId = 2 },
            new CourseSection { SectionId = 1, CourseId = 1 },
            new CourseSection { SectionId = 2, CourseId = 1 },
            new Enrollment { EnrollmentId = 1, StudentId = 1, SectionId = 1 },
            new Enrollment { EnrollmentId = 2, StudentId = 2, SectionId = 1 },
            new Enrollment { EnrollmentId = 3, StudentId = 1, SectionId = 2 },
            new GradeSheet { GradeSheetId = 1, SectionId = 1, Status = "Published" },
            new GradeSheet { GradeSheetId = 2, SectionId = 2, Status = "Draft" },
            new GradeComponent { ComponentId = 1, CourseId = 1 },
            new GradeComponent { ComponentId = 2, CourseId = 1 },
            new GradeComponent { ComponentId = 3, CourseId = 2 },
            new GradeEntry { GradeEntryId = 1, GradeSheetId = 1, EnrollmentId = 1, ComponentId = 1, Score = 6 },
            new GradeEntry { GradeEntryId = 2, GradeSheetId = 1, EnrollmentId = 1, ComponentId = 2, Score = 0 },
            new GradeEntry { GradeEntryId = 3, GradeSheetId = 1, EnrollmentId = 2, ComponentId = 1, Score = 9 },
            new GradeEntry { GradeEntryId = 4, GradeSheetId = 1, EnrollmentId = 2, ComponentId = 2, Score = null },
            new GradeEntry { GradeEntryId = 5, GradeSheetId = 2, EnrollmentId = 3, ComponentId = 1, Score = 10 },
            new GradeEntry { GradeEntryId = 6, GradeSheetId = 1, EnrollmentId = 3, ComponentId = 2, Score = 10 },
            new GradeEntry { GradeEntryId = 7, GradeSheetId = 1, EnrollmentId = 2, ComponentId = 3, Score = 10 });
        await database.SaveChangesAsync();

        var report = await new AcademicReportQuery(database).GetAsync();

        Assert.Equal(new AcademicReportRow("Total", null, 2, 3, 5m), report.Total);
        Assert.Equal(new AcademicReportRow("Engineering", null, 2, 3, 5m), report.Faculties[0]);
        Assert.Equal(new AcademicReportRow("Science", null, 0, 0, null), report.Faculties[1]);
        Assert.Equal(new AcademicReportRow("Class 1", "Engineering", 1, 2, 3m), report.Classes[0]);
        Assert.Equal(new AcademicReportRow("Class 2", "Engineering", 1, 1, 9m), report.Classes[1]);
        Assert.Equal(new AcademicReportRow("Class 3", "Engineering", 0, 0, null), report.Classes[2]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/pdf")]
    [InlineData("/excel")]
    public async Task Endpoints_RequireAdministratorAndBothPermissions(string suffix)
    {
        using var factory = new WebApplicationFactory<AccountController>();
        using var app = Configure(factory, GradeRolePermissionRules.Admin, ReportPermissions);
        using var client = CreateClient(app);
        using var anonymous = await client.GetAsync("/Admin/Reports" + suffix);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        client.DefaultRequestHeaders.Add("X-Report-Test-User", "both");
        using var otherRole = Configure(factory, "AcademicStaff", ReportPermissions);
        using var otherRoleClient = CreateClient(otherRole);
        otherRoleClient.DefaultRequestHeaders.Add("X-Report-Test-User", "both");
        using var forbidden = await otherRoleClient.GetAsync("/Admin/Reports" + suffix);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var revoked = Configure(factory, GradeRolePermissionRules.Admin, [StudentPermissions.View]);
        using var revokedClient = CreateClient(revoked);
        revokedClient.DefaultRequestHeaders.Add("X-Report-Test-User", "both");
        using var missingLivePermission = await revokedClient.GetAsync("/Admin/Reports" + suffix);
        Assert.Equal(HttpStatusCode.Forbidden, missingLivePermission.StatusCode);

        using var incompleteClaims = CreateClient(app);
        incompleteClaims.DefaultRequestHeaders.Add("X-Report-Test-User", "students");
        using var missingClaim = await incompleteClaims.GetAsync("/Admin/Reports" + suffix);
        Assert.Equal(HttpStatusCode.Forbidden, missingClaim.StatusCode);

        using var allowed = await client.GetAsync("/Admin/Reports" + suffix);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.True(allowed.Headers.CacheControl?.NoStore);
        var bytes = await allowed.Content.ReadAsByteArrayAsync();
        switch (suffix)
        {
            case "/pdf":
                Assert.Equal("application/pdf", allowed.Content.Headers.ContentType?.MediaType);
                var pdf = Encoding.ASCII.GetString(bytes);
                Assert.StartsWith("%PDF-1.4", pdf);
                Assert.Contains("Ky thuat", pdf);
                var offset = int.Parse(pdf.Split("startxref\n")[1].Split('\n')[0]);
                Assert.StartsWith("xref\n", pdf[offset..]);
                break;
            case "/excel":
                Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    allowed.Content.Headers.ContentType?.MediaType);
                using (var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
                {
                    XNamespace sheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                    foreach (var entry in archive.Entries)
                    {
                        using var stream = entry.Open();
                        XDocument.Load(stream);
                    }
                    using var facultySheet = archive.GetEntry("xl/worksheets/sheet2.xml")!.Open();
                    var xml = XDocument.Load(facultySheet);
                    Assert.Contains(xml.Descendants(sheet + "t"), value => value.Value == "Kỹ thuật");
                    Assert.Contains(xml.Descendants(sheet + "v"), value => value.Value == "7.25");
                }
                break;
            default:
                var html = Encoding.UTF8.GetString(bytes);
                Assert.Contains("<meter", html);
                Assert.Contains("/Admin/Reports/pdf", html);
                Assert.Contains("/Admin/Reports/excel", html);
                break;
        }
    }

    private static HttpClient CreateClient(WebApplicationFactory<AccountController> app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

    private static WebApplicationFactory<AccountController> Configure(
        WebApplicationFactory<AccountController> factory, string role, string[] permissions) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.AddSingleton<IAcademicReportQuery, FixtureReportQuery>();
            services.AddSingleton<IGradeAuthorizationContextProvider>(
                new FixtureAccess(new GradeAuthorizationContext(1, true, [role], permissions)));
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = "ReportTest";
                options.DefaultChallengeScheme = "ReportTest";
                options.DefaultForbidScheme = "ReportTest";
            }).AddScheme<AuthenticationSchemeOptions, ReportAuthenticationHandler>("ReportTest", _ => { });
        }));

    private sealed class FixtureAccess(GradeAuthorizationContext access) : IGradeAuthorizationContextProvider
    {
        public Task<GradeAuthorizationContext> GetCurrentAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(access);
    }

    private sealed class FixtureReportQuery : IAcademicReportQuery
    {
        public Task<AcademicReport> GetAsync(CancellationToken cancellationToken = default) => Task.FromResult(
            new AcademicReport(new("Total", null, 1, 1, 7.25m), [new("Kỹ thuật", null, 1, 1, 7.25m)], []));
    }

    public sealed class ReportAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Report-Test-User", out var user))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "1") };
            var permissions = user == "both" ? ReportPermissions : [StudentPermissions.View];
            claims.AddRange(permissions.Select(permission => new Claim("Permission", permission)));
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }
}
