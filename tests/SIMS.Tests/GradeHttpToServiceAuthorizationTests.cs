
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

public sealed class GradeHttpToServiceAuthorizationTests
{
    private const int UserId = 10;
    private const int SheetId = 100;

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

    private static T Proxy<T>(
        Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        var result =
            DispatchProxy.Create<T, TestProxy>();

        ((TestProxy)(object)result).Handler =
            handler;

        return result;
    }

    // ==========================================
    // 2. TEST SCENARIOS
    // ==========================================

    [Theory]
    [InlineData("Lecturer", true, true, true)]
    [InlineData("Lecturer", true, false, false)]
    [InlineData("Lecturer", false, true, false)]
    [InlineData("Administrator", true, false, true)]
    [InlineData("Administrator", false, false, false)]
    [InlineData("Student", true, true, false)]
    public async Task Submit_HttpPipeline_EnforcesDatabaseRoleAndOwnership(
        string role,
        bool databasePermission,
        bool isAssigned,
        bool expectedAllowed)
    {
        using var factory = new GradeTestFactory(
            role,
            databasePermission,
            isAssigned);

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                HandleCookies = true,
                BaseAddress =
                    new Uri("https://localhost")
            });

        // These are TEST authentication headers.
        //
        // They exist only in the isolated test
        // authentication handler.
        //
        // Do not add this handler to production.

        client.DefaultRequestHeaders.Add(
            "X-Test-User",
            UserId.ToString());

        client.DefaultRequestHeaders.Add(
            "X-Test-Permissions",
            "grades.view,grades.submit");

        // 1. Open a real Razor View.
        // 2. Receive the CSRF cookie and token.
        // 3. Submit a valid HTTP form.

        var token =
            await GetAntiforgeryTokenAsync(client);

        using var form =
            new FormUrlEncodedContent(
                new[]
                {
                    new KeyValuePair<string, string>(
                        "__RequestVerificationToken",
                        token),

                    new KeyValuePair<string, string>(
                        "GradeSheetId",
                        SheetId.ToString()),

                    new KeyValuePair<string, string>(
                        "Status",
                        "Submitted"),

                    new KeyValuePair<string, string>(
                        "RowVersion",
                        Convert.ToBase64String(
                            new byte[8]))
                });

        using var response =
            await client.PostAsync(
                "/Grade/Submit",
                form);

        if (expectedAllowed)
        {
            // The fake GradeService returns true.
            // The Controller then redirects to Details.

            Assert.Equal(
                HttpStatusCode.Redirect,
                response.StatusCode);

            Assert.Equal(
                1,
                factory.WriteCalls);

            Assert.Equal(
                UserId,
                factory.LastActorId);

            Assert.Equal(
                SheetId,
                factory.LastGradeSheetId);
        }
        else
        {
            // The HTTP policy passes because
            // the test identity has a claim.
            //
            // The service must still reject
            // invalid database RBAC or ownership.

            Assert.Equal(
                HttpStatusCode.Forbidden,
                response.StatusCode);

            Assert.Equal(
                0,
                factory.WriteCalls);
        }
    }

    // ==========================================
    // 3. OBTAIN REAL ANTIFORGERY TOKEN
    // ==========================================

    private static async Task<string>
        GetAntiforgeryTokenAsync(
            HttpClient client)
    {
        using var response =
            await client.GetAsync(
                $"/Grade/Details/{SheetId}");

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
    // 4. ISOLATED WEB APPLICATION FACTORY
    // ==========================================

    private sealed class GradeTestFactory
        : WebApplicationFactory<GradeController>
    {
        private readonly string _role;
        private readonly bool _permission;
        private readonly bool _assigned;

        public int WriteCalls { get; private set; }
        public int? LastActorId { get; private set; }
        public int? LastGradeSheetId { get; private set; }

        public GradeTestFactory(
            string role,
            bool permission,
            bool assigned)
        {
            _role = role;
            _permission = permission;
            _assigned = assigned;
        }

        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseContentRoot(
                FindWebProjectPath());

            builder.ConfigureTestServices(services =>
            {
                // Replace the repositories that
                // supply security decisions.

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

                            Assert.Equal(
                                UserId,
                                (int)args![0]!);

                            IReadOnlyList<string> roles =
                                new[] { _role };

                            return Task.FromResult(roles);
                        }));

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

                            Assert.Equal(
                                UserId,
                                (int)args![0]!);

                            IReadOnlyList<string> permissions =
                                _permission
                                    ? new[]
                                    {
                                        GradePermissions.Submit
                                    }
                                    : Array.Empty<string>();

                            return Task.FromResult(
                                permissions);
                        }));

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

                            Assert.Equal(
                                UserId,
                                (int)args![0]!);

                            Assert.Equal(
                                SheetId,
                                (int)args[1]!);

                            return Task.FromResult(
                                _assigned);
                        }));

                // Retain the REAL
                // GradeAuthorizedWriteService,
                // GradeAuthorizationContextFactory,
                // and GradeOperationAuthorizationService.
                //
                // Replace only the final IGradeService
                // so the test cannot write SQL.

                services.RemoveAll<IGradeService>();

                services.AddScoped<IGradeService>(
                    _ => Proxy<IGradeService>(
                        HandleGradeServiceCall));

                // Test authentication is confined
                // to this WebApplicationFactory.

                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme =
                        "GradeHttpTest";

                    options.DefaultChallengeScheme =
                        "GradeHttpTest";

                    options.DefaultForbidScheme =
                        "GradeHttpTest";
                })
                .AddScheme<
                    AuthenticationSchemeOptions,
                    GradeAuthenticationHandler>(
                    "GradeHttpTest",
                    _ => { });
            });
        }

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
                        GradeSheetId = SheetId,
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
                nameof(IGradeService.ChangeSheetStatusAsync))
            {
                var request =
                    Assert.IsType<
                        ChangeGradeSheetStatusRequest>(
                        args![0]);

                WriteCalls++;

                LastActorId =
                    (int)args[1]!;

                LastGradeSheetId =
                    request.GradeSheetId;

                return Task.FromResult(true);
            }

            throw new InvalidOperationException(
                "Unexpected GradeService call: " +
                method.Name);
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
                "SIMS.Web could not be found.");
        }
    }

    // ==========================================
    // 5. TEST AUTHENTICATION HANDLER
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
                    "HTTP Grade Test User")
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
                        StringSplitOptions.TrimEntries))
                {
                    claims.Add(
                        new Claim(
                            "Permission",
                            permission));
                }
            }

            // Important:
            //
            // GradeAuthorizationContextFactory
            // explicitly accepts only one
            // authenticated Cookies identity.
            //
            // This handler simulates that
            // identity in TESTS ONLY.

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
