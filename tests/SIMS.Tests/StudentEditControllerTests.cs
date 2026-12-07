
using System.ComponentModel.DataAnnotations;
using System.Reflection;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Mvc.ViewFeatures.Infrastructure;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.AdministrativeClasses;
using SIMS.Application.Contracts.Common;
using SIMS.Application.Contracts.Students;
using SIMS.Application.Interfaces.Services;
using SIMS.Web.Controllers;

namespace SIMS.Tests;

public sealed class StudentEditControllerTests
{
    // ==========================================
    // 1. Create a valid update request
    // ==========================================

    private static UpdateStudentRequest ValidRequest()
    {
        return new UpdateStudentRequest
        {
            StudentId = 1,
            StudentCode = "ST001",
            FullName = "Nguyen Van A Updated",
            Email = "student1@school.edu.vn",
            Phone = "0987654321",
            ClassId = 1,
            Status = "Active"
        };
    }

    // ==========================================
    // 2. Create controller with fake services
    // ==========================================

    private static StudentController CreateController(
        FakeStudentService studentService)
    {
        var context = new DefaultHttpContext();

        var controller = new StudentController(
            studentService,
            new FakeClassService())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = context
            }
        };

        controller.TempData = new TempDataDictionary(
            context,
            new TestTempDataProvider());

        return controller;
    }

    // ==========================================
    // 3. Successful update
    // ==========================================

    [Fact]
    public async Task EditPost_ValidRequest_RedirectsToIndex()
    {
        var service = new FakeStudentService
        {
            UpdateResult = true
        };

        var controller = CreateController(service);
        var request = ValidRequest();

        var result = await controller.Edit(
            1, request, CancellationToken.None);

        var redirect =
            Assert.IsType<RedirectToActionResult>(result);

        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal(1, service.UpdateCallCount);
        Assert.Same(request, service.LastRequest);

        Assert.Contains(
            "updated successfully",
            controller.TempData["SuccessMessage"]?.ToString());
    }

    // ==========================================
    // 4. Invalid URL ID
    // ==========================================

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task EditPost_InvalidId_ReturnsBadRequest(
        int id)
    {
        var service = new FakeStudentService();
        var controller = CreateController(service);

        var result = await controller.Edit(
            id, ValidRequest(), CancellationToken.None);

        Assert.IsType<BadRequestResult>(result);
        Assert.Equal(0, service.UpdateCallCount);
    }

    // ==========================================
    // 5. Route and form ID mismatch
    // ==========================================

    [Fact]
    public async Task EditPost_IdMismatch_ReturnsBadRequest()
    {
        var service = new FakeStudentService();
        var controller = CreateController(service);

        var result = await controller.Edit(
            2, ValidRequest(), CancellationToken.None);

        Assert.IsType<BadRequestResult>(result);
        Assert.Equal(0, service.UpdateCallCount);
    }

    // ==========================================
    // 6. Student not found
    // ==========================================

    [Fact]
    public async Task EditPost_StudentNotFound_ReturnsNotFound()
    {
        var service = new FakeStudentService
        {
            UpdateResult = false
        };

        var controller = CreateController(service);

        var result = await controller.Edit(
            1, ValidRequest(), CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
        Assert.Equal(1, service.UpdateCallCount);
    }

    // ==========================================
    // 7. Invalid ModelState
    // ==========================================

    [Fact]
    public async Task EditPost_InvalidModel_ReturnsEditView()
    {
        var service = new FakeStudentService();
        var controller = CreateController(service);

        controller.ModelState.AddModelError(
            "Email",
            "Invalid email address.");

        var request = ValidRequest();

        var result = await controller.Edit(
            1, request, CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);

        Assert.Same(request, view.Model);
        Assert.False(controller.ModelState.IsValid);
        Assert.NotNull(controller.ViewBag.ClassOptions);
        Assert.Equal(0, service.UpdateCallCount);
    }

    // ==========================================
    // 8. Business validation error
    // ==========================================

    [Fact]
    public async Task EditPost_BusinessError_ReturnsEditView()
    {
        var service = new FakeStudentService
        {
            UpdateException = new ValidationException(
                "Student email already exists.")
        };

        var controller = CreateController(service);
        var request = ValidRequest();

        var result = await controller.Edit(
            1, request, CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);

        Assert.Same(request, view.Model);
        Assert.False(controller.ModelState.IsValid);
        Assert.NotNull(controller.ViewBag.ClassOptions);
        Assert.Equal(1, service.UpdateCallCount);

        Assert.Contains(
            controller.ModelState.Values
                .SelectMany(x => x.Errors),
            error => error.ErrorMessage.Contains(
                "Student email already exists"));
    }

    // ==========================================
    // 9. POST security attributes
    // ==========================================

    [Fact]
    public void EditPost_RequiresAuthorizationAndAntiforgery()
    {
        var method = typeof(StudentController)
            .GetMethods(BindingFlags.Public |
                        BindingFlags.Instance)
            .Single(m =>
                m.Name == "Edit" &&
                m.GetCustomAttribute<HttpPostAttribute>()
                    != null);

        var authorization = method
            .GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authorization);

        Assert.Equal(
            StudentPermissions.Update,
            authorization.Policy);

        Assert.NotNull(
            method.GetCustomAttribute<
                ValidateAntiForgeryTokenAttribute>());
    }

    // ==========================================
    // 10. Fake Student Service
    // ==========================================

    private sealed class FakeStudentService : IStudentService
    {
        public bool UpdateResult { get; set; } = true;
        public ValidationException? UpdateException
        {
            get;
            set;
        }
        public int UpdateCallCount { get; private set; }

        public UpdateStudentRequest? LastRequest
        {
            get;
            private set;
        }
        // ======================================
        // Update Student
        // ======================================
        public Task<bool> UpdateAsync(
            UpdateStudentRequest request,
            CancellationToken cancellationToken = default)
        {
            UpdateCallCount++;
            LastRequest = request;

            if (UpdateException != null)
            {
                throw UpdateException;
            }
            return Task.FromResult(UpdateResult);
        }

        // ======================================
        // Get All Students
        // ======================================

        public Task<IReadOnlyList<StudentDto>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<StudentDto>>(
                Array.Empty<StudentDto>());
        }

        // ======================================
        // Get Student By ID
        // ======================================

        public Task<StudentDto?> GetByIdAsync(
            int studentId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<StudentDto?>(null);
        }

        // ======================================
        // Get Student By Code
        // ======================================

        public Task<StudentDto?> GetByCodeAsync(
            string studentCode,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<StudentDto?>(null);
        }

        // ======================================
        // Search & Filter Students
        // NEW: Implements IStudentService.SearchAsync
        // ======================================

        public Task<PaginatedList<StudentDto>> GetPageAsync(
            StudentSearchRequest request,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<StudentDto>> SearchAsync(
            StudentSearchRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            // Return empty data for controller tests.
            // No SQL Server connection is required.
            IReadOnlyList<StudentDto> students =
                Array.Empty<StudentDto>();

            return Task.FromResult(students);
        }

        // ======================================
        // Create Student
        // ======================================

        public Task<StudentDto> CreateAsync(
            CreateStudentRequest request,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException(
                "Create is not part of these tests.");
        }
    }

    // ==========================================
    // 11. Fake Administrative Class Service
    // ==========================================

    private sealed class FakeClassService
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
            return Task.FromResult<
                AdministrativeClassDto?>(null);
        }
    }

    // ==========================================
    // 12. In-memory TempData provider
    // ==========================================

    private sealed class TestTempDataProvider
        : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(
            HttpContext context)
        {
            return new Dictionary<string, object>();
        }

        public void SaveTempData(
            HttpContext context,
            IDictionary<string, object> values)
        {
            // No persistent storage or database writes.
        }
    }
}
