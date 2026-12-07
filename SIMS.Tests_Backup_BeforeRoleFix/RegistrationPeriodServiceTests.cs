
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Contracts.RegistrationPeriods;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;
using SIMS.Domain.CourseEnrollment;

using Xunit;

namespace SIMS.Tests;

public sealed class RegistrationPeriodServiceTests
{
    // ==========================================
    // 1. Test Data Factory
    // ==========================================

    private static DateTime SchoolNow()
    {
        return DateTime.UtcNow.AddHours(7);
    }

    private static RegistrationPeriod PlannedPeriod()
    {
        var now = SchoolNow();

        return new RegistrationPeriod
        {
            RegistrationPeriodId = 1,
            SemesterId = 1,
            PeriodName = "Main Registration",
            StartAt = now.AddDays(-1),
            EndAt = now.AddDays(1),
            Status = "Planned"
        };
    }

    private static RegistrationPeriod ClosedPeriod()
    {
        var now = SchoolNow();

        return new RegistrationPeriod
        {
            RegistrationPeriodId = 2,
            SemesterId = 2,
            PeriodName = "Previous Registration",
            StartAt = now.AddDays(-30),
            EndAt = now.AddDays(-20),
            Status = "Closed"
        };
    }

    private static CreateRegistrationPeriodRequest
        ValidCreateRequest()
    {
        var now = SchoolNow();

        return new CreateRegistrationPeriodRequest
        {
            SemesterId = 1,
            PeriodName = "New Registration",
            StartAt = now.AddDays(5),
            EndAt = now.AddDays(10)
        };
    }

    private static UpdateRegistrationPeriodRequest
        ValidUpdateRequest()
    {
        var now = SchoolNow();

        return new UpdateRegistrationPeriodRequest
        {
            RegistrationPeriodId = 1,
            SemesterId = 1,
            PeriodName = "Updated Registration",
            StartAt = now.AddDays(2),
            EndAt = now.AddDays(4)
        };
    }

    private static UpdateRegistrationPeriodStatusRequest
        StatusRequest(string status)
    {
        return new UpdateRegistrationPeriodStatusRequest
        {
            RegistrationPeriodId = 1,
            Status = status
        };
    }

    private static RegistrationPeriodService CreateService(
        FakeRegistrationPeriodRepository repository,
        FakeUnitOfWork? unitOfWork = null)
    {
        return new RegistrationPeriodService(
            repository,
            unitOfWork ?? new FakeUnitOfWork());
    }

    // ==========================================
    // 2. GetAll Tests
    // ==========================================

    [Fact]
    public async Task GetAll_WithData_ReturnsAll()
    {
        var repository = new FakeRegistrationPeriodRepository();

        repository.Periods.Add(PlannedPeriod());
        repository.Periods.Add(ClosedPeriod());

        var service = CreateService(repository);

        var result = await service.GetAllAsync();

        Assert.Equal(2, result.Count);
        Assert.Contains(result, x =>
            x.RegistrationPeriodId == 1);
        Assert.Contains(result, x =>
            x.RegistrationPeriodId == 2);
    }

    [Fact]
    public async Task GetAll_Empty_ReturnsEmpty()
    {
        var repository = new FakeRegistrationPeriodRepository();
        var service = CreateService(repository);

        var result = await service.GetAllAsync();

        Assert.Empty(result);
    }

    // ==========================================
    // 3. GetById Tests
    // ==========================================

    [Fact]
    public async Task GetById_Existing_ReturnsDto()
    {
        var repository = new FakeRegistrationPeriodRepository();
        repository.Periods.Add(PlannedPeriod());

        var service = CreateService(repository);

        var result = await service.GetByIdAsync(1);

        Assert.NotNull(result);
        Assert.Equal(1, result.RegistrationPeriodId);
        Assert.Equal(1, result.SemesterId);
        Assert.Equal("Main Registration", result.PeriodName);
        Assert.Equal("Planned", result.Status);
    }

