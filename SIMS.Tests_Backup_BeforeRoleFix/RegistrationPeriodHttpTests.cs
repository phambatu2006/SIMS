
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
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

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.RegistrationPeriods;
using SIMS.Application.Interfaces.Services;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class RegistrationPeriodHttpTests
{
    // ==========================================
    // 1. Test Helpers
    // ==========================================

    private static HttpClient CreateClient(
        SimsTestFactory factory)
    {
        return factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                HandleCookies = true,
                BaseAddress = new Uri("https://localhost")
            });
    }

    private static void AddTestUser(
        HttpClient client,
        params string[] permissions)
    {
        client.DefaultRequestHeaders.Add(
            "X-Test-User",
            "1");

        client.DefaultRequestHeaders.Add(
            "X-Test-Permissions",
            string.Join(",", permissions));
    }

    private static RegistrationPeriodDto SamplePeriod(
        int id = 1,
        string status = "Planned")
    {
        return new RegistrationPeriodDto
        {
            RegistrationPeriodId = id,
            SemesterId = 1,
            PeriodName = "Main Registration",
            StartAt = new DateTime(2027, 1, 15, 8, 0, 0),
            EndAt = new DateTime(2027, 1, 28, 17, 0, 0),
            Status = status
        };
    }

    private static async Task<string> GetAntiforgeryTokenAsync(
        HttpClient client,
        string url)
    {
        using var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();

        var match = Regex.Match(
            html,
            "<input[^>]*name=[\"']__RequestVerificationToken[\"'][^>]*>",
            RegexOptions.IgnoreCase);

        Assert.True(
            match.Success,
            "Anti-forgery hidden input was not found.");

        var tokenMatch = Regex.Match(
            match.Value,
            "value=[\"']([^\"']+)[\"']",
            RegexOptions.IgnoreCase);

        Assert.True(
            tokenMatch.Success,
            "Anti-forgery token value was not found.");

        return WebUtility.HtmlDecode(
            tokenMatch.Groups[1].Value);
    }

    private static FormUrlEncodedContent CreateForm(
        string token,
        params (string Key, string Value)[] fields)
    {
        var form = new List<KeyValuePair<string, string>>
        {
            new(
                "__RequestVerificationToken",
                token)
        };

        form.AddRange(fields.Select(x =>
            new KeyValuePair<string, string>(
                x.Key,
                x.Value)));

        return new FormUrlEncodedContent(form);
    }

    // ==========================================
    // 2. Authentication Tests
    // ==========================================

    [Fact]
    public async Task Anonymous_Index_Returns401()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        using var response = await client.GetAsync(
            "/RegistrationPeriod");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task Anonymous_Create_Returns401()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        using var response = await client.GetAsync(
            "/RegistrationPeriod/Create");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    // ==========================================
    // 3. Authorization Tests
    // ==========================================

    [Fact]
    public async Task ReadOnly_Index_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.View);

        using var response = await client.GetAsync(
            "/RegistrationPeriod");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Details_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.View);

        using var response = await client.GetAsync(
            "/RegistrationPeriod/Details/1");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Create_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.View);

        using var response = await client.GetAsync(
            "/RegistrationPeriod/Create");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Edit_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.View);

        using var response = await client.GetAsync(
            "/RegistrationPeriod/Edit/1");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_ChangeStatus_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.View);

        using var response = await client.GetAsync(
            "/RegistrationPeriod/ChangeStatus/1");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task Manager_Create_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.Manage);

        using var response = await client.GetAsync(
            "/RegistrationPeriod/Create");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task Manager_Edit_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.Manage);

        using var response = await client.GetAsync(
            "/RegistrationPeriod/Edit/1");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task Manager_ChangeStatus_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.Manage);

        using var response = await client.GetAsync(
            "/RegistrationPeriod/ChangeStatus/1");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    // ==========================================
    // 4. HTTP Routing Tests
    // ==========================================

    [Fact]
    public async Task Details_NotFound_Returns404()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.View);

        using var response = await client.GetAsync(
            "/RegistrationPeriod/Details/999");

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task Search_Valid_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.View);

        using var response = await client.GetAsync(
            "/RegistrationPeriod/Search?semesterId=1&status=Planned");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    // ==========================================
    // 5. Anti-Forgery Tests
    // ==========================================

    [Fact]
    public async Task CreatePost_WithoutToken_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.Manage);

        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["SemesterId"] = "1",
                ["PeriodName"] = "Test Registration",
                ["StartAt"] = "2027-02-01T08:00",
                ["EndAt"] = "2027-02-10T17:00"
            });

        using var response = await client.PostAsync(
            "/RegistrationPeriod/Create",
            content);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task EditPost_WithoutToken_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.Manage);

        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["RegistrationPeriodId"] = "1",
                ["SemesterId"] = "1",
                ["PeriodName"] = "Updated Registration",
                ["StartAt"] = "2027-02-01T08:00",
                ["EndAt"] = "2027-02-10T17:00"
            });

        using var response = await client.PostAsync(
            "/RegistrationPeriod/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task ChangeStatusPost_WithoutToken_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.Manage);

        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["RegistrationPeriodId"] = "1",
                ["Status"] = "Open"
            });

        using var response = await client.PostAsync(
            "/RegistrationPeriod/ChangeStatus/1",
            content);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    // ==========================================
    // 6. Valid Token + POST Tests
    // ==========================================

    [Fact]
    public async Task CreatePost_WithToken_Redirects()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.Manage);

        var token = await GetAntiforgeryTokenAsync(
            client,
            "/RegistrationPeriod/Create");

        using var content = CreateForm(
            token,
            ("SemesterId", "1"),
            ("PeriodName", "New Test Registration"),
            ("StartAt", "2027-02-01T08:00"),
            ("EndAt", "2027-02-10T17:00"));

        using var response = await client.PostAsync(
            "/RegistrationPeriod/Create",
            content);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Contains(
            "/RegistrationPeriod",
            response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task EditPost_WithToken_Redirects()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.Manage);

        var token = await GetAntiforgeryTokenAsync(
            client,
            "/RegistrationPeriod/Edit/1");

        using var content = CreateForm(
            token,
            ("RegistrationPeriodId", "1"),
            ("SemesterId", "1"),
            ("PeriodName", "Updated Registration"),
            ("StartAt", "2027-02-01T08:00"),
            ("EndAt", "2027-02-10T17:00"));

        using var response = await client.PostAsync(
            "/RegistrationPeriod/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Contains(
            "/RegistrationPeriod/Details/1",
            response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task ChangeStatusPost_WithToken_Redirects()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(
            client,
            RegistrationPeriodPermissions.Manage);

        var token = await GetAntiforgeryTokenAsync(
            client,
            "/RegistrationPeriod/ChangeStatus/1");

        using var content = CreateForm(
            token,
            ("RegistrationPeriodId", "1"),
            ("Status", "Open"));

        using var response = await client.PostAsync(
            "/RegistrationPeriod/ChangeStatus/1",
            content);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Contains(
            "/RegistrationPeriod/Details/1",
            response.Headers.Location?.ToString());
    }

    // ==========================================
    // 7. HTTP Test Factory
    // ==========================================

    private sealed class SimsTestFactory
        : WebApplicationFactory<RegistrationPeriodController>
    {
        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");

            builder.UseContentRoot(FindWebProjectPath());

            builder.ConfigureTestServices(services =>
            {
                // Replace database-backed services
                // with isolated fake implementations.

                services.RemoveAll<IRegistrationPeriodService>();

                services.AddScoped<
                    IRegistrationPeriodService,
                    FakeRegistrationPeriodService>();

                services.RemoveAll<IRegistrationPeriodLookupService>();

                services.AddScoped<
                    IRegistrationPeriodLookupService,
                    FakeRegistrationPeriodLookupService>();

                // HTTP test authentication.
                // This replaces the default cookie
                // authentication only in the test host.

                services
                    .AddAuthentication(options =>
                    {
                        options.DefaultScheme = "Test";
                        options.DefaultAuthenticateScheme = "Test";
                        options.DefaultChallengeScheme = "Test";
                        options.DefaultForbidScheme = "Test";
                    })
                    .AddScheme<
                        AuthenticationSchemeOptions,
                        TestAuthenticationHandler>(
                        "Test",
                        options => { });
            });
        }

        private static string FindWebProjectPath()
        {
            var directory = new DirectoryInfo(
                AppContext.BaseDirectory);

            while (directory != null)
            {
                if (File.Exists(Path.Combine(
                    directory.FullName,
                    "SIMS.sln")))
                {
                    return Path.Combine(
                        directory.FullName,
                        "src",
                        "SIMS.Web");
                }

                directory = directory.Parent;
            }

            throw new DirectoryNotFoundException(
                "Could not find SIMS.sln.");
        }
    }

    // ==========================================
    // 8. Test Authentication Handler
    // ==========================================

    public sealed class TestAuthenticationHandler
        : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public TestAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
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
                out var userHeader)
                || userHeader.ToString() != "1")
            {
                return Task.FromResult(
                    AuthenticateResult.NoResult());
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, "1"),
                new(ClaimTypes.Name, "Test User")
            };

            if (Request.Headers.TryGetValue(
                "X-Test-Permissions",
                out var permissionHeader))
            {
                var permissions = permissionHeader
                    .ToString()
                    .Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries
                        | StringSplitOptions.TrimEntries);

                claims.AddRange(permissions.Select(x =>
                    new Claim("Permission", x)));
            }

            var identity = new ClaimsIdentity(
                claims,
                "Test");

            var principal = new ClaimsPrincipal(identity);

            return Task.FromResult(
                AuthenticateResult.Success(
                    new AuthenticationTicket(
                        principal,
                        "Test")));
        }
    }

    // ==========================================
    // 9. Fake RegistrationPeriod Service
    // ==========================================

    private sealed class FakeRegistrationPeriodService
        : IRegistrationPeriodService
    {
        private static readonly RegistrationPeriodDto
            Existing = SamplePeriod();

        public Task<IReadOnlyList<RegistrationPeriodDto>>
            GetAllAsync(
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<RegistrationPeriodDto> result =
                new List<RegistrationPeriodDto>
                {
                    SamplePeriod()
                };

            return Task.FromResult(result);
        }

        public Task<RegistrationPeriodDto?> GetByIdAsync(
            int registrationPeriodId,
            CancellationToken cancellationToken = default)
        {
            RegistrationPeriodDto? result =
                registrationPeriodId == 1
                    ? SamplePeriod()
                    : null;

            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<RegistrationPeriodDto>>
            SearchAsync(
                int? semesterId,
                string? status,
                string? keyword,
                CancellationToken cancellationToken = default)
        {
            IEnumerable<RegistrationPeriodDto> query =
                new[] { SamplePeriod() };

            if (semesterId.HasValue)
            {
                query = query.Where(x =>
                    x.SemesterId == semesterId.Value);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(x =>
                    x.Status == status);
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(x =>
                    x.PeriodName.Contains(
                        keyword,
                        StringComparison.OrdinalIgnoreCase));
            }

            return Task.FromResult<
                IReadOnlyList<RegistrationPeriodDto>>(
                    query.ToList());
        }

        public Task<RegistrationPeriodDto> CreateAsync(
            CreateRegistrationPeriodRequest request,
            CancellationToken cancellationToken = default)
        {
            var dto = new RegistrationPeriodDto
            {
                RegistrationPeriodId = 2,
                SemesterId = request.SemesterId,
                PeriodName = request.PeriodName,
                StartAt = request.StartAt,
                EndAt = request.EndAt,
                Status = "Planned"
            };

            return Task.FromResult(dto);
        }

        public Task<bool> UpdateAsync(
            UpdateRegistrationPeriodRequest request,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                request.RegistrationPeriodId == 1);
        }

        public Task<bool> UpdateStatusAsync(
            UpdateRegistrationPeriodStatusRequest request,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                request.RegistrationPeriodId == 1);
        }
    }

    // ==========================================
    // 10. Fake RegistrationPeriod Lookup Service
    // ==========================================

    private sealed class FakeRegistrationPeriodLookupService
        : IRegistrationPeriodLookupService
    {
        public Task<IReadOnlyList<RegistrationPeriodSemesterItem>>
            GetSemestersAsync(
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<RegistrationPeriodSemesterItem> result =
                new List<RegistrationPeriodSemesterItem>
                {
                    new(
                        1,
                        "Semester 1 (2026-2027)"),

                    new(
                        2,
                        "Semester 2 (2026-2027)")
                };

            return Task.FromResult(result);
        }
    }
}
