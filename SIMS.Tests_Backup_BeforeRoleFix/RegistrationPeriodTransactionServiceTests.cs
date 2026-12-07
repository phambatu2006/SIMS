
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

public sealed class RegistrationPeriodTransactionServiceTests
{
    // ==========================================
    // 1. Test Data
    // ==========================================

    private static DateTime SchoolNow()
        => DateTime.UtcNow.AddHours(7);

    private static RegistrationPeriod Period(
        int semesterId = 1,
        string status = "Planned")
    {
        return new RegistrationPeriod
        {
            RegistrationPeriodId = 10,
            SemesterId = semesterId,
            PeriodName = "Test Registration",
            StartAt = SchoolNow().AddDays(-1),
            EndAt = SchoolNow().AddDays(1),
            Status = status
        };
    }

    private static CreateRegistrationPeriodRequest
        CreateRequest()
    {
        return new CreateRegistrationPeriodRequest
        {
            SemesterId = 1,
            PeriodName = "New Period",
            StartAt = SchoolNow().AddDays(2),
            EndAt = SchoolNow().AddDays(5)
        };
    }

    private static UpdateRegistrationPeriodRequest
        UpdateRequest(int newSemesterId = 2)
    {
        return new UpdateRegistrationPeriodRequest
        {
            RegistrationPeriodId = 10,
            SemesterId = newSemesterId,
            PeriodName = "Updated Period",
            StartAt = SchoolNow().AddDays(2),
            EndAt = SchoolNow().AddDays(5)
        };
    }

    private static UpdateRegistrationPeriodStatusRequest
        StatusRequest(string status)
    {
        return new UpdateRegistrationPeriodStatusRequest
        {
            RegistrationPeriodId = 10,
            Status = status
        };
    }

    private static RegistrationPeriodService MakeService(
        FakeRepository repository,
        FakeUnitOfWork unitOfWork,
        FakeTransaction transaction)
    {
        repository.Transaction = transaction;
        unitOfWork.Transaction = transaction;

        return new RegistrationPeriodService(
            repository,
            unitOfWork,
            transaction);
    }

    // ==========================================
    // 2. Create Transaction Tests
    // ==========================================

    [Fact]
    public async Task Create_UsesSemesterLock()
    {
        var repo = new FakeRepository();
        var uow = new FakeUnitOfWork();
        var tx = new FakeTransaction();

        var service = MakeService(repo, uow, tx);

        var result = await service.CreateAsync(
            CreateRequest());

        Assert.Equal("Planned", result.Status);
        Assert.Equal(new[] { 1 }, tx.LastSemesterIds);
        Assert.Equal(1, tx.ExecutionCount);

        Assert.True(repo.CheckedSemesterInsideLock);
        Assert.True(repo.CheckedOverlapInsideLock);
        Assert.True(repo.AddedInsideLock);
        Assert.True(uow.SavedInsideLock);

        Assert.Equal(1, uow.SaveCount);
    }

    [Fact]
    public async Task Create_OverlapRejectedInsideLock()
    {
        var repo = new FakeRepository
        {
            OverlapExists = true
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeTransaction();

        var service = MakeService(repo, uow, tx);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(CreateRequest()));

        Assert.Equal(new[] { 1 }, tx.LastSemesterIds);
        Assert.True(repo.CheckedOverlapInsideLock);

        Assert.Equal(0, repo.AddCount);
        Assert.Equal(0, uow.SaveCount);
    }

    // ==========================================
    // 3. Update Transaction Tests
    // ==========================================

