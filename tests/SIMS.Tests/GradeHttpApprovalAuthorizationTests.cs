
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
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Grades;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeHttpApprovalAuthorizationTests
{
    private const int TestUserId = 10;
    private const int TestGradeSheetId = 100;

    // ==========================================
    // 1. GENERIC TEST PROXY
    // ==========================================

    public class TestProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?>?
            Handler
        { get; set; }

        protected override object? Invoke(
            MethodInfo? method,
            object?[]? args)
        {
            if (method == null || Handler == null)
            {
                throw new InvalidOperationException(
                    "Test proxy is not configured.");
            }

            return Handler(method, args);
        }
    }

    private static T CreateProxy<T>(
        Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        var proxy = DispatchProxy.Create<T, TestProxy>();

        ((TestProxy)(object)proxy).Handler = handler;

        return proxy;
    }

    // ==========================================
    // 2. HTTP TEST SCENARIOS
    // ==========================================

    [Theory]
    [InlineData("Administrator", true, "Approved", true)]
    [InlineData("Administrator", true, "Returned", true)]
    [InlineData("Administrator", false, "Approved", false)]
    [InlineData("Administrator", false, "Returned", false)]
    [InlineData("Lecturer", true, "Approved", false)]
    [InlineData("Lecturer", true, "Returned", false)]
    [InlineData("Student", true, "Approved", false)]
    [InlineData("Student", true, "Returned", false)]
    public async Task ReviewHttp_EnforcesRoleAndPermission(
        string databaseRole,
        bool databasePermission,
        string decision,
        bool expectedAllowed)
    {
        using var factory = new GradeTestFactory(
            databaseRole,
            databasePermission);

        using var client = CreateClient(factory);

        // Test principal always has HTTP
        // grades.view and grades.review claims.
        //
        // Actual RBAC is deliberately supplied
        // by the mocked database repositories.

        var token = await GetAntiforgeryTokenAsync(
            client);

        using var form = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["GradeSheetId"] =
                    TestGradeSheetId.ToString(),
                ["Decision"] = decision,
                ["Reason"] = decision == "Returned"
                    ? "Please correct the scores."
                    : "Grades verified.",
                ["RowVersion"] =
                    Convert.ToBase64String(new byte[8]),

                // This value must NEVER be used
                // as the authenticated actor.
                ["performedByUserId"] = "999"
            });

        using var response = await client.PostAsync(
            "/Grade/Review",
            form);

        if (expectedAllowed)
        {
            Assert.Equal(
                HttpStatusCode.Redirect,
                response.StatusCode);

            Assert.Equal(1, factory.WriteCalls);

            Assert.Equal(
                TestUserId,
                factory.LastActorId);

            Assert.Equal(
                TestGradeSheetId,
                factory.LastGradeSheetId);

            Assert.Equal(
                decision,
                factory.LastDecision);

            Assert.NotNull(response.Headers.Location);

            Assert.Contains(
                "/Grade/Details/",
                response.Headers.Location!.ToString(),
                StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            Assert.Equal(
                HttpStatusCode.Forbidden,
                response.StatusCode);

            Assert.Equal(0, factory.WriteCalls);
        }
    }

    // ==========================================
    // 3. CREATE HTTP CLIENT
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

        client.DefaultRequestHeaders.Add(
            "X-Test-User",
            TestUserId.ToString());

        // HTTP permission claims are always
        // valid in this test.
        //
        // The database RBAC repository decides
        // whether the operation is truly allowed.

        client.DefaultRequestHeaders.Add(
            "X-Test-Permissions",
            "grades.view,grades.review");

        return client;
    }

    // ==========================================
    // 4. LOAD A REAL CSRF TOKEN
    // ==========================================

    private static async Task<string>
        GetAntiforgeryTokenAsync(
            HttpClient client)
    {
        using var response = await client.GetAsync(
            $"/Grade/Details/{TestGradeSheetId}");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var html =
            await response.Content.ReadAsStringAsync();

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

            if (value.Success)
            {
                return WebUtility.HtmlDecode(
                    value.Groups[1].Value);
            }
        }

        throw new InvalidOperationException(
            "Grade Details did not render " +
            "an antiforgery token.");
    }

    // ==========================================
    // 5. ISOLATED WEB TEST FACTORY
    // ==========================================

    private sealed class GradeTestFactory
        : WebApplicationFactory<GradeController>
    {
        private readonly string _databaseRole;
        private readonly bool _databasePermission;

        public int WriteCalls { get; private set; }

        public int? LastActorId { get; private set; }

        public int? LastGradeSheetId { get; private set; }

        public string? LastDecision { get; private set; }

        public GradeTestFactory(
            string databaseRole,
            bool databasePermission)
        {
            _databaseRole = databaseRole;
            _databasePermission = databasePermission;
        }

        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");

            builder.UseContentRoot(
                FindWebProjectPath());

            builder.ConfigureTestServices(services =>
            {
                // ----------------------------------
                // A. ACTIVE DATABASE ROLES
                // ----------------------------------

                services.RemoveAll<
                    IGradeUserRoleRepository>();

                services.AddScoped<
                    IGradeUserRoleRepository>(
                    _ => CreateProxy<
                        IGradeUserRoleRepository>(
                        (method, args) =>
                        {
                            Assert.Equal(
                                "GetActiveRoleNamesAsync",
                                method.Name);

                            Assert.Equal(
                                TestUserId,
                                (int)args![0]!);

                            IReadOnlyList<string> roles =
                                new[] { _databaseRole };

                            return Task.FromResult(roles);
                        }));

                // ----------------------------------
                // B. EFFECTIVE DATABASE PERMISSIONS
                // ----------------------------------

                services.RemoveAll<
                    IUserPermissionRepository>();

                services.AddScoped<
                    IUserPermissionRepository>(
                    _ => CreateProxy<
                        IUserPermissionRepository>(
                        (method, args) =>
                        {
                            Assert.Equal(
                                "GetPermissionsByUserIdAsync",
                                method.Name);

                            Assert.Equal(
                                TestUserId,
                                (int)args![0]!);

                            IReadOnlyList<string> permissions =
                                _databasePermission
                                    ? new[]
                                    {
                                        GradePermissions.Review
                                    }
                                    : Array.Empty<string>();

                            return Task.FromResult(
                                permissions);
                        }));

                // ----------------------------------
                // C. FINAL IGRADESERVICE IS FAKE
                // ----------------------------------
                //
                // Keep the real:
                // - GradeApprovalController
                // - GradeAuthorizedWriteService
                // - GradeAuthorizationContextFactory
                // - GradeOperationAuthorizationService
                //
                // Replace only the final service
                // so this test never writes SQL.

                services.RemoveAll<IGradeService>();

                services.AddScoped<IGradeService>(
                    _ => CreateProxy<IGradeService>(
                        HandleGradeServiceCall));

                // ----------------------------------
                // D. TEST AUTHENTICATION
                // ----------------------------------

                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme =
                        "GradeApprovalHttpTest";

                    options.DefaultChallengeScheme =
                        "GradeApprovalHttpTest";

                    options.DefaultForbidScheme =
                        "GradeApprovalHttpTest";
                })
                .AddScheme<
                    AuthenticationSchemeOptions,
                    GradeAuthenticationHandler>(
                    "GradeApprovalHttpTest",
                    _ => { });
            });
        }

        // ======================================
        // 6. FAKE FINAL GRADE OPERATIONS
        // ======================================

        private object? HandleGradeServiceCall(
            MethodInfo method,
            object?[]? args)
        {
            if (method.Name ==
                nameof(IGradeService.GetSheetByIdAsync))
            {
                var id = (int)args![0]!;

                GradeSheetDto? sheet =
                    id == TestGradeSheetId
                        ? new GradeSheetDto
                        {
                            GradeSheetId =
                                TestGradeSheetId,
                            SectionId = 20,
                            Status = "Submitted",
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

            if (method.Name ==
                nameof(IGradeService.DecideApprovalAsync))
            {
                var request = Assert.IsType<
                    GradeApprovalDecisionRequest>(
                    args![0]);

                WriteCalls++;

                LastActorId = (int)args[1]!;

                LastGradeSheetId =
                    request.GradeSheetId;

                LastDecision = request.Decision;

                return Task.FromResult(true);
            }

            throw new InvalidOperationException(
                "Unexpected GradeService call: " +
                method.Name);
        }

        // ======================================
        // 7. LOCATE SIMS.WEB
        // ======================================

        private static string FindWebProjectPath()
        {
            var directory = new DirectoryInfo(
                AppContext.BaseDirectory);

            while (directory != null)
            {
                var solution = Path.Combine(
                    directory.FullName,
                    "SIMS.sln");

                var webProject = Path.Combine(
                    directory.FullName,
                    "src",
                    "SIMS.Web",
                    "SIMS.Web.csproj");

                if (File.Exists(solution) &&
                    File.Exists(webProject))
                {
                    return Path.GetDirectoryName(
                        webProject)!;
                }

                directory = directory.Parent;
            }

            throw new DirectoryNotFoundException(
                "SIMS.Web project was not found.");
        }
    }

    // ==========================================
    // 8. TEST AUTHENTICATION HANDLER
    // ==========================================

    public sealed class GradeAuthenticationHandler
        : AuthenticationHandler<
            AuthenticationSchemeOptions>
    {
        public GradeAuthenticationHandler(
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
                    "Grade Approval HTTP Test")
            };

            if (Request.Headers.TryGetValue(
                    "X-Test-Permissions",
                    out var permissions))
            {
                foreach (var permission in
                    permissions.ToString().Split(
                        ',',
                        StringSplitOptions
                            .RemoveEmptyEntries |
                        StringSplitOptions
                            .TrimEntries))
                {
                    claims.Add(
                        new Claim(
                            "Permission",
                            permission));
                }
            }

            // Simulate the trusted Cookies
            // principal that SIMS uses.
            //
            // Only the authentication handler
            // and test host know these headers.

            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults
                    .AuthenticationScheme);

            var ticket = new AuthenticationTicket(
                new ClaimsPrincipal(identity),
                Scheme.Name);

            return Task.FromResult(
                AuthenticateResult.Success(ticket));
        }
    }
}
