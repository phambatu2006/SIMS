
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
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SIMS.Application.Contracts.CourseSections;
using SIMS.Application.Interfaces.Services;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class CourseSectionControllerIntegrationTests
{
    private const string ReadPermission =
        "coursesections.read";

    private const string ManagePermission =
        "coursesections.manage";

    // ==========================================
    // 1. Authentication Tests
    // ==========================================

    [Fact]
    public async Task Anonymous_Index_Returns401()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync(
            "/CourseSection");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task Anonymous_Details_Returns401()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync(
            "/CourseSection/Details/1");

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
            "/CourseSection/Create");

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

        SetUser(client);

        var response = await client.GetAsync(
            "/CourseSection");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Index_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ReadPermission);

        var response = await client.GetAsync(
            "/CourseSection");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Details_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ReadPermission);

        var response = await client.GetAsync(
            "/CourseSection/Details/1");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Create_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ReadPermission);

        var response = await client.GetAsync(
            "/CourseSection/Create");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Edit_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ReadPermission);

        var response = await client.GetAsync(
            "/CourseSection/Edit/1");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task Manager_Create_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var response = await client.GetAsync(
            "/CourseSection/Create");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task Manager_Edit_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var response = await client.GetAsync(
            "/CourseSection/Edit/1");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    // ==========================================
    // 3. Index, Search, Details
    // ==========================================

    [Fact]
    public async Task Index_DisplaysSectionCode()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ReadPermission);

        var response = await client.GetAsync(
            "/CourseSection");

        var html = await response.Content
            .ReadAsStringAsync();

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Contains("CS101-01", html);
    }

    [Fact]
    public async Task Search_ValidKeyword_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ReadPermission);

        var response = await client.GetAsync(
            "/CourseSection/Search?keyword=CS101");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(
            1,
            factory.State.SearchCount);

        Assert.Equal(
            "CS101",
            factory.State.LastSearchKeyword);
    }

    [Fact]
    public async Task Details_InvalidId_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ReadPermission);

        var response = await client.GetAsync(
            "/CourseSection/Details/0");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Details_UnknownId_Returns404()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ReadPermission);

        var response = await client.GetAsync(
            "/CourseSection/Details/999");

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    // ==========================================
    // 4. Anti-Forgery Tests
    // ==========================================

    [Fact]
    public async Task PostCreate_NoToken_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        using var form = CreateForm();

        var response = await client.PostAsync(
            "/CourseSection/Create",
            form);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(
            0,
            factory.State.CreateCount);
    }

    [Fact]
    public async Task PostEdit_NoToken_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        using var form = EditForm();

        var response = await client.PostAsync(
            "/CourseSection/Edit/1",
            form);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(
            0,
            factory.State.UpdateCount);
    }

    // ==========================================
    // 5. POST RBAC Tests
    // ==========================================

    [Fact]
    public async Task ReadOnly_PostCreate_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(client);

        SetPermissions(client, ReadPermission);

        using var form = CreateForm(token);

        var response = await client.PostAsync(
            "/CourseSection/Create",
            form);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);

        Assert.Equal(
            0,
            factory.State.CreateCount);
    }

    [Fact]
    public async Task ReadOnly_PostEdit_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(client);

        SetPermissions(client, ReadPermission);

        using var form = EditForm(token);

        var response = await client.PostAsync(
            "/CourseSection/Edit/1",
            form);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);

        Assert.Equal(
            0,
            factory.State.UpdateCount);
    }

    // ==========================================
    // 6. Create Tests
    // ==========================================

    [Fact]
    public async Task PostCreate_Valid_Redirects()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(client);

        using var form = CreateForm(token);

        var response = await client.PostAsync(
            "/CourseSection/Create",
            form);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Equal(
            1,
            factory.State.CreateCount);

        var request = Assert.IsType<
            CreateCourseSectionRequest>(
                factory.State.LastCreate);

        Assert.Equal(
            "CS301-01",
            request.SectionCode);

        Assert.Equal(1, request.CourseId);
        Assert.Equal(1, request.SemesterId);
        Assert.Equal(1, request.LecturerId);
        Assert.Equal(30, request.Capacity);
        Assert.Equal("Open", request.Status);
    }

    [Fact]
    public async Task PostCreate_ZeroCapacity_DoesNotSave()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(client);

        using var form = CreateForm(
            token,
            capacity: 0);

        var response = await client.PostAsync(
            "/CourseSection/Create",
            form);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(
            0,
            factory.State.CreateCount);
    }

    [Fact]
    public async Task PostCreate_DuplicateCode_ShowsError()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        factory.State.ThrowCreateValidation = true;

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(client);

        using var form = CreateForm(token);

        var response = await client.PostAsync(
            "/CourseSection/Create",
            form);

        var html = await response.Content
            .ReadAsStringAsync();

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Contains(
            "Section code already exists",
            html);

        Assert.Equal(
            1,
            factory.State.CreateCount);
    }

    // ==========================================
    // 7. Edit Tests
    // ==========================================

    [Fact]
    public async Task PostEdit_Valid_Redirects()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(client);

        using var form = EditForm(token);

        var response = await client.PostAsync(
            "/CourseSection/Edit/1",
            form);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Equal(
            1,
            factory.State.UpdateCount);

        var request = Assert.IsType<
            UpdateCourseSectionRequest>(
                factory.State.LastUpdate);

        Assert.Equal(1, request.SectionId);
        Assert.Equal(40, request.Capacity);
    }

    [Fact]
    public async Task PostEdit_MismatchedId_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(client);

        using var form = EditForm(
            token,
            sectionId: 2);

        var response = await client.PostAsync(
            "/CourseSection/Edit/1",
            form);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(
            0,
            factory.State.UpdateCount);
    }

    [Fact]
    public async Task PostEdit_NotFound_Returns404()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        factory.State.UpdateResult = false;

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(client);

        using var form = EditForm(token);

        var response = await client.PostAsync(
            "/CourseSection/Edit/1",
            form);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        Assert.Equal(
            1,
            factory.State.UpdateCount);
    }

    [Fact]
    public async Task PostEdit_InvalidCapacity_DoesNotUpdate()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(client);

        using var form = EditForm(
            token,
            capacity: -1);

        var response = await client.PostAsync(
            "/CourseSection/Edit/1",
            form);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(
            0,
            factory.State.UpdateCount);
    }

    // ==========================================
    // 8. HTTP Helpers
    // ==========================================

    private static HttpClient CreateClient(
        SimsTestFactory factory)
    {
        return factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri(
                    "https://localhost"),
                HandleCookies = true
            });
    }

    private static void SetUser(
        HttpClient client,
        params string[] permissions)
    {
        client.DefaultRequestHeaders.Remove(
            "X-Test-User");

        client.DefaultRequestHeaders.Add(
            "X-Test-User",
            "1");

        SetPermissions(client, permissions);
    }

    private static void SetPermissions(
        HttpClient client,
        params string[] permissions)
    {
        client.DefaultRequestHeaders.Remove(
            "X-Test-Permissions");

        client.DefaultRequestHeaders.Add(
            "X-Test-Permissions",
            string.Join(",", permissions));
    }

    private static async Task<string> GetTokenAsync(
        HttpClient client)
    {
        var response = await client.GetAsync(
            "/CourseSection/Create");

        response.EnsureSuccessStatusCode();

        var html = await response.Content
            .ReadAsStringAsync();

        var pattern =
            "<input\\b" +
            "(?=[^>]*\\bname=\"__RequestVerificationToken\")" +
            "(?=[^>]*\\bvalue=\"(?<token>[^\"]+)\")" +
            "[^>]*>";

        var match = Regex.Match(
            html,
            pattern,
            RegexOptions.IgnoreCase);

        Assert.True(
            match.Success,
            "Anti-Forgery Token not found.");

        return WebUtility.HtmlDecode(
            match.Groups["token"].Value);
    }

    private static FormUrlEncodedContent CreateForm(
        string? token = null,
        string sectionCode = "CS301-01",
        int courseId = 1,
        int semesterId = 1,
        int lecturerId = 1,
        int capacity = 30,
        string status = "Open")
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("SectionCode", sectionCode),
            new("CourseId", courseId.ToString()),
            new("SemesterId", semesterId.ToString()),
            new("LecturerId", lecturerId.ToString()),
            new("Capacity", capacity.ToString()),
            new("Status", status)
        };

        if (token != null)
        {
            fields.Add(new(
                "__RequestVerificationToken",
                token));
        }

        return new FormUrlEncodedContent(fields);
    }

    private static FormUrlEncodedContent EditForm(
        string? token = null,
        int sectionId = 1,
        string sectionCode = "CS101-01",
        int courseId = 1,
        int semesterId = 1,
        int lecturerId = 1,
        int capacity = 40,
        string status = "Open")
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("SectionId", sectionId.ToString()),
            new("SectionCode", sectionCode),
            new("CourseId", courseId.ToString()),
            new("SemesterId", semesterId.ToString()),
            new("LecturerId", lecturerId.ToString()),
            new("Capacity", capacity.ToString()),
            new("Status", status)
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
    // 9. Test Application Factory
    // ==========================================

    private sealed class SimsTestFactory
        : WebApplicationFactory<CourseSectionController>
    {
        public CourseSectionTestState State { get; }
            = new();

        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");

            builder.UseContentRoot(
                FindWebProjectPath());

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(State);

                // Replace real CourseSection Service.
                services.RemoveAll<ICourseSectionService>();

                services.AddScoped<
                    ICourseSectionService,
                    FakeCourseSectionService>();

                // Replace real lookup service.
                services.RemoveAll<
                    ICourseSectionLookupService>();

                services.AddScoped<
                    ICourseSectionLookupService,
                    FakeCourseSectionLookupService>();

                // Test authentication.
                services.AddAuthentication(options =>
                {
                    options.DefaultScheme = "Test";
                    options.DefaultAuthenticateScheme =
                        "Test";
                    options.DefaultChallengeScheme =
                        "Test";
                    options.DefaultForbidScheme =
                        "Test";
                })
                .AddScheme<
                    AuthenticationSchemeOptions,
                    TestAuthenticationHandler>(
                    "Test",
                    _ => { });
            });
        }

        private static string FindWebProjectPath()
        {
            var directory = new DirectoryInfo(
                AppContext.BaseDirectory);

            while (directory != null)
            {
                var path = Path.Combine(
                    directory.FullName,
                    "src",
                    "SIMS.Web");

                var projectFile = Path.Combine(
                    path,
                    "SIMS.Web.csproj");

                if (File.Exists(projectFile))
                {
                    return path;
                }

                var alternativePath = Path.Combine(
                    directory.FullName,
                    "SIMS.Web");

                var alternativeProject = Path.Combine(
                    alternativePath,
                    "SIMS.Web.csproj");

                if (File.Exists(alternativeProject))
                {
                    return alternativePath;
                }

                directory = directory.Parent;
            }

            throw new DirectoryNotFoundException(
                "SIMS.Web project directory not found.");
        }
    }

    // ==========================================
    // 10. Test Authentication Handler
    // ==========================================

    public sealed class TestAuthenticationHandler
        : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public TestAuthenticationHandler(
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
                    "CourseSection Test User")
            };

            var permissions = Request.Headers[
                    "X-Test-Permissions"]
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
    // 11. Test State
    // ==========================================

    private sealed class CourseSectionTestState
    {
        public int CreateCount { get; set; }

        public int UpdateCount { get; set; }

        public int SearchCount { get; set; }

        public string? LastSearchKeyword { get; set; }

        public CreateCourseSectionRequest? LastCreate
        {
            get;
            set;
        }

        public UpdateCourseSectionRequest? LastUpdate
        {
            get;
            set;
        }

        public bool UpdateResult { get; set; } = true;

        public bool ThrowCreateValidation { get; set; }
    }

    // ==========================================
    // 12. Fake CourseSection Service
    // ==========================================

    private sealed class FakeCourseSectionService
        : ICourseSectionService
    {
        private readonly CourseSectionTestState _state;

        public FakeCourseSectionService(
            CourseSectionTestState state)
        {
            _state = state;
        }

        public Task<IReadOnlyList<CourseSectionDto>>
            GetAllAsync(
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<CourseSectionDto> items =
                new List<CourseSectionDto>
                {
                    GetSection()
                };

            return Task.FromResult(items);
        }

        public Task<CourseSectionDto?> GetByIdAsync(
            int sectionId,
            CancellationToken cancellationToken = default)
        {
            CourseSectionDto? result =
                sectionId == 1
                    ? GetSection()
                    : null;

            return Task.FromResult(result);
        }

        public Task<CourseSectionDto?> GetByCodeAsync(
            string sectionCode,
            CancellationToken cancellationToken = default)
        {
            CourseSectionDto? result =
                sectionCode == "CS101-01"
                    ? GetSection()
                    : null;

            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<CourseSectionDto>>
            SearchAsync(
                string? keyword,
                int? courseId,
                int? semesterId,
                int? lecturerId,
                string? status,
                CancellationToken cancellationToken = default)
        {
            _state.SearchCount++;
            _state.LastSearchKeyword = keyword;

            IReadOnlyList<CourseSectionDto> items =
                new List<CourseSectionDto>
                {
                    GetSection()
                };

            return Task.FromResult(items);
        }

        public Task<CourseSectionDto> CreateAsync(
            CreateCourseSectionRequest request,
            CancellationToken cancellationToken = default)
        {
            _state.CreateCount++;
            _state.LastCreate = request;

            if (_state.ThrowCreateValidation)
            {
                throw new ValidationException(
                    "Section code already exists.");
            }

            var section = new CourseSectionDto
            {
                SectionId = 7,
                SectionCode = request.SectionCode,
                CourseId = request.CourseId,
                SemesterId = request.SemesterId,
                LecturerId = request.LecturerId,
                Capacity = request.Capacity,
                Status = request.Status
            };

            return Task.FromResult(section);
        }

        public Task<bool> UpdateAsync(
            UpdateCourseSectionRequest request,
            CancellationToken cancellationToken = default)
        {
            _state.UpdateCount++;
            _state.LastUpdate = request;

            return Task.FromResult(
                _state.UpdateResult);
        }

        private static CourseSectionDto GetSection()
        {
            return new CourseSectionDto
            {
                SectionId = 1,
                SectionCode = "CS101-01",
                CourseId = 1,
                SemesterId = 1,
                LecturerId = 1,
                Capacity = 35,
                Status = "Open"
            };
        }
    }

    // ==========================================
    // 13. Fake Lookup Service
    // ==========================================

    private sealed class FakeCourseSectionLookupService
        : ICourseSectionLookupService
    {
        public Task<IReadOnlyList<CourseSectionLookupItem>>
            GetCoursesAsync(
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<CourseSectionLookupItem> items =
                new List<CourseSectionLookupItem>
                {
                    new(
                        1,
                        "CS101 - Introduction to Programming")
                };

            return Task.FromResult(items);
        }

        public Task<IReadOnlyList<CourseSectionLookupItem>>
            GetSemestersAsync(
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<CourseSectionLookupItem> items =
                new List<CourseSectionLookupItem>
                {
                    new(1, "Semester 1")
                };

            return Task.FromResult(items);
        }

        public Task<IReadOnlyList<CourseSectionLookupItem>>
            GetLecturersAsync(
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<CourseSectionLookupItem> items =
                new List<CourseSectionLookupItem>
                {
                    new(1, "LEC001 - Test Lecturer")
                };

            return Task.FromResult(items);
        }
    }
}
