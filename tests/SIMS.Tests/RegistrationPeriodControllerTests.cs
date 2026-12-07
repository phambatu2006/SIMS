
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.RegistrationPeriods;
using SIMS.Application.Interfaces.Services;
using SIMS.Web.Controllers;

using Xunit;

namespace SIMS.Tests;

public sealed class RegistrationPeriodControllerTests
{
    // ==========================================
    // 1. Test Helpers
    // ==========================================

    private static RegistrationPeriodDto SamplePeriod(
        int id = 1,
        string status = "Planned")
    {
        return new RegistrationPeriodDto
        {
            RegistrationPeriodId = id,
            SemesterId = 1,
            PeriodName = "Main Registration",
            StartAt = new DateTime(2027, 1, 15, 8, 0, 0),
            EndAt = new DateTime(2027, 1, 28, 17, 0, 0),
            Status = status
        };
    }

    private static CreateRegistrationPeriodRequest
        ValidCreateRequest()
    {
        return new CreateRegistrationPeriodRequest
        {
            SemesterId = 1,
            PeriodName = "New Registration",
            StartAt = new DateTime(2027, 2, 1),
            EndAt = new DateTime(2027, 2, 10)
        };
    }

    private static UpdateRegistrationPeriodRequest
        ValidUpdateRequest()
    {
        return new UpdateRegistrationPeriodRequest
        {
            RegistrationPeriodId = 1,
            SemesterId = 1,
            PeriodName = "Updated Registration",
            StartAt = new DateTime(2027, 2, 1),
            EndAt = new DateTime(2027, 2, 10)
        };
    }

    private static UpdateRegistrationPeriodStatusRequest
        StatusRequest(string status = "Open")
    {
        return new UpdateRegistrationPeriodStatusRequest
        {
            RegistrationPeriodId = 1,
            Status = status
        };
    }

    private static RegistrationPeriodController
        CreateController(
            FakePeriodService service,
            FakeLookupService? lookup = null)
    {
        var httpContext = new DefaultHttpContext();

        var controller = new RegistrationPeriodController(
            service,
            lookup ?? new FakeLookupService());

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext
        };

        controller.TempData = new TempDataDictionary(
            httpContext,
            new FakeTempDataProvider());