    [Fact]
    public async Task Update_LocksOldAndNewSemesters()
    {
        var repo = new FakeRepository
        {
            CurrentPeriod = Period(semesterId: 1)
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeTransaction();

        var service = MakeService(repo, uow, tx);

        var updated = await service.UpdateAsync(
            UpdateRequest(newSemesterId: 2));

        Assert.True(updated);

        Assert.Equal(
            new[] { 1, 2 },
            tx.LastSemesterIds.OrderBy(x => x).ToArray());

        Assert.Equal(2, repo.ReadCount);
        Assert.True(repo.LastReadInsideLock);

        Assert.True(repo.UpdatedInsideLock);
        Assert.True(uow.SavedInsideLock);

        Assert.Equal(2, repo.CurrentPeriod!.SemesterId);
        Assert.Equal(1, uow.SaveCount);
    }

    [Fact]
    public async Task Update_SameSemester_UsesOneDistinctLock()
    {
        var repo = new FakeRepository
        {
            CurrentPeriod = Period(semesterId: 1)
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeTransaction();

        var service = MakeService(repo, uow, tx);

        var updated = await service.UpdateAsync(
            UpdateRequest(newSemesterId: 1));

        Assert.True(updated);

        Assert.Equal(
            new[] { 1 },
            tx.LastSemesterIds.Distinct().ToArray());

        Assert.Equal(1, uow.SaveCount);
    }

    [Fact]
    public async Task Update_SemesterChangedDuringLock_Rejects()
    {
        var repo = new FakeRepository
        {
            CurrentPeriod = Period(semesterId: 1),
            LockedPeriod = Period(semesterId: 3)
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeTransaction();

        var service = MakeService(repo, uow, tx);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(
                UpdateRequest(newSemesterId: 2)));

        Assert.Equal(
            new[] { 1, 2 },
            tx.LastSemesterIds.OrderBy(x => x).ToArray());

        Assert.Equal(2, repo.ReadCount);
        Assert.Equal(0, repo.UpdateCount);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task Update_OpenPeriod_RejectsWithoutSaving()
    {
        var repo = new FakeRepository
        {
            CurrentPeriod = Period(
                semesterId: 1,
                status: "Open")
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeTransaction();

        var service = MakeService(repo, uow, tx);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(
                UpdateRequest(newSemesterId: 1)));

        Assert.True(repo.LastReadInsideLock);
        Assert.Equal(0, uow.SaveCount);
    }

    // ==========================================
    // 4. Status Transaction Tests
    // ==========================================

    [Fact]
    public async Task Status_PlannedToOpen_UsesLock()
    {
        var repo = new FakeRepository
        {
            CurrentPeriod = Period()
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeTransaction();

        var service = MakeService(repo, uow, tx);

        var result = await service.UpdateStatusAsync(
            StatusRequest("Open"));

        Assert.True(result);
        Assert.Equal(new[] { 1 }, tx.LastSemesterIds);

        Assert.Equal(2, repo.ReadCount);
        Assert.True(repo.LastReadInsideLock);
        Assert.True(repo.CheckedOpenInsideLock);

        Assert.True(repo.UpdatedInsideLock);
        Assert.True(uow.SavedInsideLock);

        Assert.Equal("Open", repo.CurrentPeriod!.Status);
        Assert.Equal(1, uow.SaveCount);
    }

    [Fact]
    public async Task Status_AnotherOpenPeriod_Rejects()
    {
        var repo = new FakeRepository
        {
            CurrentPeriod = Period(),
            OtherOpenExists = true
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeTransaction();

        var service = MakeService(repo, uow, tx);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateStatusAsync(
                StatusRequest("Open")));

        Assert.True(repo.CheckedOpenInsideLock);
        Assert.Equal("Planned", repo.CurrentPeriod!.Status);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task Status_SemesterChangedDuringLock_Rejects()
    {
        var repo = new FakeRepository
        {
            CurrentPeriod = Period(semesterId: 1),
            LockedPeriod = Period(semesterId: 2)
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeTransaction();

        var service = MakeService(repo, uow, tx);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateStatusAsync(
                StatusRequest("Open")));

        Assert.Equal(new[] { 1 }, tx.LastSemesterIds);
        Assert.Equal(2, repo.ReadCount);

        Assert.Equal(0, repo.UpdateCount);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task Status_Unchanged_DoesNotSave()
    {
        var repo = new FakeRepository
        {
            CurrentPeriod = Period()
        };

        var uow = new FakeUnitOfWork();
        var tx = new FakeTransaction();

        var service = MakeService(repo, uow, tx);

        var result = await service.UpdateStatusAsync(
            StatusRequest("Planned"));

        Assert.True(result);
        Assert.Equal(1, tx.ExecutionCount);

        Assert.Equal(0, repo.UpdateCount);
        Assert.Equal(0, uow.SaveCount);
    }

    // ==========================================
    // 5. Fake Transaction
    // ==========================================

    private sealed class FakeTransaction
        : IRegistrationPeriodTransaction
    {
        public bool IsInsideAction { get; private set; }

        public int ExecutionCount { get; private set; }

        public int[] LastSemesterIds { get; private set; }
            = Array.Empty<int>();

        public Task<T> ExecuteAsync<T>(
            int semesterId,
            Func<CancellationToken, Task<T>> action,
            CancellationToken cancellationToken = default)
        {
            return ExecuteAsync(
                new[] { semesterId },
                action,
                cancellationToken);
        }

        public async Task<T> ExecuteAsync<T>(
            IReadOnlyCollection<int> semesterIds,
            Func<CancellationToken, Task<T>> action,
            CancellationToken cancellationToken = default)
        {
            LastSemesterIds = semesterIds
                .Distinct()
                .OrderBy(x => x)
                .ToArray();

            ExecutionCount++;

            if (IsInsideAction)
            {
                throw new InvalidOperationException(
                    "Nested test transaction detected.");
            }

            IsInsideAction = true;

            try
            {
                return await action(cancellationToken);
            }
            finally
            {
                IsInsideAction = false;
            }
        }
    }

    // ==========================================
    // 6. Fake Repository
    // ==========================================

    private sealed class FakeRepository
        : IRegistrationPeriodRepository
    {
        public FakeTransaction? Transaction { get; set; }

        public RegistrationPeriod? CurrentPeriod { get; set; }

        // Used to simulate a different database row
        // after the transaction lock is acquired.
        public RegistrationPeriod? LockedPeriod { get; set; }

        public bool OverlapExists { get; set; }

        public bool OtherOpenExists { get; set; }

        public int ReadCount { get; private set; }

        public int AddCount { get; private set; }

        public int UpdateCount { get; private set; }

        public bool LastReadInsideLock { get; private set; }

        public bool CheckedSemesterInsideLock
        { get; private set; }

        public bool CheckedOverlapInsideLock
        { get; private set; }

        public bool CheckedOpenInsideLock
        { get; private set; }

        public bool AddedInsideLock
        { get; private set; }

        public bool UpdatedInsideLock
        { get; private set; }

        public Task<IReadOnlyList<RegistrationPeriod>>
            GetAllAsync(
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<RegistrationPeriod> result =
                CurrentPeriod == null
                    ? new List<RegistrationPeriod>()
                    : new List<RegistrationPeriod>
                    {
                        CurrentPeriod
                    };

            return Task.FromResult(result);
        }

        public Task<RegistrationPeriod?> GetByIdAsync(
            int registrationPeriodId,
            CancellationToken cancellationToken = default)
        {
            ReadCount++;

            LastReadInsideLock =
                Transaction?.IsInsideAction == true;

            var period =
                LastReadInsideLock &&
                LockedPeriod != null
                    ? LockedPeriod
                    : CurrentPeriod;

            if (period?.RegistrationPeriodId !=
                registrationPeriodId)
            {
                period = null;
            }

            return Task.FromResult(period);
        }

        public Task<IReadOnlyList<RegistrationPeriod>>
            SearchAsync(
                int? semesterId,
                string? status,
                string? keyword,
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<RegistrationPeriod> result =
                new List<RegistrationPeriod>();

            return Task.FromResult(result);
        }

        public Task<bool> SemesterExistsAsync(
            int semesterId,
            CancellationToken cancellationToken = default)
        {
            CheckedSemesterInsideLock =
                Transaction?.IsInsideAction == true;

            return Task.FromResult(
                semesterId is 1 or 2 or 3);
        }

        public Task<bool> HasOverlappingPeriodAsync(
            int semesterId,
            DateTime startAt,
            DateTime endAt,
            int? excludeRegistrationPeriodId = null,
            CancellationToken cancellationToken = default)
        {
            CheckedOverlapInsideLock =
                Transaction?.IsInsideAction == true;

            return Task.FromResult(OverlapExists);
        }

        public Task<bool> HasOtherOpenPeriodAsync(
            int semesterId,
            int? excludeRegistrationPeriodId = null,
            CancellationToken cancellationToken = default)
        {
            CheckedOpenInsideLock =
                Transaction?.IsInsideAction == true;

            return Task.FromResult(OtherOpenExists);
        }

        public Task AddAsync(
            RegistrationPeriod registrationPeriod,
            CancellationToken cancellationToken = default)
        {
            AddedInsideLock =
                Transaction?.IsInsideAction == true;

            AddCount++;

            registrationPeriod.RegistrationPeriodId = 11;
            CurrentPeriod = registrationPeriod;

            return Task.CompletedTask;
        }

        public void Update(
            RegistrationPeriod registrationPeriod)
        {
            UpdatedInsideLock =
                Transaction?.IsInsideAction == true;

            UpdateCount++;
            CurrentPeriod = registrationPeriod;
        }
    }

    // ==========================================
    // 7. Fake Unit of Work
    // ==========================================

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public FakeTransaction? Transaction { get; set; }

        public int SaveCount { get; private set; }

        public bool SavedInsideLock { get; private set; }

        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            SavedInsideLock =
                Transaction?.IsInsideAction == true;

            SaveCount++;

            return Task.FromResult(1);
        }
    }
}
