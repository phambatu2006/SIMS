
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Services;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeHttpIntegrationTests
{
    // ==========================================
    // 1. CREATE HTTP CLIENT
    // ==========================================

    private static HttpClient CreateClient(
        GradeTestFactory factory)
    {
        return factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                HandleCookies = true,
                BaseAddress = new Uri(
                    "https://localhost")
            });
    }

    // ==========================================
    // 2. CONFIGURE TEST USER
    // ==========================================

    private static void SetTestUser(
        HttpClient client,
        params string[] permissions)
    {
        client.DefaultRequestHeaders.Add(
            "X-Test-User",
            "1");

        if (permissions.Length > 0)
        {
            client.DefaultRequestHeaders.Add(
                "X-Test-Permissions",
                string.Join(",", permissions));
        }
    }

    // ==========================================
    // 3. ANONYMOUS GET REQUESTS
    // ==========================================

    [Theory]
    [InlineData("/Grade")]
    [InlineData("/Grade/Details/1")]
    public async Task Anonymous_GradeRead_Returns401(
        string url)
    {
        using var factory = new GradeTestFactory();
        using var client = CreateClient(factory);

        using var response =
            await client.GetAsync(url);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    // ==========================================
    // 4. READ WITHOUT PERMISSION
    // ==========================================

    [Theory]
    [InlineData("/Grade")]
    [InlineData("/Grade/Details/1")]
    public async Task UserWithoutViewPermission_Returns403(
        string url)
    {
        using var factory = new GradeTestFactory();
        using var client = CreateClient(factory);

        SetTestUser(client);

        using var response =
            await client.GetAsync(url);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    // ==========================================
    // 5. AUTHORIZED INDEX
    // ==========================================

    [Fact]
    public async Task UserWithViewPermission_Index_Returns200()
    {
        using var factory = new GradeTestFactory();
        using var client = CreateClient(factory);

        SetTestUser(
            client,
            "grades.view");

        using var response =
            await client.GetAsync("/Grade");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var html =
            await response.Content.ReadAsStringAsync();

        Assert.Contains(
            "Grade Management",
            html);
    }

    // ==========================================
    // 6. AUTHORIZED DETAILS
    // ==========================================

    [Fact]
    public async Task UserWithViewPermission_Details_Returns200()
    {
        using var factory = new GradeTestFactory();
        using var client = CreateClient(factory);

        SetTestUser(
            client,
            "grades.view");

        using var response =
            await client.GetAsync(
                "/Grade/Details/1");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var html =
            await response.Content.ReadAsStringAsync();

        Assert.Contains(
            "Grade Sheet #1",
            html);
    }

    // ==========================================
    // 7. UNKNOWN GRADE SHEET
    // ==========================================

    [Fact]
    public async Task UnknownGradeSheet_Returns404()
    {
        using var factory = new GradeTestFactory();
        using var client = CreateClient(factory);

        SetTestUser(
            client,
            "grades.view");

        using var response =
            await client.GetAsync(
                "/Grade/Details/999");

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    // ==========================================
    // 8. INVALID GRADE SHEET ID
    // ==========================================

    [Fact]
    public async Task InvalidGradeSheetId_Returns400()
    {
        using var factory = new GradeTestFactory();
        using var client = CreateClient(factory);

        SetTestUser(
            client,
            "grades.view");

        using var response =
            await client.GetAsync(
                "/Grade/Details/0");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    // ==========================================
    // 9. POST WITHOUT PERMISSION
    // ==========================================

    [Theory]
    [InlineData(
        "/Grade/Submit",
        "grades.view")]
    [InlineData(
        "/Grade/Review",
        "grades.view")]
    [InlineData(
        "/GradeScore/Edit/1",
        "grades.view")]
    public async Task PostWithoutRequiredPermission_Returns403(
        string url,
        string grantedPermission)
    {
        using var factory = new GradeTestFactory();
        using var client = CreateClient(factory);

        SetTestUser(
            client,
            grantedPermission);

        using var content =
            new FormUrlEncodedContent(
                new[]
                {
                    new KeyValuePair<string, string>(
                        "GradeSheetId",
                        "1")
                });

        using var response =
            await client.PostAsync(
                url,
                content);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    // ==========================================
    // 10. POST WITHOUT ANTIFORGERY TOKEN
    // ==========================================

    [Theory]
    [InlineData(
        "/Grade/Submit",
        "grades.submit")]
    [InlineData(
        "/Grade/Review",
        "grades.review")]
    [InlineData(
        "/GradeScore/Edit/1",
        "grades.enter")]
    public async Task AuthorizedPostWithoutAntiforgery_Returns400(
        string url,
        string requiredPermission)
    {
        using var factory = new GradeTestFactory();
        using var client = CreateClient(factory);

        SetTestUser(
            client,
            requiredPermission);

        using var content =
            new FormUrlEncodedContent(
                new[]
                {
                    new KeyValuePair<string, string>(
                        "GradeSheetId",
                        "1")
                });

        // No __RequestVerificationToken.
        //
        // The antiforgery filter must reject
        // the request before the write action
        // executes.

        using var response =
            await client.PostAsync(
                url,
                content);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    // ==========================================
    // 11. TEST WEB APPLICATION FACTORY
    // ==========================================

    private sealed class GradeTestFactory
        : WebApplicationFactory<GradeController>
    {
        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");

            builder.UseContentRoot(
                FindWebProjectPath());

            builder.ConfigureTestServices(services =>
            {
                // Replace only the Grade Service
                // with an isolated test implementation.
                //
                // Do not access SQL Server.

                services.RemoveAll<IGradeService>();

                services.AddScoped<IGradeService>(
                    _ => CreateFakeGradeService());

                // Replace cookie authentication
                // for this HTTP test host only.

                services
                    .AddAuthentication(options =>
                    {
                        options.DefaultScheme =
                            "GradeTest";

                        options.DefaultAuthenticateScheme =
                            "GradeTest";

                        options.DefaultChallengeScheme =
                            "GradeTest";

                        options.DefaultForbidScheme =
                            "GradeTest";
                    })
                    .AddScheme<
                        AuthenticationSchemeOptions,
                        GradeTestAuthenticationHandler>(
                        "GradeTest",
                        options => { });
            });
        }

        private static string FindWebProjectPath()
        {
            var directory =
                new DirectoryInfo(
                    AppContext.BaseDirectory);

            while (directory != null)
            {
                var solution =
                    Path.Combine(
                        directory.FullName,
                        "SIMS.sln");

                var project =
                    Path.Combine(
                        directory.FullName,
                        "src",
                        "SIMS.Web",
                        "SIMS.Web.csproj");

                if (File.Exists(solution) &&
                    File.Exists(project))
                {
                    return Path.GetDirectoryName(
                        project)!;
                }

                directory = directory.Parent;
            }

            throw new DirectoryNotFoundException(
                "Could not locate SIMS.Web.");
        }
    }

    // ==========================================
    // 12. HTTP TEST AUTHENTICATION HANDLER
    // ==========================================

    public sealed class GradeTestAuthenticationHandler
        : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public GradeTestAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions>
                options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult>
            HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(
                    "X-Test-User",
                    out var userHeader))
            {
                return Task.FromResult(
                    AuthenticateResult.NoResult());
            }

            if (!int.TryParse(
                    userHeader.ToString(),
                    out var userId) ||
                userId <= 0)
            {
                return Task.FromResult(
                    AuthenticateResult.NoResult());
            }

            var claims = new List<Claim>
            {
                new(
                    ClaimTypes.NameIdentifier,
                    userId.ToString()),

                new(
                    ClaimTypes.Name,
                    "HTTP Test User")
            };

            if (Request.Headers.TryGetValue(
                    "X-Test-Permissions",
                    out var permissionHeader))
            {
                var permissions =
                    permissionHeader.ToString()
                        .Split(
                            ',',
                            StringSplitOptions
                                .RemoveEmptyEntries |
                            StringSplitOptions
                                .TrimEntries);

                claims.AddRange(
                    permissions.Select(
                        permission => new Claim(
                            "Permission",
                            permission)));
            }

            var identity =
                new ClaimsIdentity(
                    claims,
                    "GradeTest");

            var principal =
                new ClaimsPrincipal(identity);

            var ticket =
                new AuthenticationTicket(
                    principal,
                    "GradeTest");

            return Task.FromResult(
                AuthenticateResult.Success(
                    ticket));
        }
    }

    // ==========================================
    // 13. FAKE GRADE SERVICE
    // ==========================================

    public class GradeServiceTestProxy : DispatchProxy
    {
        protected override object? Invoke(
            MethodInfo? method,
            object?[]? args)
        {
            if (method == null)
            {
                throw new InvalidOperationException(
                    "Missing proxy method.");
            }

            if (method.Name ==
                nameof(IGradeService.GetAllSheetsAsync))
            {
                IReadOnlyList<GradeSheetDto> sheets =
                    new[]
                    {
                        SampleSheet()
                    };

                return Task.FromResult(sheets);
            }

            if (method.Name ==
                nameof(IGradeService.GetSheetByIdAsync))
            {
                var id = (int)args![0]!;

                GradeSheetDto? sheet =
                    id == 1
                        ? SampleSheet()
                        : null;

                return Task.FromResult(sheet);
            }

            if (method.Name ==
                nameof(IGradeService.GetEntriesBySheetIdAsync))
            {
                IReadOnlyList<GradeEntryDto> entries =
                    Array.Empty<GradeEntryDto>();

                return Task.FromResult(entries);
            }

            throw new InvalidOperationException(
                "Unexpected GradeService call: " +
                method.Name);
        }
    }

    private static IGradeService CreateFakeGradeService()
    {
        return DispatchProxy.Create<
            IGradeService,
            GradeServiceTestProxy>();
    }

    private static GradeSheetDto SampleSheet()
    {
        return new GradeSheetDto
        {
            GradeSheetId = 1,
            SectionId = 1,
            Status = "Draft",
            RowVersion = new byte[8]
        };
    }
}