        return controller;
    }

    // ==========================================
    // 2. Index Tests
    // ==========================================

    [Fact]
    public async Task Index_ReturnsViewWithPeriods()
    {
        var service = new FakePeriodService();

        service.Periods.Add(SamplePeriod());

        var controller = CreateController(service);

        var result = await controller.Index(
            CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);

        var model = Assert.IsAssignableFrom<
            IReadOnlyList<RegistrationPeriodDto>>(
                view.Model);

        Assert.Single(model);
        Assert.Equal("Main Registration",
            model[0].PeriodName);
    }

    [Fact]
    public async Task Index_Empty_ReturnsEmptyList()
    {
        var service = new FakePeriodService();
        var controller = CreateController(service);

        var result = await controller.Index(
            CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);

        var model = Assert.IsAssignableFrom<
            IReadOnlyList<RegistrationPeriodDto>>(
                view.Model);

        Assert.Empty(model);
    }

    [Fact]
    public async Task Index_LoadsSemesterDropdown()
    {
        var service = new FakePeriodService();
        var lookup = new FakeLookupService();

        var controller = CreateController(service, lookup);

        await controller.Index(CancellationToken.None);

        Assert.Equal(1, lookup.CallCount);
        Assert.NotNull(controller.ViewBag.Semesters);
    }

    // ==========================================
    // 3. Search Tests
    // ==========================================

    [Fact]
    public async Task Search_Valid_ReturnsIndexView()
    {
        var service = new FakePeriodService();

        service.Periods.Add(SamplePeriod());
        service.Periods.Add(SamplePeriod(2, "Closed"));

        var controller = CreateController(service);

        var result = await controller.Search(
            1,
            "Closed",
            null,
            CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);

        Assert.Equal("Index", view.ViewName);

        var model = Assert.IsAssignableFrom<
            IReadOnlyList<RegistrationPeriodDto>>(
                view.Model);

        Assert.Single(model);
        Assert.Equal("Closed", model[0].Status);
    }

    [Fact]
    public async Task Search_ValidationError_ReturnsModelError()
    {
        var service = new FakePeriodService
        {
            SearchError = "Invalid status."
        };

        var controller = CreateController(service);

        var result = await controller.Search(
            null,
            "Invalid",
            null,
            CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);

        Assert.Equal("Index", view.ViewName);
        Assert.False(controller.ModelState.IsValid);
    }

    // ==========================================
    // 4. Details Tests
    // ==========================================

    [Fact]
    public async Task Details_Existing_ReturnsView()
    {
        var service = new FakePeriodService();
        service.Periods.Add(SamplePeriod());

        var controller = CreateController(service);

        var result = await controller.Details(
            1,
            CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);

        var model = Assert.IsType<
            RegistrationPeriodDto>(view.Model);

        Assert.Equal(1, model.RegistrationPeriodId);
    }

    [Fact]
    public async Task Details_NotFound_Returns404()
    {
        var controller = CreateController(
            new FakePeriodService());

        var result = await controller.Details(
            999,
            CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Details_InvalidId_Returns400()
    {
        var controller = CreateController(
            new FakePeriodService());

        var result = await controller.Details(
            0,
            CancellationToken.None);

        Assert.IsType<BadRequestResult>(result);
    }

    // ==========================================
    // 5. Create Tests
    // ==========================================

    [Fact]
    public async Task CreateGet_ReturnsEmptyForm()
    {
        var controller = CreateController(
            new FakePeriodService());

        var result = await controller.Create(
            CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);

        Assert.IsType<
            CreateRegistrationPeriodRequest>(view.Model);
    }

    [Fact]
    public async Task CreatePost_Valid_RedirectsToIndex()
    {
        var service = new FakePeriodService();
        var controller = CreateController(service);

        var result = await controller.Create(
            ValidCreateRequest(),
            CancellationToken.None);

        var redirect =
            Assert.IsType<RedirectToActionResult>(result);

        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal(1, service.CreateCount);
        Assert.NotNull(controller.TempData["SuccessMessage"]);
    }

    [Fact]
    public async Task CreatePost_InvalidModel_ReturnsView()
    {
        var service = new FakePeriodService();
        var controller = CreateController(service);

        controller.ModelState.AddModelError(
            "PeriodName",
            "Period name is required.");

        var result = await controller.Create(
            ValidCreateRequest(),
            CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.Equal(0, service.CreateCount);
    }

    [Fact]
    public async Task CreatePost_ServiceError_ReturnsView()
    {
        var service = new FakePeriodService
        {
            CreateError = "Period overlaps."
        };

        var controller = CreateController(service);

        var result = await controller.Create(
            ValidCreateRequest(),
            CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
    }

    // ==========================================
    // 6. Edit Tests
    // ==========================================

    [Fact]
    public async Task EditGet_Planned_ReturnsForm()
    {
        var service = new FakePeriodService();
        service.Periods.Add(SamplePeriod());

        var controller = CreateController(service);

        var result = await controller.Edit(
            1,
            CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);

        var model = Assert.IsType<
            UpdateRegistrationPeriodRequest>(view.Model);

        Assert.Equal(1, model.RegistrationPeriodId);
    }

    [Fact]
    public async Task EditGet_Closed_RedirectsToDetails()
    {
        var service = new FakePeriodService();
        service.Periods.Add(SamplePeriod(1, "Closed"));

        var controller = CreateController(service);

        var result = await controller.Edit(
            1,
            CancellationToken.None);

        var redirect =
            Assert.IsType<RedirectToActionResult>(result);

        Assert.Equal("Details", redirect.ActionName);
        Assert.NotNull(controller.TempData["ErrorMessage"]);
    }

    [Fact]
    public async Task EditGet_NotFound_Returns404()
    {
        var controller = CreateController(
            new FakePeriodService());

        var result = await controller.Edit(
            99,
            CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task EditPost_MismatchedId_Returns400()
    {
        var controller = CreateController(
            new FakePeriodService());

        var result = await controller.Edit(
            2,
            ValidUpdateRequest(),
            CancellationToken.None);

        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task EditPost_Valid_RedirectsToDetails()
    {
        var service = new FakePeriodService();
        service.Periods.Add(SamplePeriod());

        var controller = CreateController(service);

        var result = await controller.Edit(
            1,
            ValidUpdateRequest(),
            CancellationToken.None);

        var redirect =
            Assert.IsType<RedirectToActionResult>(result);

        Assert.Equal("Details", redirect.ActionName);
        Assert.Equal(1, service.UpdateCount);
    }

    [Fact]
    public async Task EditPost_NotFound_Returns404()
    {
        var controller = CreateController(
            new FakePeriodService());

        var result = await controller.Edit(
            1,
            ValidUpdateRequest(),
            CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task EditPost_InvalidModel_DoesNotUpdate()
    {
        var service = new FakePeriodService();
        var controller = CreateController(service);

        controller.ModelState.AddModelError(
            "PeriodName",
            "Required.");

        var result = await controller.Edit(
            1,
            ValidUpdateRequest(),
            CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.Equal(0, service.UpdateCount);
    }

    [Fact]
    public async Task EditPost_ServiceError_ReturnsView()
    {
        var service = new FakePeriodService
        {
            UpdateError = "Cannot edit Open period."
        };

        service.Periods.Add(SamplePeriod());

        var controller = CreateController(service);

        var result = await controller.Edit(
            1,
            ValidUpdateRequest(),
            CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
    }

    // ==========================================
    // 7. ChangeStatus Tests
    // ==========================================

    [Fact]
    public async Task ChangeStatusGet_ReturnsForm()
    {
        var service = new FakePeriodService();
        service.Periods.Add(SamplePeriod());

        var controller = CreateController(service);

        var result = await controller.ChangeStatus(
            1,
            CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);

        var model = Assert.IsType<
            UpdateRegistrationPeriodStatusRequest>(
                view.Model);

        Assert.Equal("Planned", model.Status);
        Assert.NotNull(
            controller.ViewBag.RegistrationPeriod);
    }

    [Fact]
    public async Task ChangeStatusGet_NotFound_Returns404()
    {
        var controller = CreateController(
            new FakePeriodService());

        var result = await controller.ChangeStatus(
            99,
            CancellationToken.None);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task ChangeStatusPost_Valid_Redirects()
    {
        var service = new FakePeriodService();
        service.Periods.Add(SamplePeriod());

        var controller = CreateController(service);

        var result = await controller.ChangeStatus(
            1,
            StatusRequest(),
            CancellationToken.None);

        var redirect =
            Assert.IsType<RedirectToActionResult>(result);

        Assert.Equal("Details", redirect.ActionName);
        Assert.Equal(1, service.StatusCount);
    }

    [Fact]
    public async Task ChangeStatusPost_MismatchedId_Returns400()
    {
        var controller = CreateController(
            new FakePeriodService());

        var result = await controller.ChangeStatus(
            2,
            StatusRequest(),
            CancellationToken.None);

        Assert.IsType<BadRequestResult>(result);
    }

    [Fact]
    public async Task ChangeStatusPost_InvalidModel_ReturnsView()
    {
        var service = new FakePeriodService();
        service.Periods.Add(SamplePeriod());

        var controller = CreateController(service);

        controller.ModelState.AddModelError(
            "Status",
            "Invalid status.");

        var result = await controller.ChangeStatus(
            1,
            StatusRequest("Invalid"),
            CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.Equal(0, service.StatusCount);
    }

    [Fact]
    public async Task ChangeStatusPost_ServiceError_ReturnsView()
    {
        var service = new FakePeriodService
        {
            StatusError = "Outside registration window."
        };

        service.Periods.Add(SamplePeriod());

        var controller = CreateController(service);

        var result = await controller.ChangeStatus(
            1,
            StatusRequest(),
            CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
    }

    // ==========================================
    // 8. Authorization Metadata Tests
    // ==========================================

    [Theory]
    [InlineData("Index", RegistrationPeriodPermissions.View)]
    [InlineData("Search", RegistrationPeriodPermissions.View)]
    [InlineData("Details", RegistrationPeriodPermissions.View)]
    [InlineData("Create", RegistrationPeriodPermissions.Manage)]
    [InlineData("Edit", RegistrationPeriodPermissions.Manage)]
    [InlineData("ChangeStatus", RegistrationPeriodPermissions.Manage)]
    public void Action_HasRequiredAuthorizationPolicy(
        string actionName,
        string expectedPolicy)
    {
        var methods = typeof(RegistrationPeriodController)
            .GetMethods(BindingFlags.Public |
                        BindingFlags.Instance)
            .Where(x => x.Name == actionName)
            .ToList();

        Assert.NotEmpty(methods);

        foreach (var method in methods)
        {
            var attribute = method
                .GetCustomAttribute<AuthorizeAttribute>();

            Assert.NotNull(attribute);
            Assert.Equal(expectedPolicy, attribute.Policy);
        }
    }

    [Theory]
    [InlineData("Create")]
    [InlineData("Edit")]
    [InlineData("ChangeStatus")]
    public void PostAction_HasAntiforgeryAttribute(
        string actionName)
    {
        var methods = typeof(RegistrationPeriodController)
            .GetMethods(BindingFlags.Public |
                        BindingFlags.Instance)
            .Where(x => x.Name == actionName)
            .Where(x => x.GetCustomAttribute<
                HttpPostAttribute>() != null)
            .ToList();

        var method = Assert.Single(methods);

        Assert.NotNull(method.GetCustomAttribute<
            ValidateAntiForgeryTokenAttribute>());
    }

    // ==========================================
    // 9. Fake RegistrationPeriod Service
    // ==========================================

    private sealed class FakePeriodService
        : IRegistrationPeriodService
    {
        public List<RegistrationPeriodDto> Periods { get; }
            = new();

        public int CreateCount { get; private set; }
        public int UpdateCount { get; private set; }
        public int StatusCount { get; private set; }

        public string? SearchError { get; set; }
        public string? CreateError { get; set; }
        public string? UpdateError { get; set; }
        public string? StatusError { get; set; }

        public Task<IReadOnlyList<RegistrationPeriodDto>>
            GetAllAsync(
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<RegistrationPeriodDto> result =
                Periods.ToList();

            return Task.FromResult(result);
        }

        public Task<RegistrationPeriodDto?> GetByIdAsync(
            int registrationPeriodId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                Periods.FirstOrDefault(x =>
                    x.RegistrationPeriodId ==
                    registrationPeriodId));
        }

        public Task<IReadOnlyList<RegistrationPeriodDto>>
            SearchAsync(
                int? semesterId,
                string? status,
                string? keyword,
                CancellationToken cancellationToken = default)
        {
            if (SearchError != null)
            {
                throw new ValidationException(
                    SearchError);
            }

            IEnumerable<RegistrationPeriodDto> query =
                Periods;

            if (semesterId.HasValue)
            {
                query = query.Where(x =>
                    x.SemesterId == semesterId.Value);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(x =>
                    x.Status == status);
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(x =>
                    x.PeriodName.Contains(
                        keyword,
                        StringComparison.OrdinalIgnoreCase));
            }

            IReadOnlyList<RegistrationPeriodDto> result =
                query.ToList();

            return Task.FromResult(result);
        }

        public Task<RegistrationPeriodDto> CreateAsync(
            CreateRegistrationPeriodRequest request,
            CancellationToken cancellationToken = default)
        {
            if (CreateError != null)
            {
                throw new ValidationException(
                    CreateError);
            }

            CreateCount++;

            var dto = new RegistrationPeriodDto
            {
                RegistrationPeriodId = Periods.Count + 1,
                SemesterId = request.SemesterId,
                PeriodName = request.PeriodName,
                StartAt = request.StartAt,
                EndAt = request.EndAt,
                Status = "Planned"
            };

            Periods.Add(dto);

            return Task.FromResult(dto);
        }

        public Task<bool> UpdateAsync(
            UpdateRegistrationPeriodRequest request,
            CancellationToken cancellationToken = default)
        {
            if (UpdateError != null)
            {
                throw new ValidationException(
                    UpdateError);
            }

            var period = Periods.FirstOrDefault(x =>
                x.RegistrationPeriodId ==
                request.RegistrationPeriodId);

            if (period == null)
                return Task.FromResult(false);

            UpdateCount++;

            period.SemesterId = request.SemesterId;
            period.PeriodName = request.PeriodName;
            period.StartAt = request.StartAt;
            period.EndAt = request.EndAt;

            return Task.FromResult(true);
        }

        public Task<bool> UpdateStatusAsync(
            UpdateRegistrationPeriodStatusRequest request,
            CancellationToken cancellationToken = default)
        {
            if (StatusError != null)
            {
                throw new ValidationException(
                    StatusError);
            }

            var period = Periods.FirstOrDefault(x =>
                x.RegistrationPeriodId ==
                request.RegistrationPeriodId);

            if (period == null)
                return Task.FromResult(false);

            StatusCount++;
            period.Status = request.Status;

            return Task.FromResult(true);
        }
    }

    // ==========================================
    // 10. Fake Semester Lookup Service
    // ==========================================

    private sealed class FakeLookupService
        : IRegistrationPeriodLookupService
    {
        public int CallCount { get; private set; }

        public Task<IReadOnlyList<RegistrationPeriodSemesterItem>>
            GetSemestersAsync(
                CancellationToken cancellationToken = default)
        {
            CallCount++;

            IReadOnlyList<RegistrationPeriodSemesterItem> result =
                new List<RegistrationPeriodSemesterItem>
                {
                    new(
                        1,
                        "Semester 1 (2026-2027)"),

                    new(
                        2,
                        "Semester 2 (2026-2027)")
                };

            return Task.FromResult(result);
        }
    }

    // ==========================================
    // 11. Fake TempData Provider
    // ==========================================

    private sealed class FakeTempDataProvider
        : ITempDataProvider
    {
        private IDictionary<string, object>
            _values = new Dictionary<string, object>();

        public IDictionary<string, object> LoadTempData(
            HttpContext context)
        {
            return new Dictionary<string, object>(
                _values);
        }

        public void SaveTempData(
            HttpContext context,
            IDictionary<string, object> values)
        {
            _values = new Dictionary<string, object>(
                values);
        }
    }
}
