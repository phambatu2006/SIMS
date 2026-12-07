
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

using SIMS.Domain.Grading;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeHttpScoreAuthorizationTests
{
    private const int UserId = 10;
    private const int AssignedSheetId = 100;
    private const long EntryId = 200;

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
                throw new InvalidOperationException(
                    "Proxy is not configured.");

            return Handler(method, args);
        }
    }

    private static T Proxy<T>(
        Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        var proxy = DispatchProxy.Create<T, TestProxy>();

        ((TestProxy)(object)proxy).Handler = handler;

        return proxy;
    }

    // ==========================================
    // 2. HTTP AUTHORIZATION SCENARIOS
    // ==========================================

    [Theory]
    [InlineData("Lecturer", true, true, 100, true)]
    [InlineData("Lecturer", true, false, 100, false)]
    [InlineData("Lecturer", false, true, 100, false)]
    [InlineData("Administrator", true, false, 100, true)]
    [InlineData("Administrator", false, false, 100, false)]
    [InlineData("Student", true, true, 100, false)]
    [InlineData("Lecturer", true, true, 101, false)]
    public async Task UpdateScore_Http_EnforcesRoleAndOwnership(
        string role,
        bool databasePermission,
        bool lecturerAssigned,
        int actualEntrySheetId,
        bool expectedAllowed)
    {
        using var factory = new GradeTestFactory(
            role,
            databasePermission,
            lecturerAssigned,
            actualEntrySheetId);

        using var client = CreateClient(factory);

        var token = await GetTokenAsync(client);

        // The client deliberately supplies
        // an untrusted GradeSheetId and UserId.
        // The service must ignore these values.

        using var form = CreateScoreForm(
            token,
            claimedSheetId: AssignedSheetId);

        using var response = await client.PostAsync(
            $"/GradeScore/Edit/{EntryId}",
            form);

        if (expectedAllowed)
        {
            Assert.Equal(
                HttpStatusCode.Redirect,
                response.StatusCode);

            Assert.Equal(1, factory.WriteCalls);

            Assert.Equal(
                UserId,
                factory.LastActorId);

            Assert.Equal(
                EntryId,
                factory.LastEntryId);
        }
        else
        {
            Assert.Equal(
                HttpStatusCode.Forbidden,
                response.StatusCode);

            Assert.Equal(0, factory.WriteCalls);
        }

        // The actual GradeSheetId must come from
        // IGradeRepository.GetEntryByIdAsync(),
        // not from the submitted form.

        if (role == "Lecturer" && databasePermission)
        {
            Assert.Contains(
                actualEntrySheetId,
                factory.CheckedSheetIds);
        }
    }

    // ==========================================
    // 3. FORGED ACTOR ID TEST
    // ==========================================

    [Fact]
    public async Task UpdateScore_ForgedActorId_IsIgnored()
    {
        using var factory = new GradeTestFactory(
            "Lecturer",
            databasePermission: true,
            lecturerAssigned: true,
            entrySheetId: AssignedSheetId);

        using var client = CreateClient(factory);

        var token = await GetTokenAsync(client);

        using var form = CreateScoreForm(
            token,
            claimedSheetId: 999);

        using var response = await client.PostAsync(
            $"/GradeScore/Edit/{EntryId}",
            form);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Equal(1, factory.WriteCalls);

        // The client submitted UserId = 999.
        // The trusted cookie identity is UserId 10.

        Assert.Equal(UserId, factory.LastActorId);

        Assert.Equal(
            EntryId,
            factory.LastEntryId);

        Assert.Contains(
            AssignedSheetId,
            factory.CheckedSheetIds);
    }

    // ==========================================
    // 4. HTTP CLIENT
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
            UserId.ToString());

        // HTTP permissions intentionally pass.
        // Repository permissions are tested
        // independently.

        client.DefaultRequestHeaders.Add(
            "X-Test-Permissions",
            "grades.view,grades.enter,grades.submit");

        return client;
    }

    // ==========================================
    // 5. GET VALID CSRF TOKEN
    // ==========================================

    private static async Task<string> GetTokenAsync(
        HttpClient client)
    {
        // The Draft sheet renders the Submit
        // form, including an antiforgery token.
        //
        // The same antiforgery cookie/token pair
        // is valid for POST GradeScore/Edit.

        using var response = await client.GetAsync(
            $"/Grade/Details/{AssignedSheetId}");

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
            "No antiforgery token was rendered.");
    }

    // ==========================================
    // 6. SCORE FORM
    // ==========================================

    private static FormUrlEncodedContent
        CreateScoreForm(
            string token,
            int claimedSheetId)
    {
        return new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] =
                    token,

                ["GradeEntryId"] =
                    EntryId.ToString(),

                ["Score"] = "8",

                ["Reason"] =
                    "Verified score correction",

                ["ExpectedScore"] = "7",

                ["HasExpectedSnapshot"] = "true",

                // These fields are NOT trusted.
                ["GradeSheetId"] =
                    claimedSheetId.ToString(),

                ["performedByUserId"] = "999"
            });
    }

    // ==========================================
    // 7. ISOLATED WEB TEST FACTORY
    // ==========================================

    private sealed class GradeTestFactory
        : WebApplicationFactory<GradeController>
    {
        private readonly string _role;
        private readonly bool _permission;
        private readonly bool _assigned;
        private readonly int _entrySheetId;

        public int WriteCalls { get; private set; }

        public int? LastActorId { get; private set; }

        public long? LastEntryId { get; private set; }

        public List<int> CheckedSheetIds { get; } =
            new();

        public GradeTestFactory(
            string role,
            bool databasePermission,
            bool lecturerAssigned,
            int entrySheetId)
        {
            _role = role;
            _permission = databasePermission;
            _assigned = lecturerAssigned;
            _entrySheetId = entrySheetId;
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
                // A. ACTIVE USER ROLES
                // ----------------------------------

                services.RemoveAll<
                    IGradeUserRoleRepository>();

                services.AddScoped<
                    IGradeUserRoleRepository>(
                    _ => Proxy<IGradeUserRoleRepository>(
                        (method, args) =>
                        {
                            Assert.Equal(
                                "GetActiveRoleNamesAsync",
                                method.Name);

                            IReadOnlyList<string> roles =
                                new[] { _role };

                            return Task.FromResult(roles);
                        }));

                // ----------------------------------
                // B. EFFECTIVE PERMISSIONS
                // ----------------------------------

                services.RemoveAll<
                    IUserPermissionRepository>();

                services.AddScoped<
                    IUserPermissionRepository>(
                    _ => Proxy<IUserPermissionRepository>(
                        (method, args) =>
                        {
                            Assert.Equal(
                                "GetPermissionsByUserIdAsync",
                                method.Name);

                            IReadOnlyList<string> permissions =
                                _permission
                                    ? new[]
                                    {
                                        GradePermissions.Enter
                                    }
                                    : Array.Empty<string>();

                            return Task.FromResult(
                                permissions);
                        }));

                // ----------------------------------
                // C. LECTURER OWNERSHIP
                // ----------------------------------

                services.RemoveAll<
                    IGradeOwnershipRepository>();

                services.AddScoped<
                    IGradeOwnershipRepository>(
                    _ => Proxy<IGradeOwnershipRepository>(
                        (method, args) =>
                        {
                            Assert.Equal(
                                "IsLecturerAssignedToGradeSheetAsync",
                                method.Name);

                            var sheetId = (int)args![1]!;

                            CheckedSheetIds.Add(sheetId);

                            var allowed = _assigned &&
                                sheetId == AssignedSheetId;

                            return Task.FromResult(allowed);
                        }));

                // ----------------------------------
                // D. REAL GRADE ENTRY LOOKUP
                //    IS REPLACED WITH TEST DATA
                // ----------------------------------

                services.RemoveAll<IGradeRepository>();

                services.AddScoped<IGradeRepository>(
                    _ => Proxy<IGradeRepository>(
                        (method, args) =>
                        {
                            Assert.Equal(
                                "GetEntryByIdAsync",
                                method.Name);

                            var requestedId =
                                (long)args![0]!;

                            GradeEntry? entry =
                                requestedId == EntryId
                                    ? new GradeEntry
                                    {
                                        GradeEntryId = EntryId,
                                        GradeSheetId =
                                            _entrySheetId,
                                        EnrollmentId = 1,
                                        ComponentId = 1,
                                        Score = 7m
                                    }
                                    : null;

                            return Task.FromResult(entry);
                        }));

                // ----------------------------------
                // E. FAKE FINAL GRADE SERVICE
                // ----------------------------------

                // Keep real HTTP Controller,
                // GradeAuthorizedWriteService,
                // AuthorizationContextFactory
                // and OperationAuthorizationService.

                services.RemoveAll<IGradeService>();

                services.AddScoped<IGradeService>(
                    _ => Proxy<IGradeService>(
                        HandleGradeServiceCall));

                // ----------------------------------
                // F. TEST AUTHENTICATION
                // ----------------------------------

                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme =
                        "GradeScoreHttpTest";

                    options.DefaultChallengeScheme =
                        "GradeScoreHttpTest";

                    options.DefaultForbidScheme =
                        "GradeScoreHttpTest";
                })
                .AddScheme<
                    AuthenticationSchemeOptions,
                    GradeAuthenticationHandler>(
                    "GradeScoreHttpTest",
                    _ => { });
            });
        }

        // ======================================
        // 8. FAKE GRADE SERVICE CALLS
        // ======================================

        private object? HandleGradeServiceCall(
            MethodInfo method,
            object?[]? args)
        {
            if (method.Name ==
                nameof(IGradeService.GetSheetByIdAsync))
            {
                GradeSheetDto? sheet =
                    new GradeSheetDto
                    {
                        GradeSheetId = AssignedSheetId,
                        SectionId = 20,
                        Status = "Draft",
                        RowVersion = new byte[8]
                    };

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
                nameof(IGradeService.GetEntryByIdAsync))
            {
                GradeEntryDto? entry =
                    new GradeEntryDto
                    {
                        GradeEntryId = EntryId,
                        GradeSheetId = _entrySheetId,
                        Score = 8m
                    };

                return Task.FromResult(entry);
            }

            if (method.Name ==
                nameof(IGradeService.UpdateScoreAsync))
            {
                var request =
                    Assert.IsType<
                        UpdateGradeEntryScoreRequest>(
                        args![0]);

                WriteCalls++;

                LastActorId = (int)args[1]!;
                LastEntryId = request.GradeEntryId;

                return Task.FromResult(true);
            }

            throw new InvalidOperationException(
                "Unexpected GradeService call: " +
                method.Name);
        }

        // ======================================
        // 9. LOCATE SIMS.WEB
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
    // 10. TEST AUTHENTICATION HANDLER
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
                    out var header))
            {
                return Task.FromResult(
                    AuthenticateResult.NoResult());
            }

            if (!int.TryParse(
                    header.ToString(),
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
                    "HTTP Grade Score Test")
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
                    claims.Add(new Claim(
                        "Permission",
                        permission));
                }
            }

            // Simulates a trusted SIMS cookie
            // identity inside the test host only.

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
