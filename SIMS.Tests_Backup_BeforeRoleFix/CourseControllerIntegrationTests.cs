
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

using SIMS.Application.Contracts.Courses;
using SIMS.Application.Interfaces.Services;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class CourseControllerIntegrationTests
{
    // ==========================================
    // 1. Authentication Tests
    // ==========================================

    [Fact]
    public async Task Anonymous_Index_Returns401()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync("/Course");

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
            "/Course/Create");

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

        var response = await client.GetAsync("/Course");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Index_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "courses.read");

        var response = await client.GetAsync("/Course");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Details_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "courses.read");

        var response = await client.GetAsync(
            "/Course/Details/1");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Create_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "courses.read");

        var response = await client.GetAsync(
            "/Course/Create");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Edit_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "courses.read");

        var response = await client.GetAsync(
            "/Course/Edit/1");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task Manager_Create_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "courses.manage");

        var response = await client.GetAsync(
            "/Course/Create");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task Manager_Edit_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "courses.manage");

        var response = await client.GetAsync(
            "/Course/Edit/1");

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

        AddTestUser(client, "courses.manage");

        using var form = CreateCourseForm();

        var response = await client.PostAsync(
            "/Course/Create",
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

        AddTestUser(client, "courses.manage");

        using var form = CreateEditForm();

        var response = await client.PostAsync(
            "/Course/Edit/1",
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

        // Obtain a valid token using the same
        // test identity before changing permissions.
        AddTestUser(client, "courses.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        SetTestPermissions(client, "courses.read");

        using var form = CreateCourseForm(token);

        var response = await client.PostAsync(
            "/Course/Create",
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

        AddTestUser(client, "courses.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        SetTestPermissions(client, "courses.read");

        using var form = CreateEditForm(token);

        var response = await client.PostAsync(
            "/Course/Edit/1",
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

        AddTestUser(client, "courses.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var form = CreateCourseForm(token);

        var response = await client.PostAsync(
            "/Course/Create",
            form);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Equal(1, factory.State.CreateCount);

        Assert.NotNull(factory.State.LastCreateRequest);

        Assert.Equal(
            "CS301",
            factory.State.LastCreateRequest.CourseCode);

        Assert.Equal(
            "Web Development",
            factory.State.LastCreateRequest.CourseName);

        Assert.Equal(
            3,
            factory.State.LastCreateRequest.Credits);
    }

    [Fact]
    public async Task PostCreate_ZeroCredits_DoesNotSave()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "courses.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var form = CreateCourseForm(
            token,
            credits: 0);

        var response = await client.PostAsync(
            "/Course/Create",
            form);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(0, factory.State.CreateCount);
    }

    [Fact]
    public async Task PostCreate_DuplicateCode_ShowsError()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        factory.State.ThrowCreateValidationError = true;

        AddTestUser(client, "courses.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var form = CreateCourseForm(token);

        var response = await client.PostAsync(
            "/Course/Create",
            form);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains(
            "Course code already exists",
            html);

        Assert.Equal(1, factory.State.CreateCount);
    }

    // ==========================================
    // 6. Edit Tests
    // ==========================================

    [Fact]
    public async Task PostEdit_ValidData_Redirects()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "courses.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var form = CreateEditForm(token);

        var response = await client.PostAsync(
            "/Course/Edit/1",
            form);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Equal(1, factory.State.UpdateCount);

        Assert.NotNull(factory.State.LastUpdateRequest);

        Assert.Equal(
            "Advanced Programming",
            factory.State.LastUpdateRequest.CourseName);

        Assert.Equal(
            4,
            factory.State.LastUpdateRequest.Credits);
    }

    [Fact]
    public async Task PostEdit_MismatchedId_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "courses.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var form = CreateEditForm(
            token,
            courseId: 2);

        var response = await client.PostAsync(
            "/Course/Edit/1",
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

        AddTestUser(client, "courses.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var form = CreateEditForm(token);

        var response = await client.PostAsync(
            "/Course/Edit/1",
            form);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        Assert.Equal(1, factory.State.UpdateCount);
    }

    [Fact]
    public async Task PostEdit_InvalidCredits_DoesNotUpdate()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        AddTestUser(client, "courses.manage");

        var token = await GetAntiForgeryTokenAsync(client);

        using var form = CreateEditForm(
            token,
            credits: -1);

        var response = await client.PostAsync(
            "/Course/Edit/1",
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
            "X-Test-User",
            "1");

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
            "/Course/Create");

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

    private static FormUrlEncodedContent CreateCourseForm(
        string? token = null,
        string courseCode = "CS301",
        string courseName = "Web Development",
        int credits = 3)
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("CourseCode", courseCode),
            new("CourseName", courseName),
            new("Credits", credits.ToString())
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
        int courseId = 1,
        string courseCode = "CS101",
        string courseName = "Advanced Programming",
        int credits = 4)
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("CourseId", courseId.ToString()),
            new("CourseCode", courseCode),
            new("CourseName", courseName),
            new("Credits", credits.ToString())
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
        public CourseTestState State { get; } = new();

        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");

            builder.UseContentRoot(
                FindWebProjectPath());

            builder.ConfigureTestServices(services =>
            {
                // Register isolated test state.
                services.AddSingleton(State);

                // Replace the real Course Service
                // with a fake implementation.
                services.RemoveAll<ICourseService>();

                services.AddScoped<
                    ICourseService,
                    FakeCourseService>();

                // Configure isolated test authentication.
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
    // 9. Test Authentication Handler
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

    private sealed class CourseTestState
    {
        public int CreateCount { get; set; }

        public int UpdateCount { get; set; }

        public CreateCourseRequest? LastCreateRequest
        {
            get;
            set;
        }

        public UpdateCourseRequest? LastUpdateRequest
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
    // 11. Fake Course Service
    // ==========================================

    private sealed class FakeCourseService
        : ICourseService
    {
        private readonly CourseTestState _state;

        public FakeCourseService(CourseTestState state)
        {
            _state = state;
        }

        public Task<IReadOnlyList<CourseDto>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<CourseDto> courses =
                new List<CourseDto>
                {
                    GetTestCourse()
                };

            return Task.FromResult(courses);
        }

        public Task<CourseDto?> GetByIdAsync(
            int courseId,
            CancellationToken cancellationToken = default)
        {
            CourseDto? result =
                courseId == 1
                    ? GetTestCourse()
                    : null;

            return Task.FromResult(result);
        }

        public Task<CourseDto?> GetByCodeAsync(
            string courseCode,
            CancellationToken cancellationToken = default)
        {
            CourseDto? result =
                courseCode == "CS101"
                    ? GetTestCourse()
                    : null;

            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<CourseDto>> SearchAsync(
            string? keyword,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<CourseDto> courses =
                new List<CourseDto>
                {
                    GetTestCourse()
                };

            return Task.FromResult(courses);
        }

        public Task<CourseDto> CreateAsync(
            CreateCourseRequest request,
            CancellationToken cancellationToken = default)
        {
            _state.CreateCount++;
            _state.LastCreateRequest = request;

            if (_state.ThrowCreateValidationError)
            {
                throw new ValidationException(
                    "Course code already exists.");
            }

            var course = new CourseDto
            {
                CourseId = 7,
                CourseCode = request.CourseCode,
                CourseName = request.CourseName,
                Credits = request.Credits
            };

            return Task.FromResult(course);
        }

        public Task<bool> UpdateAsync(
            UpdateCourseRequest request,
            CancellationToken cancellationToken = default)
        {
            _state.UpdateCount++;
            _state.LastUpdateRequest = request;

            return Task.FromResult(
                _state.UpdateResult);
        }

        private static CourseDto GetTestCourse()
        {
            return new CourseDto
            {
                CourseId = 1,
                CourseCode = "CS101",
                CourseName = "Introduction to Programming",
                Credits = 3
            };
        }
    }
}