    [Fact]
    public async Task GetById_NotFound_ReturnsNull()
    {
        var repository = new FakeRegistrationPeriodRepository();
        var service = CreateService(repository);

        var result = await service.GetByIdAsync(999);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetById_InvalidId_ReturnsNull()
    {
        var repository = new FakeRegistrationPeriodRepository();
        var service = CreateService(repository);

        var result = await service.GetByIdAsync(0);

        Assert.Null(result);
    }

    // ==========================================
    // 4. Search Tests
    // ==========================================

    [Fact]
    public async Task Search_BySemester_ReturnsMatch()
    {
        var repository = new FakeRegistrationPeriodRepository();

        repository.Periods.Add(PlannedPeriod());
        repository.Periods.Add(ClosedPeriod());

        var service = CreateService(repository);

        var result = await service.SearchAsync(
            semesterId: 2,
            status: null,
            keyword: null);

        var period = Assert.Single(result);

        Assert.Equal(2, period.SemesterId);
    }

    [Fact]
    public async Task Search_ByStatus_ReturnsMatch()
    {
        var repository = new FakeRegistrationPeriodRepository();

        repository.Periods.Add(PlannedPeriod());
        repository.Periods.Add(ClosedPeriod());

        var service = CreateService(repository);

        var result = await service.SearchAsync(
            semesterId: null,
            status: "Closed",
            keyword: null);

        var period = Assert.Single(result);

        Assert.Equal("Closed", period.Status);
    }

    [Fact]
    public async Task Search_ByKeyword_ReturnsMatch()
    {
        var repository = new FakeRegistrationPeriodRepository();

        repository.Periods.Add(PlannedPeriod());
        repository.Periods.Add(ClosedPeriod());

        var service = CreateService(repository);

        var result = await service.SearchAsync(
            null,
            null,
            "Main");

        var period = Assert.Single(result);

        Assert.Equal("Main Registration", period.PeriodName);
    }

    [Fact]
    public async Task Search_InvalidSemester_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();
        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.SearchAsync(0, null, null));
    }

    [Fact]
    public async Task Search_InvalidStatus_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();
        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.SearchAsync(
                null,
                "Invalid",
                null));
    }

    // ==========================================
    // 5. Create Tests
    // ==========================================

    [Fact]
    public async Task Create_Valid_SavesPlannedPeriod()
    {
        var repository = new FakeRegistrationPeriodRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = CreateService(repository, unitOfWork);

        var result = await service.CreateAsync(
            ValidCreateRequest());

        Assert.Equal("Planned", result.Status);
        Assert.Equal("New Registration", result.PeriodName);

        Assert.Single(repository.Periods);
        Assert.Equal(1, repository.AddCount);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Create_InvalidSemesterId_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();
        var service = CreateService(repository);

        var request = ValidCreateRequest();
        request.SemesterId = 0;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Equal(0, repository.AddCount);
    }

    [Fact]
    public async Task Create_SemesterNotFound_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();
        repository.ValidSemesterIds.Clear();

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(repository, unitOfWork);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(
                ValidCreateRequest()));

        Assert.Equal(0, repository.AddCount);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Create_BlankName_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();
        var service = CreateService(repository);

        var request = ValidCreateRequest();
        request.PeriodName = "   ";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Equal(0, repository.AddCount);
    }

    [Fact]
    public async Task Create_NameTooLong_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();
        var service = CreateService(repository);

        var request = ValidCreateRequest();
        request.PeriodName = new string('A', 101);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Equal(0, repository.AddCount);
    }

    [Fact]
    public async Task Create_StartAfterEnd_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();
        var service = CreateService(repository);

        var request = ValidCreateRequest();

        request.StartAt = SchoolNow().AddDays(10);
        request.EndAt = SchoolNow().AddDays(5);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Equal(0, repository.AddCount);
    }

    [Fact]
    public async Task Create_OverlappingPeriod_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();

        repository.Periods.Add(PlannedPeriod());

        var service = CreateService(repository);

        var request = ValidCreateRequest();
        request.StartAt = SchoolNow().AddHours(-2);
        request.EndAt = SchoolNow().AddHours(2);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Equal(0, repository.AddCount);
    }

    [Fact]
    public async Task Create_NonOverlappingPeriod_Succeeds()
    {
        var repository = new FakeRegistrationPeriodRepository();

        repository.Periods.Add(PlannedPeriod());

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(repository, unitOfWork);

        var result = await service.CreateAsync(
            ValidCreateRequest());

        Assert.Equal("Planned", result.Status);
        Assert.Equal(2, repository.Periods.Count);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    // ==========================================
    // 6. Update Information Tests
    // ==========================================

    [Fact]
    public async Task Update_Planned_Succeeds()
    {
        var repository = new FakeRegistrationPeriodRepository();

        repository.Periods.Add(PlannedPeriod());

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(repository, unitOfWork);

        var result = await service.UpdateAsync(
            ValidUpdateRequest());

        Assert.True(result);
        Assert.Equal(
            "Updated Registration",
            repository.Periods[0].PeriodName);

        Assert.True(repository.UpdateCalled);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Update_NotFound_ReturnsFalse()
    {
        var repository = new FakeRegistrationPeriodRepository();
        var service = CreateService(repository);

        var result = await service.UpdateAsync(
            ValidUpdateRequest());

        Assert.False(result);
    }

    [Fact]
    public async Task Update_OpenPeriod_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();

        var existing = PlannedPeriod();
        existing.Status = "Open";

        repository.Periods.Add(existing);

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(repository, unitOfWork);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(
                ValidUpdateRequest()));

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Update_ClosedPeriod_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();

        var existing = PlannedPeriod();
        existing.Status = "Closed";

        repository.Periods.Add(existing);

        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(
                ValidUpdateRequest()));
    }

    [Fact]
    public async Task Update_OverlappingPeriod_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();

        repository.Periods.Add(PlannedPeriod());

        var other = PlannedPeriod();
        other.RegistrationPeriodId = 3;
        other.PeriodName = "Other Registration";
        other.StartAt = SchoolNow().AddDays(3);
        other.EndAt = SchoolNow().AddDays(7);

        repository.Periods.Add(other);

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(repository, unitOfWork);

        var request = ValidUpdateRequest();

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Update_InvalidDates_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();

        repository.Periods.Add(PlannedPeriod());

        var service = CreateService(repository);

        var request = ValidUpdateRequest();
        request.EndAt = request.StartAt;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));
    }

    // ==========================================
    // 7. Change Status Tests
    // ==========================================

    [Fact]
    public async Task Status_PlannedToOpen_Succeeds()
    {
        var repository = new FakeRegistrationPeriodRepository();

        repository.Periods.Add(PlannedPeriod());

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(repository, unitOfWork);

        var result = await service.UpdateStatusAsync(
            StatusRequest("Open"));

        Assert.True(result);
        Assert.Equal("Open", repository.Periods[0].Status);
        Assert.True(repository.UpdateCalled);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Status_PlannedToOpen_BeforeStart_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();

        var period = PlannedPeriod();
        period.StartAt = SchoolNow().AddDays(2);
        period.EndAt = SchoolNow().AddDays(3);

        repository.Periods.Add(period);

        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateStatusAsync(
                StatusRequest("Open")));

        Assert.Equal("Planned", period.Status);
    }

    [Fact]
    public async Task Status_PlannedToOpen_AfterEnd_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();

        var period = PlannedPeriod();
        period.StartAt = SchoolNow().AddDays(-5);
        period.EndAt = SchoolNow().AddDays(-1);

        repository.Periods.Add(period);

        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateStatusAsync(
                StatusRequest("Open")));

        Assert.Equal("Planned", period.Status);
    }

    [Fact]
    public async Task Status_OtherOpenPeriod_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();

        repository.Periods.Add(PlannedPeriod());

        var other = PlannedPeriod();
        other.RegistrationPeriodId = 3;
        other.Status = "Open";

        repository.Periods.Add(other);

        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateStatusAsync(
                StatusRequest("Open")));
    }

    [Fact]
    public async Task Status_OpenToClosed_Succeeds()
    {
        var repository = new FakeRegistrationPeriodRepository();

        var period = PlannedPeriod();
        period.Status = "Open";

        repository.Periods.Add(period);

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(repository, unitOfWork);

        var result = await service.UpdateStatusAsync(
            StatusRequest("Closed"));

        Assert.True(result);
        Assert.Equal("Closed", period.Status);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Status_ClosedToOpen_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();

        var period = PlannedPeriod();
        period.Status = "Closed";

        repository.Periods.Add(period);

        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateStatusAsync(
                StatusRequest("Open")));
    }

    [Fact]
    public async Task Status_PlannedToClosed_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();

        repository.Periods.Add(PlannedPeriod());

        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateStatusAsync(
                StatusRequest("Closed")));
    }

    [Fact]
    public async Task Status_SameStatus_DoesNotSave()
    {
        var repository = new FakeRegistrationPeriodRepository();

        repository.Periods.Add(PlannedPeriod());

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(repository, unitOfWork);

        var result = await service.UpdateStatusAsync(
            StatusRequest("Planned"));

        Assert.True(result);
        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Status_InvalidValue_Throws()
    {
        var repository = new FakeRegistrationPeriodRepository();

        repository.Periods.Add(PlannedPeriod());

        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateStatusAsync(
                StatusRequest("Unknown")));
    }

    // ==========================================
    // 8. Fake RegistrationPeriod Repository
    // ==========================================

    private sealed class FakeRegistrationPeriodRepository
        : IRegistrationPeriodRepository
    {
        public List<RegistrationPeriod> Periods { get; }
            = new();

        public HashSet<int> ValidSemesterIds { get; }
            = new() { 1, 2, 3 };

        public int AddCount { get; private set; }

        public bool UpdateCalled { get; private set; }

        public Task<IReadOnlyList<RegistrationPeriod>>
            GetAllAsync(
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<RegistrationPeriod> result = Periods
                .OrderByDescending(x => x.StartAt)
                .ThenByDescending(x => x.RegistrationPeriodId)
                .ToList();

            return Task.FromResult(result);
        }

        public Task<RegistrationPeriod?> GetByIdAsync(
            int registrationPeriodId,
            CancellationToken cancellationToken = default)
        {
            var result = Periods.FirstOrDefault(x =>
                x.RegistrationPeriodId == registrationPeriodId);

            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<RegistrationPeriod>>
            SearchAsync(
                int? semesterId,
                string? status,
                string? keyword,
                CancellationToken cancellationToken = default)
        {
            IEnumerable<RegistrationPeriod> query = Periods;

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

            IReadOnlyList<RegistrationPeriod> result =
                query.OrderByDescending(x => x.StartAt)
                    .ToList();

            return Task.FromResult(result);
        }

        public Task<bool> SemesterExistsAsync(
            int semesterId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                ValidSemesterIds.Contains(semesterId));
        }

        public Task<bool> HasOverlappingPeriodAsync(
            int semesterId,
            DateTime startAt,
            DateTime endAt,
            int? excludeRegistrationPeriodId = null,
            CancellationToken cancellationToken = default)
        {
            var exists = Periods.Any(x =>
                x.SemesterId == semesterId
                && x.StartAt < endAt
                && startAt < x.EndAt
                && (
                    !excludeRegistrationPeriodId.HasValue
                    || x.RegistrationPeriodId
                        != excludeRegistrationPeriodId.Value
                ));

            return Task.FromResult(exists);
        }

        public Task<bool> HasOtherOpenPeriodAsync(
            int semesterId,
            int? excludeRegistrationPeriodId = null,
            CancellationToken cancellationToken = default)
        {
            var exists = Periods.Any(x =>
                x.SemesterId == semesterId
                && x.Status == "Open"
                && (
                    !excludeRegistrationPeriodId.HasValue
                    || x.RegistrationPeriodId
                        != excludeRegistrationPeriodId.Value
                ));

            return Task.FromResult(exists);
        }

        public Task AddAsync(
            RegistrationPeriod registrationPeriod,
            CancellationToken cancellationToken = default)
        {
            registrationPeriod.RegistrationPeriodId =
                Periods.Count == 0
                    ? 1
                    : Periods.Max(x => x.RegistrationPeriodId) + 1;

            Periods.Add(registrationPeriod);

            AddCount++;

            return Task.CompletedTask;
        }

        public void Update(
            RegistrationPeriod registrationPeriod)
        {
            UpdateCalled = true;
        }
    }

    // ==========================================
    // 9. Fake Unit of Work
    // ==========================================

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }

        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            SaveCount++;

            return Task.FromResult(1);
        }
    }
}
