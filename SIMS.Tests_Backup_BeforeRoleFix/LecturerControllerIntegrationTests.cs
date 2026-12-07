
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
using SIMS.Application.Contracts.Lecturers;
using SIMS.Application.Interfaces.Services;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class LecturerControllerIntegrationTests
{
    // ==========================================
    // 1. Authentication Tests
    // ==========================================

    [Fact]
    public async Task Anonymous_Index_Returns401()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync("/Lecturer");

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
            "/Lecturer/Create");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    // ==========================================
    // 2. Authorization Tests
    // ==========================================

    [Fact]
    public async Task UserWithoutPermission_Index_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client);

        var response = await client.GetAsync("/Lecturer");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnlyUser_Index_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "lecturers.read");

        var response = await client.GetAsync("/Lecturer");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnlyUser_Create_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "lecturers.read");

        var response = await client.GetAsync(
            "/Lecturer/Create");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnlyUser_Edit_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "lecturers.read");

        var response = await client.GetAsync(
            "/Lecturer/Edit/1");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task Manager_Create_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "lecturers.manage");

        var response = await client.GetAsync(
            "/Lecturer/Create");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task Manager_Edit_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "lecturers.manage");

        var response = await client.GetAsync(
            "/Lecturer/Edit/1");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    // ==========================================
    // 3. Anti-Forgery Tests
    // ==========================================

    [Fact]
    public async Task Manager_PostCreate_WithoutToken_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "lecturers.manage");

        using var content = CreateLecturerForm();

        var response = await client.PostAsync(
            "/Lecturer/Create",
            content);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(0, factory.State.CreateCount);
    }

    [Fact]
    public async Task Manager_PostEdit_WithoutToken_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "lecturers.manage");

        using var content = CreateEditForm();

        var response = await client.PostAsync(
            "/Lecturer/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    // ==========================================
    // 4. Create Tests
    // ==========================================

    [Fact]
    public async Task Manager_PostCreate_ValidData_Redirects()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "lecturers.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var content = CreateLecturerForm(token);

        var response = await client.PostAsync(
            "/Lecturer/Create",
            content);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Equal(1, factory.State.CreateCount);

        Assert.NotNull(factory.State.LastCreateRequest);

        Assert.Equal(
            "GV005",
            factory.State.LastCreateRequest.LecturerCode);

        Assert.Equal(
            "Test Lecturer",
            factory.State.LastCreateRequest.FullName);

        Assert.Equal(
            1,
            factory.State.LastCreateRequest.FacultyId);
    }

    [Fact]
    public async Task Manager_PostCreate_InvalidEmail_DoesNotSave()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "lecturers.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var content = CreateLecturerForm(
            token,
            email: "invalid-email");

        var response = await client.PostAsync(
            "/Lecturer/Create",
            content);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(0, factory.State.CreateCount);
    }

    [Fact]
    public async Task Manager_PostCreate_DuplicateCode_ShowsError()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        factory.State.ThrowCreateValidationError = true;

        AddTestUser(client, "lecturers.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var content = CreateLecturerForm(token);

        var response = await client.PostAsync(
            "/Lecturer/Create",
            content);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(1, factory.State.CreateCount);

        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains(
            "Lecturer code already exists",
            html);
    }

    // ==========================================
    // 5. Edit Tests
    // ==========================================

    [Fact]
    public async Task Manager_PostEdit_ValidData_Redirects()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "lecturers.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var content = CreateEditForm(token);

        var response = await client.PostAsync(
            "/Lecturer/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Equal(1, factory.State.UpdateCount);

        Assert.NotNull(factory.State.LastUpdateRequest);

        Assert.Equal(
            "Lecturer Updated",
            factory.State.LastUpdateRequest.FullName);

        Assert.Equal(
            "Inactive",
            factory.State.LastUpdateRequest.Status);
    }

    [Fact]
    public async Task Manager_PostEdit_MismatchedId_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "lecturers.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var content = CreateEditForm(
            token,
            lecturerId: 2);

        var response = await client.PostAsync(
            "/Lecturer/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    [Fact]
    public async Task Manager_PostEdit_NotFound_Returns404()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        factory.State.UpdateResult = false;

        AddTestUser(client, "lecturers.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var content = CreateEditForm(token);

        var response = await client.PostAsync(
            "/Lecturer/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        Assert.Equal(1, factory.State.UpdateCount);
    }

    [Fact]
    public async Task Manager_PostEdit_InvalidEmail_DoesNotUpdate()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "lecturers.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var content = CreateEditForm(
            token,
            email: "invalid-email");

        var response = await client.PostAsync(
            "/Lecturer/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    // ==========================================
    // 6. HTTP Helpers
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

        client.DefaultRequestHeaders.Add(
            "X-Test-Permissions",
            string.Join(",", permissions));
    }

    private static async Task<string>
        GetAntiForgeryTokenAsync(HttpClient client)
    {
        var response = await client.GetAsync(
            "/Lecturer/Create");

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

    private static FormUrlEncodedContent CreateLecturerForm(
        string? token = null,
        string email = "gv005@example.test")
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("LecturerCode", "GV005"),
            new("FullName", "Test Lecturer"),
            new("Email", email),
            new("FacultyId", "1"),
            new("Status", "Active")
        };

        if (token != null)
        {
            fields.Add(new(
                "__RequestVerificationToken", token));
        }

        return new FormUrlEncodedContent(fields);
    }

    private static FormUrlEncodedContent CreateEditForm(
        string? token = null,
        int lecturerId = 1,
        string email = "gv001@example.test")
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("LecturerId", lecturerId.ToString()),
            new("LecturerCode", "GV001"),
            new("FullName", "Lecturer Updated"),
            new("Email", email),
            new("FacultyId", "1"),
            new("Status", "Inactive")
        };

        if (token != null)
        {
            fields.Add(new(
                "__RequestVerificationToken", token));
        }

        return new FormUrlEncodedContent(fields);
    }

    // ==========================================
    // 7. Test Application Factory
    // ==========================================

    private sealed class SimsTestFactory
        : WebApplicationFactory<AccountController>
    {
        public LecturerTestState State { get; } = new();

        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");

            builder.UseContentRoot(
                FindWebProjectPath());

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(State);

                // Replace real services.
                services.RemoveAll<ILecturerService>();
                services.RemoveAll<IFacultyLookupService>();

                services.AddScoped<
                    ILecturerService,
                    FakeLecturerService>();

                services.AddScoped<
                    IFacultyLookupService,
                    FakeFacultyLookupService>();

                // Isolated test authentication.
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
                    "Test", options => { });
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
    // 9. Shared Test State
    // ==========================================

    private sealed class LecturerTestState
    {
        public int CreateCount { get; set; }

        public int UpdateCount { get; set; }

        public CreateLecturerRequest? LastCreateRequest
        {
            get;
            set;
        }

        public UpdateLecturerRequest? LastUpdateRequest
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
    // 10. Fake Lecturer Service
    // ==========================================

    private sealed class FakeLecturerService
        : ILecturerService
    {
        private readonly LecturerTestState _state;

        public FakeLecturerService(
            LecturerTestState state)
        {
            _state = state;
        }

        public Task<IReadOnlyList<LecturerDto>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<LecturerDto> lecturers =
                new List<LecturerDto>
                {
                    GetTestLecturer()
                };

            return Task.FromResult(lecturers);
        }

        public Task<LecturerDto?> GetByIdAsync(
            int lecturerId,
            CancellationToken cancellationToken = default)
        {
            LecturerDto? result =
                lecturerId == 1
                    ? GetTestLecturer()
                    : null;

            return Task.FromResult(result);
        }

        public Task<LecturerDto?> GetByCodeAsync(
            string lecturerCode,
            CancellationToken cancellationToken = default)
        {
            LecturerDto? result =
                lecturerCode == "GV001"
                    ? GetTestLecturer()
                    : null;

            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<LecturerDto>> SearchAsync(
            string? keyword,
            int? facultyId,
            string? status,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<LecturerDto> lecturers =
                Array.Empty<LecturerDto>();

            return Task.FromResult(lecturers);
        }

        public Task<LecturerDto> CreateAsync(
            CreateLecturerRequest request,
            CancellationToken cancellationToken = default)
        {
            _state.CreateCount++;
            _state.LastCreateRequest = request;

            if (_state.ThrowCreateValidationError)
            {
                throw new ValidationException(
                    "Lecturer code already exists.");
            }

            var lecturer = new LecturerDto
            {
                LecturerId = 5,
                LecturerCode = request.LecturerCode,
                FullName = request.FullName,
                Email = request.Email,
                FacultyId = request.FacultyId,
                Status = request.Status
            };

            return Task.FromResult(lecturer);
        }

        public Task<bool> UpdateAsync(
            UpdateLecturerRequest request,
            CancellationToken cancellationToken = default)
        {
            _state.UpdateCount++;
            _state.LastUpdateRequest = request;

            return Task.FromResult(
                _state.UpdateResult);
        }

        private static LecturerDto GetTestLecturer()
        {
            return new LecturerDto
            {
                LecturerId = 1,
                LecturerCode = "GV001",
                FullName = "Test Lecturer",
                Email = "gv001@example.test",
                FacultyId = 1,
                Status = "Active"
            };
        }
    }

    // ==========================================
    // 11. Fake Faculty Lookup Service
    // ==========================================

    private sealed class FakeFacultyLookupService
        : IFacultyLookupService
    {
        public Task<IReadOnlyList<FacultyOptionDto>>
            GetAllAsync(
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<FacultyOptionDto> faculties =
                new List<FacultyOptionDto>
                {
                    new()
                    {
                        FacultyId = 1,
                        FacultyName =
                            "Information Technology"
                    },
                    new()
                    {
                        FacultyId = 2,
                        FacultyName = "Business"
                    }
                };

            return Task.FromResult(faculties);
        }
    }
}
