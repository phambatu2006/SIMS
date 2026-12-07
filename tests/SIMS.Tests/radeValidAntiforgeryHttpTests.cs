
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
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
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Services;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeValidAntiforgeryHttpTests
{
    // ==========================================
    // 1. HTTP TEST SETUP
    // ==========================================

    private static HttpClient CreateClient(
        GradeTestFactory factory)
    {
        var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                HandleCookies = true,
                BaseAddress = new Uri(
                    "https://localhost")
            });

        // Authentication is simulated only
        // inside the isolated test host.

        client.DefaultRequestHeaders.Add(
            "X-Test-User",
            "1");

        client.DefaultRequestHeaders.Add(
            "X-Test-Permissions",
            string.Join(
                ",",
                new[]
                {
                    GradePermissions.View,
                    GradePermissions.Enter,
                    GradePermissions.Submit,
                    GradePermissions.Review
                }));

        return client;
    }

    // ==========================================
    // 2. GET A VALID ANTIFORGERY TOKEN
    // ==========================================

    private static async Task<string>
        GetAntiforgeryTokenAsync(
            HttpClient client)
    {
        using var response =
            await client.GetAsync(
                "/Grade/Details/1");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var html =
            await response.Content
                .ReadAsStringAsync();

        // Find the hidden input containing
        // ASP.NET Core's antiforgery token.

        var inputs = Regex.Matches(
            html,
            @"<input\b[^>]*>",
            RegexOptions.IgnoreCase);

        foreach (Match input in inputs)
        {
            var tag = input.Value;

            if (!Regex.IsMatch(
                    tag,
                    @"\bname\s*=\s*[""']__RequestVerificationToken[""']",
                    RegexOptions.IgnoreCase))
            {
                continue;
            }

            var value = Regex.Match(
                tag,
                @"\bvalue\s*=\s*[""']([^""']+)[""']",
                RegexOptions.IgnoreCase);

            Assert.True(
                value.Success,
                "Antiforgery input has no value.");

            return WebUtility.HtmlDecode(
                value.Groups[1].Value);
        }

        throw new InvalidOperationException(
            "A valid antiforgery token " +
            "was not found in Grade Details.");
    }

    // ==========================================
    // 3. FORM HELPER
    // ==========================================

    private static FormUrlEncodedContent
        CreateForm(
            string token,
            params (string Key, string Value)[] fields)
    {
        var values =
            new List<KeyValuePair<string, string>>
            {
                new(
                    "__RequestVerificationToken",
                    token)
            };

        values.AddRange(
            fields.Select(x =>
                new KeyValuePair<string, string>(
                    x.Key,
                    x.Value)));

        return new FormUrlEncodedContent(values);
    }

    // ==========================================
    // TC01: INVALID SUBMISSION STATUS
    // ==========================================

    [Fact]
    public async Task Submit_WithValidToken_CannotPublish()
    {
        using var factory =
            new GradeTestFactory();

        using var client =
            CreateClient(factory);

        var token =
            await GetAntiforgeryTokenAsync(client);

        using var form = CreateForm(
            token,
            ("GradeSheetId", "1"),
            ("Status", "Published"),
            ("RowVersion",
                Convert.ToBase64String(
                    new byte[8])));

        using var response =
            await client.PostAsync(
                "/Grade/Submit",
                form);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    // ==========================================
    // TC02: INVALID APPROVAL DECISION
    // ==========================================

    [Fact]
    public async Task Review_WithValidToken_CannotPublish()
    {
        using var factory =
            new GradeTestFactory();

        using var client =
            CreateClient(factory);

        var token =
            await GetAntiforgeryTokenAsync(client);

        using var form = CreateForm(
            token,
            ("GradeSheetId", "1"),
            ("Decision", "Published"),
            ("Reason", "Invalid action"),
            ("RowVersion",
                Convert.ToBase64String(
                    new byte[8])));

        using var response =
            await client.PostAsync(
                "/Grade/Review",
                form);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    // ==========================================
    // TC03: MISMATCHED GRADE ENTRY ID
    // ==========================================

    [Fact]
    public async Task ScoreEdit_WithValidToken_RejectsIdMismatch()
    {
        using var factory =
            new GradeTestFactory();

        using var client =
            CreateClient(factory);

        var token =
            await GetAntiforgeryTokenAsync(client);

        // URL points to entry 10.
        // Form attempts to update entry 20.

        using var form = CreateForm(
            token,
            ("GradeEntryId", "20"),
            ("Score", "8"),
            ("Reason", "Score correction"),
            ("ExpectedScore", "7"),
            ("HasExpectedSnapshot", "true"));

        using var response =
            await client.PostAsync(
                "/GradeScore/Edit/10",
                form);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    // ==========================================
    // 4. ISOLATED TEST WEB HOST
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
                // Replace GradeService for tests.
                // No SQL queries are performed.

                services.RemoveAll<IGradeService>();

                services.AddScoped<IGradeService>(
                    _ => DispatchProxy.Create<
                        IGradeService,
                        GradeServiceProxy>());

                // Authentication only applies
                // to this TestServer.

                services
                    .AddAuthentication(options =>
                    {
                        options.DefaultScheme =
                            "GradeValidTokenTest";

                        options.DefaultAuthenticateScheme =
                            "GradeValidTokenTest";

                        options.DefaultChallengeScheme =
                            "GradeValidTokenTest";

                        options.DefaultForbidScheme =
                            "GradeValidTokenTest";
                    })
                    .AddScheme<
                        AuthenticationSchemeOptions,
                        GradeAuthHandler>(
                        "GradeValidTokenTest",
                        _ => { });
            });
        }

        private static string FindWebProjectPath()
        {
            var directory =
                new DirectoryInfo(
                    AppContext.BaseDirectory);

            while (directory != null)
            {
                var solution = Path.Combine(
                    directory.FullName,
                    "SIMS.sln");

                var project = Path.Combine(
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
                "SIMS.Web project was not found.");
        }
    }

    // ==========================================
    // 5. TEST AUTHENTICATION HANDLER
    // ==========================================

    public sealed class GradeAuthHandler
        : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public GradeAuthHandler(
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
                    out var value))
            {
                return Task.FromResult(
                    AuthenticateResult.NoResult());
            }

            if (!int.TryParse(
                    value.ToString(),
                    out var userId) ||
                userId <= 0)
            {
                return Task.FromResult(
                    AuthenticateResult.NoResult());
            }

            var claims =
                new List<Claim>
                {
                    new(
                        ClaimTypes.NameIdentifier,
                        userId.ToString()),

                    new(
                        ClaimTypes.Name,
                        "Grade HTTP Test")
                };

            if (Request.Headers.TryGetValue(
                    "X-Test-Permissions",
                    out var header))
            {
                var permissions =
                    header.ToString().Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries |
                        StringSplitOptions.TrimEntries);

                claims.AddRange(
                    permissions.Select(p =>
                        new Claim(
                            "Permission",
                            p)));
            }

            var identity = new ClaimsIdentity(
                claims,
                "GradeValidTokenTest");

            var ticket = new AuthenticationTicket(
                new ClaimsPrincipal(identity),
                "GradeValidTokenTest");

            return Task.FromResult(
                AuthenticateResult.Success(
                    ticket));
        }
    }

    // ==========================================
    // 6. FAKE READ SERVICE
    // ==========================================

    public class GradeServiceProxy : DispatchProxy
    {
        protected override object? Invoke(
            MethodInfo? method,
            object?[]? args)
        {
            if (method == null)
            {
                throw new InvalidOperationException(
                    "Missing method.");
            }

            if (method.Name ==
                nameof(IGradeService.GetSheetByIdAsync))
            {
                var id = (int)args![0]!;

                GradeSheetDto? sheet =
                    id == 1
                        ? new GradeSheetDto
                        {
                            GradeSheetId = 1,
                            SectionId = 1,
                            Status = "Draft",
                            RowVersion = new byte[8]
                        }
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
}
