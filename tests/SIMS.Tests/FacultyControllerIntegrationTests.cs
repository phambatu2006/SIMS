
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SIMS.Application.Contracts.Faculties;
using SIMS.Application.Interfaces.Services;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class FacultyControllerIntegrationTests
{
    // ==========================================
    // 1. Authentication Tests
    // ==========================================

    [Fact]
    public async Task Anonymous_Index_Returns401()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync("/Faculty");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task Anonymous_Create_Returns401()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync(
            "/Faculty/Create");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    // ==========================================
    // 2. RBAC Tests
    // ==========================================

    [Fact]
    public async Task NoPermission_Index_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client);

        var response = await client.GetAsync("/Faculty");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Index_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "faculties.read");

        var response = await client.GetAsync("/Faculty");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Details_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "faculties.read");

        var response = await client.GetAsync(
            "/Faculty/Details/1");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Create_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "faculties.read");

        var response = await client.GetAsync(
            "/Faculty/Create");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Edit_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "faculties.read");

        var response = await client.GetAsync(
            "/Faculty/Edit/1");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task Manager_Create_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "faculties.manage");

        var response = await client.GetAsync(
            "/Faculty/Create");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    // ==========================================
    // 3. Anti-Forgery Tests
    // ==========================================

    [Fact]
    public async Task PostCreate_WithoutToken_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "faculties.manage");

        using var form = CreateFacultyForm();

        var response = await client.PostAsync(
            "/Faculty/Create",
            form);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(0, factory.State.CreateCount);
    }

    [Fact]
    public async Task PostEdit_WithoutToken_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "faculties.manage");

        using var form = CreateEditForm();

        var response = await client.PostAsync(
            "/Faculty/Edit/1",
            form);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    // ==========================================
    // 4. POST Authorization Tests
    // ==========================================

    [Fact]
    public async Task ReadOnly_PostCreate_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "faculties.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        SetTestPermissions(client, "faculties.read");

        using var form = CreateFacultyForm(token);

        var response = await client.PostAsync(
            "/Faculty/Create",
            form);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);

        Assert.Equal(0, factory.State.CreateCount);
    }

    [Fact]
    public async Task ReadOnly_PostEdit_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "faculties.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        SetTestPermissions(client, "faculties.read");

        using var form = CreateEditForm(token);

        var response = await client.PostAsync(
            "/Faculty/Edit/1",
            form);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    // ==========================================
    // 5. Create Tests
    // ==========================================

    [Fact]
    public async Task PostCreate_ValidData_Redirects()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "faculties.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var form = CreateFacultyForm(token);

        var response = await client.PostAsync(
            "/Faculty/Create",
            form);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Equal(1, factory.State.CreateCount);

        Assert.NotNull(factory.State.LastCreateRequest);

        Assert.Equal(
            "Foreign Languages",
            factory.State.LastCreateRequest.FacultyName);
    }

    [Fact]
    public async Task PostCreate_EmptyName_DoesNotSave()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "faculties.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var form = CreateFacultyForm(
            token,
            facultyName: "");

        var response = await client.PostAsync(
            "/Faculty/Create",
            form);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(0, factory.State.CreateCount);
    }

    [Fact]
    public async Task PostCreate_DuplicateName_ShowsError()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        factory.State.ThrowCreateValidationError = true;

        AddTestUser(client, "faculties.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var form = CreateFacultyForm(token);

        var response = await client.PostAsync(
            "/Faculty/Create",
            form);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains(
            "Faculty name already exists",
            html);
    }

    // ==========================================
    // 6. Edit Tests
    // ==========================================

    [Fact]
    public async Task PostEdit_ValidData_Redirects()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "faculties.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var form = CreateEditForm(token);

        var response = await client.PostAsync(
            "/Faculty/Edit/1",
            form);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Equal(1, factory.State.UpdateCount);

        Assert.NotNull(factory.State.LastUpdateRequest);

        Assert.Equal(
            "Information Technology Updated",
            factory.State.LastUpdateRequest.FacultyName);
    }

    [Fact]
    public async Task PostEdit_MismatchedId_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "faculties.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var form = CreateEditForm(
            token,
            facultyId: 2);

        var response = await client.PostAsync(
            "/Faculty/Edit/1",
            form);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    [Fact]
    public async Task PostEdit_NotFound_Returns404()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        factory.State.UpdateResult = false;

        AddTestUser(client, "faculties.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var form = CreateEditForm(token);

        var response = await client.PostAsync(
            "/Faculty/Edit/1",
            form);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        Assert.Equal(1, factory.State.UpdateCount);
    }

    [Fact]
    public async Task PostEdit_EmptyName_DoesNotUpdate()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "faculties.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var form = CreateEditForm(
            token,
            facultyName: "");

        var response = await client.PostAsync(
            "/Faculty/Edit/1",
            form);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    // ==========================================
    // 7. HTTP Helpers
    // ==========================================

    private static HttpClient CreateClient(
        SimsTestFactory factory)
    {
        return factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = true
            });
    }

    private static void AddTestUser(
        HttpClient client,
        params string[] permissions)
    {
        client.DefaultRequestHeaders.Add(
            "X-Test-User", "1");

        SetTestPermissions(client, permissions);
    }

    private static void SetTestPermissions(
        HttpClient client,
        params string[] permissions)
    {
        client.DefaultRequestHeaders.Remove(
            "X-Test-Permissions");

        client.DefaultRequestHeaders.Add(
            "X-Test-Permissions",
            string.Join(",", permissions));
    }

    private static async Task<string>
        GetAntiForgeryTokenAsync(HttpClient client)
    {
        var response = await client.GetAsync(
            "/Faculty/Create");

        response.EnsureSuccessStatusCode();

        var html = await response.Content.ReadAsStringAsync();

        var match = Regex.Match(
            html,
            "<input\\b" +
            "(?=[^>]*\\bname=\"__RequestVerificationToken\")" +
            "(?=[^>]*\\bvalue=\"(?<token>[^\"]+)\")" +
            "[^>]*>",
            RegexOptions.IgnoreCase);

        Assert.True(
            match.Success,
            "Anti-Forgery Token was not found.");

        return WebUtility.HtmlDecode(
            match.Groups["token"].Value);
    }

    private static FormUrlEncodedContent CreateFacultyForm(
        string? token = null,
        string facultyName = "Foreign Languages")
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("FacultyName", facultyName)
        };

        if (token != null)
        {
            fields.Add(new(
                "__RequestVerificationToken",
                token));
        }

        return new FormUrlEncodedContent(fields);
    }

    private static FormUrlEncodedContent CreateEditForm(
        string? token = null,
        int facultyId = 1,
        string facultyName = "Information Technology Updated")
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("FacultyId", facultyId.ToString()),
            new("FacultyName", facultyName)
        };

        if (token != null)
        {
            fields.Add(new(
                "__RequestVerificationToken",
                token));
        }

        return new FormUrlEncodedContent(fields);
    }

    // ==========================================
    // 8. Test Application Factory
    // ==========================================

    private sealed class SimsTestFactory
        : WebApplicationFactory<AccountController>
    {
        public FacultyTestState State { get; } = new();

        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");

            builder.UseContentRoot(
                FindWebProjectPath());

            builder.ConfigureTestServices(services =>
            {
                // Shared fake state.
                services.AddSingleton(State);

                // Replace real Faculty Service.
                services.RemoveAll<IFacultyService>();

                services.AddScoped<
                    IFacultyService,
                    FakeFacultyService>();

                // Isolated authentication.
                services.AddAuthentication(options =>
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
            var directory =
                new DirectoryInfo(AppContext.BaseDirectory);

            while (directory != null)
            {
                var solutionPath = Path.Combine(
                    directory.FullName,
                    "SIMS.sln");

                if (File.Exists(solutionPath))
                {
                    return Path.Combine(
                        directory.FullName,
                        "src",
                        "SIMS.Web");
                }

                directory = directory.Parent;
            }

            throw new DirectoryNotFoundException(
                "Could not locate SIMS.sln.");
        }
    }

    // ==========================================
    // 9. Authentication Handler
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
                out var userId))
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
                    "Test User")
            };

            var permissions =
                Request.Headers["X-Test-Permissions"]
                    .ToString()
                    .Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries
                        | StringSplitOptions.TrimEntries);

            foreach (var permission in permissions)
            {
                claims.Add(new Claim(
                    "Permission",
                    permission));
            }

            var identity = new ClaimsIdentity(
                claims,
                "Test");

            var ticket = new AuthenticationTicket(
                new ClaimsPrincipal(identity),
                "Test");

            return Task.FromResult(
                AuthenticateResult.Success(ticket));
        }

        protected override Task HandleChallengeAsync(
            AuthenticationProperties properties)
        {
            Response.StatusCode =
                StatusCodes.Status401Unauthorized;

            return Task.CompletedTask;
        }

        protected override Task HandleForbiddenAsync(
            AuthenticationProperties properties)
        {
            Response.StatusCode =
                StatusCodes.Status403Forbidden;

            return Task.CompletedTask;
        }
    }

    // ==========================================
    // 10. Shared Test State
    // ==========================================

    private sealed class FacultyTestState
    {
        public int CreateCount { get; set; }

        public int UpdateCount { get; set; }

        public CreateFacultyRequest? LastCreateRequest
        {
            get;
            set;
        }

        public UpdateFacultyRequest? LastUpdateRequest
        {
            get;
            set;
        }

        public bool UpdateResult { get; set; } = true;

        public bool ThrowCreateValidationError
        {
            get;
            set;
        }
    }

    // ==========================================
    // 11. Fake Faculty Service
    // ==========================================

    private sealed class FakeFacultyService
        : IFacultyService
    {
        private readonly FacultyTestState _state;

        public FakeFacultyService(
            FacultyTestState state)
        {
            _state = state;
        }

        public Task<IReadOnlyList<FacultyDto>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<FacultyDto> faculties =
                new List<FacultyDto>
                {
                    GetTestFaculty()
                };

            return Task.FromResult(faculties);
        }

        public Task<FacultyDto?> GetByIdAsync(
            int facultyId,
            CancellationToken cancellationToken = default)
        {
            FacultyDto? result =
                facultyId == 1
                    ? GetTestFaculty()
                    : null;

            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<FacultyDto>> SearchAsync(
            string? keyword,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<FacultyDto> result =
                new List<FacultyDto>
                {
                    GetTestFaculty()
                };

            return Task.FromResult(result);
        }

        public Task<FacultyDto> CreateAsync(
            CreateFacultyRequest request,
            CancellationToken cancellationToken = default)
        {
            _state.CreateCount++;
            _state.LastCreateRequest = request;

            if (_state.ThrowCreateValidationError)
            {
                throw new ValidationException(
                    "Faculty name already exists.");
            }

            var faculty = new FacultyDto
            {
                FacultyId = 3,
                FacultyName = request.FacultyName
            };

            return Task.FromResult(faculty);
        }

        public Task<bool> UpdateAsync(
            UpdateFacultyRequest request,
            CancellationToken cancellationToken = default)
        {
            _state.UpdateCount++;
            _state.LastUpdateRequest = request;

            return Task.FromResult(
                _state.UpdateResult);
        }

        private static FacultyDto GetTestFaculty()
        {
            return new FacultyDto
            {
                FacultyId = 1,
                FacultyName = "Information Technology"
            };
        }
    }
}
