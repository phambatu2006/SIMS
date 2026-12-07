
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

using SIMS.Application.Contracts.Enrollments;
using SIMS.Application.Interfaces.Services;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class EnrollmentControllerIntegrationTests
{
    private const string ReadPermission = "enrollments.read";
    private const string ManagePermission = "enrollments.manage";

    // ==========================================
    // 1. Authentication Tests
    // ==========================================

    [Fact]
    public async Task Anonymous_Index_Returns401()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync("/Enrollment");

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
            "/Enrollment/Details/1");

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
            "/Enrollment/Create");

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

        var response = await client.GetAsync("/Enrollment");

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

        var response = await client.GetAsync("/Enrollment");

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
            "/Enrollment/Details/1");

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
            "/Enrollment/Create");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_UpdateStatus_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ReadPermission);

        var response = await client.GetAsync(
            "/Enrollment/UpdateStatus/1");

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
            "/Enrollment/Create");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task Manager_UpdateStatus_Returns200()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var response = await client.GetAsync(
            "/Enrollment/UpdateStatus/1");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    // ==========================================
    // 3. Index / Search / Details Tests
    // ==========================================

    [Fact]
    public async Task Index_DisplaysEnrollmentData()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ReadPermission);

        var response = await client.GetAsync("/Enrollment");

        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Contains(
            "Enrollment Management",
            html);

        Assert.Contains(
            "Registered",
            html);
    }

    [Fact]
    public async Task Search_ValidFilters_CallsService()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ReadPermission);

        var response = await client.GetAsync(
            "/Enrollment/Search" +
            "?studentId=1&sectionId=1&status=Registered");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(1, factory.State.SearchCount);
        Assert.Equal(1, factory.State.LastStudentId);
        Assert.Equal(1, factory.State.LastSectionId);
        Assert.Equal(
            "Registered",
            factory.State.LastSearchStatus);
    }

    [Fact]
    public async Task Search_ServiceValidation_ShowsError()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        factory.State.ThrowSearchValidation = true;

        SetUser(client, ReadPermission);

        var response = await client.GetAsync(
            "/Enrollment/Search?status=Invalid");

        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Contains(
            "Invalid registration status",
            html);
    }

    [Fact]
    public async Task Details_InvalidId_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ReadPermission);

        var response = await client.GetAsync(
            "/Enrollment/Details/0");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Details_NotFound_Returns404()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ReadPermission);

        var response = await client.GetAsync(
            "/Enrollment/Details/999");

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    // ==========================================
    // 4. Anti-Forgery Tests
    // ==========================================

    [Fact]
    public async Task PostCreate_WithoutToken_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        using var form = CreateEnrollmentForm();

        var response = await client.PostAsync(
            "/Enrollment/Create",
            form);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(0, factory.State.CreateCount);
    }

    [Fact]
    public async Task PostUpdate_WithoutToken_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        using var form = UpdateStatusForm();

        var response = await client.PostAsync(
            "/Enrollment/UpdateStatus/1",
            form);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    // ==========================================
    // 5. POST Authorization Tests
    // ==========================================

    [Fact]
    public async Task ReadOnly_PostCreate_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(
            client,
            "/Enrollment/Create");

        SetPermissions(client, ReadPermission);

        using var form = CreateEnrollmentForm(token);

        var response = await client.PostAsync(
            "/Enrollment/Create",
            form);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);

        Assert.Equal(0, factory.State.CreateCount);
    }

    [Fact]
    public async Task ReadOnly_PostUpdate_Returns403()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(
            client,
            "/Enrollment/UpdateStatus/1");

        SetPermissions(client, ReadPermission);

        using var form = UpdateStatusForm(token);

        var response = await client.PostAsync(
            "/Enrollment/UpdateStatus/1",
            form);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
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

        var token = await GetTokenAsync(
            client,
            "/Enrollment/Create");

        using var form = CreateEnrollmentForm(token);

        var response = await client.PostAsync(
            "/Enrollment/Create",
            form);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Equal(1, factory.State.CreateCount);

        var request = Assert.IsType<CreateEnrollmentRequest>(
            factory.State.LastCreate);

        Assert.Equal(1, request.StudentId);
        Assert.Equal(1, request.SectionId);
    }

    [Fact]
    public async Task PostCreate_InvalidStudent_DoesNotSave()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(
            client,
            "/Enrollment/Create");

        using var form = CreateEnrollmentForm(
            token,
            studentId: 0);

        var response = await client.PostAsync(
            "/Enrollment/Create",
            form);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(0, factory.State.CreateCount);
    }

    [Fact]
    public async Task PostCreate_ClosedPeriod_ShowsError()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        factory.State.ThrowCreateValidation = true;

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(
            client,
            "/Enrollment/Create");

        using var form = CreateEnrollmentForm(token);

        var response = await client.PostAsync(
            "/Enrollment/Create",
            form);

        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Contains(
            "Registration period is not open",
            html);

        Assert.Equal(1, factory.State.CreateCount);
    }

    // ==========================================
    // 7. Update Status Tests
    // ==========================================

    [Fact]
    public async Task PostUpdate_Valid_Redirects()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(
            client,
            "/Enrollment/UpdateStatus/1");

        using var form = UpdateStatusForm(
            token,
            status: "Completed");

        var response = await client.PostAsync(
            "/Enrollment/UpdateStatus/1",
            form);

        Assert.Equal(
            HttpStatusCode.Redirect,
            response.StatusCode);

        Assert.Equal(1, factory.State.UpdateCount);

        var request =
            Assert.IsType<UpdateEnrollmentStatusRequest>(
                factory.State.LastUpdate);

        Assert.Equal(1L, request.EnrollmentId);
        Assert.Equal("Completed", request.RegistrationStatus);
    }

    [Fact]
    public async Task PostUpdate_MismatchedId_Returns400()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(
            client,
            "/Enrollment/UpdateStatus/1");

        using var form = UpdateStatusForm(
            token,
            enrollmentId: 2);

        var response = await client.PostAsync(
            "/Enrollment/UpdateStatus/1",
            form);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    [Fact]
    public async Task PostUpdate_NotFound_Returns404()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        factory.State.UpdateResult = false;

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(
            client,
            "/Enrollment/UpdateStatus/1");

        using var form = UpdateStatusForm(token);

        var response = await client.PostAsync(
            "/Enrollment/UpdateStatus/1",
            form);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        Assert.Equal(1, factory.State.UpdateCount);
    }

    [Fact]
    public async Task PostUpdate_InvalidStatus_DoesNotSave()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(
            client,
            "/Enrollment/UpdateStatus/1");

        using var form = UpdateStatusForm(
            token,
            status: "");

        var response = await client.PostAsync(
            "/Enrollment/UpdateStatus/1",
            form);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(0, factory.State.UpdateCount);
    }

    [Fact]
    public async Task PostUpdate_ServiceValidation_ShowsError()
    {
        using var factory = new SimsTestFactory();
        using var client = CreateClient(factory);

        factory.State.ThrowUpdateValidation = true;

        SetUser(client, ManagePermission);

        var token = await GetTokenAsync(
            client,
            "/Enrollment/UpdateStatus/1");

        using var form = UpdateStatusForm(
            token,
            status: "Cancelled");

        var response = await client.PostAsync(
            "/Enrollment/UpdateStatus/1",
            form);

        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Contains(
            "Invalid enrollment status transition",
            html);

        Assert.Equal(1, factory.State.UpdateCount);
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
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = true
            });
    }

    private static void SetUser(
        HttpClient client,
        params string[] permissions)
    {
        client.DefaultRequestHeaders.Remove("X-Test-User");
        client.DefaultRequestHeaders.Add("X-Test-User", "1");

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
        HttpClient client,
        string formUrl)
    {
        var response = await client.GetAsync(formUrl);

        response.EnsureSuccessStatusCode();

        var html = await response.Content.ReadAsStringAsync();

        // Supports different HTML attribute orders.
        var pattern =
            "<input\\b" +
            "(?=[^>]*\\bname=[\"']__RequestVerificationToken[\"'])" +
            "(?=[^>]*\\bvalue=[\"'](?<token>[^\"']+)[\"'])" +
            "[^>]*>";

        var match = Regex.Match(
            html,
            pattern,
            RegexOptions.IgnoreCase);

        Assert.True(
            match.Success,
            "Anti-Forgery Token was not found.");

        return WebUtility.HtmlDecode(
            match.Groups["token"].Value);
    }

    private static FormUrlEncodedContent CreateEnrollmentForm(
        string? token = null,
        int studentId = 1,
        int sectionId = 1)
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("StudentId", studentId.ToString()),
            new("SectionId", sectionId.ToString())
        };

        if (token != null)
        {
            fields.Add(new(
                "__RequestVerificationToken",
                token));
        }

        return new FormUrlEncodedContent(fields);
    }

    private static FormUrlEncodedContent UpdateStatusForm(
        string? token = null,
        long enrollmentId = 1,
        string status = "Completed")
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("EnrollmentId", enrollmentId.ToString()),
            new("RegistrationStatus", status)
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
    // 9. WebApplicationFactory
    // ==========================================

    private sealed class SimsTestFactory
        : WebApplicationFactory<EnrollmentController>
    {
        public EnrollmentTestState State { get; } = new();

        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");

            builder.UseContentRoot(FindWebProjectPath());

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(State);

                // Replace real Enrollment Service.
                services.RemoveAll<IEnrollmentService>();

                services.AddScoped<
                    IEnrollmentService,
                    FakeEnrollmentService>();

                // Replace real dropdown service.
                services.RemoveAll<IEnrollmentLookupService>();

                services.AddScoped<
                    IEnrollmentLookupService,
                    FakeEnrollmentLookupService>();

                // Configure isolated authentication.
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

                if (File.Exists(Path.Combine(
                    path,
                    "SIMS.Web.csproj")))
                {
                    return path;
                }

                var alternativePath = Path.Combine(
                    directory.FullName,
                    "SIMS.Web");

                if (File.Exists(Path.Combine(
                    alternativePath,
                    "SIMS.Web.csproj")))
                {
                    return alternativePath;
                }

                directory = directory.Parent;
            }

            throw new DirectoryNotFoundException(
                "Could not locate SIMS.Web project directory.");
        }
    }

    // ==========================================
    // 10. Test Authentication Handler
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
                    "Enrollment Test User")
            };

            var permissions = Request.Headers[
                "X-Test-Permissions"]
                .ToString()
                .Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries |
                    StringSplitOptions.TrimEntries);

            foreach (var permission in permissions)
            {
                claims.Add(
                    new Claim("Permission", permission));
            }

            var identity = new ClaimsIdentity(claims, "Test");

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
    // 11. Fake Test State
    // ==========================================

    private sealed class EnrollmentTestState
    {
        public int SearchCount { get; set; }
        public int CreateCount { get; set; }
        public int UpdateCount { get; set; }

        public int? LastStudentId { get; set; }
        public int? LastSectionId { get; set; }
        public string? LastSearchStatus { get; set; }

        public CreateEnrollmentRequest? LastCreate { get; set; }
        public UpdateEnrollmentStatusRequest? LastUpdate { get; set; }

        public bool UpdateResult { get; set; } = true;

        public bool ThrowSearchValidation { get; set; }
        public bool ThrowCreateValidation { get; set; }
        public bool ThrowUpdateValidation { get; set; }
    }

    // ==========================================
    // 12. Fake Enrollment Service
    // ==========================================

    private sealed class FakeEnrollmentService
        : IEnrollmentService
    {
        private readonly EnrollmentTestState _state;

        public FakeEnrollmentService(
            EnrollmentTestState state)
        {
            _state = state;
        }

        public Task<IReadOnlyList<EnrollmentDto>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<EnrollmentDto> items =
                new List<EnrollmentDto>
                {
                    GetEnrollment()
                };

            return Task.FromResult(items);
        }

        public Task<EnrollmentDto?> GetByIdAsync(
            long enrollmentId,
            CancellationToken cancellationToken = default)
        {
            EnrollmentDto? result =
                enrollmentId == 1
                    ? GetEnrollment()
                    : null;

            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<EnrollmentDto>> SearchAsync(
            int? studentId,
            int? sectionId,
            string? status,
            CancellationToken cancellationToken = default)
        {
            _state.SearchCount++;
            _state.LastStudentId = studentId;
            _state.LastSectionId = sectionId;
            _state.LastSearchStatus = status;

            if (_state.ThrowSearchValidation)
            {
                throw new ValidationException(
                    "Invalid registration status.");
            }

            IReadOnlyList<EnrollmentDto> items =
                new List<EnrollmentDto>
                {
                    GetEnrollment()
                };

            return Task.FromResult(items);
        }

        public Task<EnrollmentDto> CreateAsync(
            CreateEnrollmentRequest request,
            CancellationToken cancellationToken = default)
        {
            _state.CreateCount++;
            _state.LastCreate = request;

            if (_state.ThrowCreateValidation)
            {
                throw new ValidationException(
                    "Registration period is not open.");
            }

            return Task.FromResult(new EnrollmentDto
            {
                EnrollmentId = 2,
                StudentId = request.StudentId,
                SectionId = request.SectionId,
                RegisteredAt = DateTime.UtcNow.AddHours(7),
                RegistrationStatus = "Registered"
            });
        }

        public Task<bool> UpdateStatusAsync(
            UpdateEnrollmentStatusRequest request,
            CancellationToken cancellationToken = default)
        {
            _state.UpdateCount++;
            _state.LastUpdate = request;

            if (_state.ThrowUpdateValidation)
            {
                throw new ValidationException(
                    "Invalid enrollment status transition.");
            }

            return Task.FromResult(_state.UpdateResult);
        }

        private static EnrollmentDto GetEnrollment()
        {
            return new EnrollmentDto
            {
                EnrollmentId = 1,
                StudentId = 1,
                SectionId = 1,
                RegisteredAt = new DateTime(
                    2026, 8, 15, 9, 30, 0),
                RegistrationStatus = "Registered"
            };
        }
    }

    // ==========================================
    // 13. Fake Lookup Service
    // ==========================================

    private sealed class FakeEnrollmentLookupService
        : IEnrollmentLookupService
    {
        public Task<IReadOnlyList<EnrollmentLookupItem>>
            GetStudentsAsync(
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<EnrollmentLookupItem> items =
                new List<EnrollmentLookupItem>
                {
                    new(1, "Student #1"),
                    new(2, "Student #2")
                };

            return Task.FromResult(items);
        }

        public Task<IReadOnlyList<EnrollmentLookupItem>>
            GetSectionsAsync(
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<EnrollmentLookupItem> items =
                new List<EnrollmentLookupItem>
                {
                    new(
                        1,
                        "CS101-01 - Open (Capacity: 30)")
                };

            return Task.FromResult(items);
        }
    }
}
