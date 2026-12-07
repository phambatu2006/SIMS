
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
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SIMS.Application.Contracts.AdministrativeClasses;
using SIMS.Application.Contracts.Common;
using SIMS.Application.Contracts.Students;
using SIMS.Application.Interfaces.Services;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class StudentAuthorizationTests
{
    // ==========================================
    // 1. Existing Student Authorization Tests
    // ==========================================

    [Fact]
    public async Task AnonymousUser_StudentList_IsUnauthorized()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync("/Student");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task AnonymousUser_CreateStudent_IsUnauthorized()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync(
            "/Student/Create");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnlyUser_StudentList_IsAllowed()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "students.read");

        var response = await client.GetAsync("/Student");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task StudentSearch_NextPageLinkRetainsSearchRouteAndFilters()
    {
        using var factory = new SimsTestFactory();
        factory.State.ShowPagination = true;
        using var client = CreateClient(factory);
        AddTestUser(client, "students.read");

        using var response = await client.GetAsync(
            "/Student/Search?keyword=student%20test&classId=1&status=Active&pageNumber=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        var links = Regex.Matches(html, "href=\"(?<url>/Student/Search\\?[^\"]+)\"")
            .Cast<Match>()
            .Select(match => new Uri(client.BaseAddress!, WebUtility.HtmlDecode(match.Groups["url"].Value)))
            .Select(uri => QueryHelpers.ParseQuery(uri.Query));
        var nextPageLink = Assert.Single(links, query => query["pageNumber"] == "3");
        Assert.Equal("student test", nextPageLink["keyword"].ToString());
        Assert.Equal("1", nextPageLink["classId"].ToString());
        Assert.Equal("Active", nextPageLink["status"].ToString());
    }

    [Fact]
    public async Task ReadOnlyUser_CreateStudent_IsForbidden()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "students.read");

        var response = await client.GetAsync(
            "/Student/Create");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task Manager_CreateStudent_IsAllowed()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "students.manage");

        var response = await client.GetAsync(
            "/Student/Create");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    // ==========================================
    // 2. GET Edit - Authorization Tests
    // ==========================================

    [Fact]
    public async Task AnonymousUser_EditStudent_IsUnauthorized()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync(
            "/Student/Edit/1");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnlyUser_EditStudent_IsForbidden()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "students.read");

        var response = await client.GetAsync(
            "/Student/Edit/1");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    // ==========================================
    // 3. POST Edit - Anonymous User
    // ==========================================

    [Fact]
    public async Task AnonymousUser_PostEdit_IsUnauthorized()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        using var content = CreateEditForm();

        var response = await client.PostAsync(
            "/Student/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    // ==========================================
    // 4. POST Edit - Read Only Permission
    // ==========================================

    [Fact]
    public async Task ReadOnlyUser_PostEdit_IsForbidden()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "students.read");

        using var content = CreateEditForm();

        var response = await client.PostAsync(
            "/Student/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    // ==========================================
    // 5. POST Edit - Missing AntiForgeryToken
    // ==========================================

    [Fact]
    public async Task Manager_PostEdit_WithoutToken_IsBadRequest()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "students.manage");

        using var content = CreateEditForm();

        var response = await client.PostAsync(
            "/Student/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    // ==========================================
    // 6. POST Edit - Invalid Route ID
    // ==========================================

    [Fact]
    public async Task Manager_PostEdit_InvalidRouteId_IsBadRequest()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "students.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var content = CreateEditForm(token);

        var response = await client.PostAsync(
            "/Student/Edit/0",
            content);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    // ==========================================
    // 7. POST Edit - Mismatched Student IDs
    // ==========================================

    [Fact]
    public async Task Manager_PostEdit_MismatchedIds_IsBadRequest()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "students.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var content = CreateEditForm(
            token,
            studentId: 2);

        var response = await client.PostAsync(
            "/Student/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    // ==========================================
    // 8. POST Edit - Invalid Model
    // ==========================================

    [Fact]
    public async Task Manager_PostEdit_InvalidModel_DoesNotUpdate()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "students.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var content = CreateEditForm(
            token,
            email: "invalid-email");

        var response = await client.PostAsync(
            "/Student/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);

        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains(
            "Edit Student",
            html);
    }

    // ==========================================
    // 9. POST Edit - Valid Request
    // ==========================================

    [Fact]
    public async Task Manager_PostEdit_ValidModel_CallsUpdateService()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "students.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var content = CreateEditForm(token);

        var response = await client.PostAsync(
            "/Student/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Equal(1, factory.State.UpdateCount);

        var request = factory.State.LastUpdateRequest;

        Assert.NotNull(request);

        Assert.Equal(1, request.StudentId);

        Assert.Equal(
            "ST001",
            request.StudentCode);

        Assert.Equal(
            "Nguyen Van A Updated",
            request.FullName);

        Assert.Equal(
            "student1@school.edu.vn",
            request.Email);

        Assert.Equal(
            "0987654321",
            request.Phone);

        Assert.Equal(1, request.ClassId);

        Assert.Equal(
            "Active",
            request.Status);

        Assert.NotNull(response.Headers.Location);

        Assert.Contains(
            "/Student",
            response.Headers.Location.ToString());
    }

    // ==========================================
    // 10. POST Edit - Student Not Found
    // ==========================================

    [Fact]
    public async Task Manager_PostEdit_StudentNotFound_Returns404()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        factory.State.UpdateResult = false;

        AddTestUser(client, "students.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var content = CreateEditForm(token);

        var response = await client.PostAsync(
            "/Student/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        Assert.Equal(1, factory.State.UpdateCount);
    }

    // ==========================================
    // 11. POST Edit - Business Validation Error
    // ==========================================

    [Fact]
    public async Task Manager_PostEdit_ValidationError_ShowsForm()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        factory.State.ThrowValidationError = true;

        AddTestUser(client, "students.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var content = CreateEditForm(token);

        var response = await client.PostAsync(
            "/Student/Edit/1",
            content);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(1, factory.State.UpdateCount);

        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains(
            "Student email already exists",
            html);

        Assert.Contains(
            "Save Changes",
            html);
    }

    // ==========================================
    // 12. HTTP Client Helpers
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
            "X-Test-User",
            "1");

        client.DefaultRequestHeaders.Add(
            "X-Test-Permissions",
            string.Join(",", permissions));
    }

    // ==========================================
    // 13. AntiForgeryToken Helper
    // ==========================================

    private static async Task<string>
        GetAntiForgeryTokenAsync(HttpClient client)
    {
        var response = await client.GetAsync(
            "/Student/Create");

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
            "AntiForgeryToken was not found in Create form.");

        return WebUtility.HtmlDecode(
            match.Groups["token"].Value);
    }

    // ==========================================
    // 14. Edit Form Helper
    // ==========================================

    private static FormUrlEncodedContent CreateEditForm(
        string? antiForgeryToken = null,
        int studentId = 1,
        string email = "student1@school.edu.vn")
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("StudentId", studentId.ToString()),
            new("StudentCode", "ST001"),
            new("FullName", "Nguyen Van A Updated"),
            new("Email", email),
            new("Phone", "0987654321"),
            new("ClassId", "1"),
            new("Status", "Active")
        };

        if (antiForgeryToken != null)
        {
            fields.Add(
                new KeyValuePair<string, string>(
                    "__RequestVerificationToken",
                    antiForgeryToken));
        }

        return new FormUrlEncodedContent(fields);
    }

    // ==========================================
    // 15. Test Application Factory
    // ==========================================

    private sealed class SimsTestFactory
        : WebApplicationFactory<AccountController>
    {
        public StudentTestState State { get; } = new();

        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");

            builder.UseContentRoot(
                FindWebProjectPath());

            builder.ConfigureTestServices(services =>
            {
                // Antiforgery tokens only need to survive within this test host.
                services.AddDataProtection().UseEphemeralDataProtectionProvider();

                // Shared state for assertions.
                services.AddSingleton(State);

                // Replace the real StudentService.
                services.RemoveAll<IStudentService>();

                services.AddScoped<
                    IStudentService,
                    FakeStudentService>();

                // Replace the real class service.
                services.RemoveAll<IAdministrativeClassService>();

                services.AddScoped<
                    IAdministrativeClassService,
                    FakeAdministrativeClassService>();

                // Isolated test authentication scheme.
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
                "Could not locate the SIMS solution.");
        }
    }

    // ==========================================
    // 16. Test Authentication Handler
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
                claims.Add(
                    new Claim(
                        "Permission",
                        permission));
            }

            var identity = new ClaimsIdentity(
                claims,
                "Test");

            var principal = new ClaimsPrincipal(
                identity);

            var ticket = new AuthenticationTicket(
                principal,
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
    // 17. Fake Service Test State
    // ==========================================

    private sealed class StudentTestState
    {
        public bool ShowPagination { get; set; }

        public int UpdateCount { get; set; }

        public UpdateStudentRequest? LastUpdateRequest
        {
            get;
            set;
        }

        public bool UpdateResult { get; set; } = true;

        public bool ThrowValidationError { get; set; }
    }

    // ==========================================
    // 18. Fake Student Service
    // ==========================================

    private sealed class FakeStudentService : IStudentService
    {
        private readonly StudentTestState _state;

        public FakeStudentService(StudentTestState state)
        {
            _state = state;
        }

        // Get all students.
        public Task<IReadOnlyList<StudentDto>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<StudentDto> students =
                Array.Empty<StudentDto>();

            return Task.FromResult(students);
        }

        // Get student by ID.
        public Task<StudentDto?> GetByIdAsync(
            int studentId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<StudentDto?>(null);
        }

        // Get student by code.
        public Task<StudentDto?> GetByCodeAsync(
            string studentCode,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<StudentDto?>(null);
        }

        // ======================================
        // NEW: Search & Filter Students
        // ======================================

        public Task<PaginatedList<StudentDto>> GetPageAsync(
            StudentSearchRequest request,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            if (_state.ShowPagination)
            {
                return Task.FromResult(new PaginatedList<StudentDto>(
                    [new StudentDto { StudentId = 21, StudentCode = "P021", FullName = "Student Test", ClassId = 1, Status = "Active" }],
                    43, pageNumber, pageSize));
            }

            return Task.FromResult(new PaginatedList<StudentDto>([], 0, 1, pageSize));
        }

        public Task<IReadOnlyList<StudentDto>> SearchAsync(
            StudentSearchRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            // No database access in integration tests.
            // Return an empty read-only result.
            IReadOnlyList<StudentDto> students =
                Array.Empty<StudentDto>();

            return Task.FromResult(students);
        }

        // Create Student.
        public Task<StudentDto> CreateAsync(
            CreateStudentRequest request,
            CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException(
                "Create writes are disabled in this test.");
        }

        // Update Student.
        public Task<bool> UpdateAsync(
            UpdateStudentRequest request,
            CancellationToken cancellationToken = default)
        {
            _state.UpdateCount++;

            _state.LastUpdateRequest = request;

            if (_state.ThrowValidationError)
            {
                throw new ValidationException(
                    "Student email already exists.");
            }

            return Task.FromResult(
                _state.UpdateResult);
        }
    }

    // ==========================================
    // 19. Fake Administrative Class Service
    // ==========================================

    private sealed class FakeAdministrativeClassService
        : IAdministrativeClassService
    {
        public Task<IReadOnlyList<AdministrativeClassDirectoryRow>> GetDirectoryAsync(
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<AdministrativeClassDto>>
            GetAllAsync(
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AdministrativeClassDto> classes =
                new List<AdministrativeClassDto>
                {
                    new()
                    {
                        ClassId = 1,
                        ClassName = "SE26A"
                    },
                    new()
                    {
                        ClassId = 2,
                        ClassName = "SE26B"
                    }
                };

            return Task.FromResult(classes);
        }

        public Task<AdministrativeClassDto?> GetByIdAsync(
            int classId,
            CancellationToken cancellationToken = default)
        {
            AdministrativeClassDto? result =
                classId switch
                {
                    1 => new AdministrativeClassDto
                    {
                        ClassId = 1,
                        ClassName = "SE26A"
                    },

                    2 => new AdministrativeClassDto
                    {
                        ClassId = 2,
                        ClassName = "SE26B"
                    },

                    _ => null
                };

            return Task.FromResult(result);
        }
    }
}
