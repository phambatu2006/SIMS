
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Contracts.Enrollments;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;
using SIMS.Domain.CourseEnrollment;

using Xunit;

namespace SIMS.Tests;

public sealed class EnrollmentServiceTests
{
    // ==========================================
    // 1. Test Data Factory
    // ==========================================

    private static DateTime SchoolNow()
    {
        return DateTime.UtcNow.AddHours(7);
    }

    private static Enrollment FirstEnrollment()
    {
        return new Enrollment
        {
            EnrollmentId = 1,
            StudentId = 1,
            SectionId = 1,
            RegisteredAt = SchoolNow().AddDays(-1),
            RegistrationStatus = "Registered"
        };
    }

    private static Enrollment SecondEnrollment()
    {
        return new Enrollment
        {
            EnrollmentId = 2,
            StudentId = 2,
            SectionId = 1,
            RegisteredAt = SchoolNow().AddDays(-2),
            RegistrationStatus = "Completed"
        };
    }

    private static CourseSection OpenSection()
    {
        return new CourseSection
        {
            SectionId = 1,
            SectionCode = "CS101-01",
            CourseId = 1,
            SemesterId = 1,
            LecturerId = 1,
            Capacity = 30,
            Status = "Open"
        };
    }

    private static RegistrationPeriod OpenPeriod()
    {
        var now = SchoolNow();

        return new RegistrationPeriod
        {
            RegistrationPeriodId = 1,
            SemesterId = 1,
            PeriodName = "Test Registration Period",
            StartAt = now.AddDays(-1),
            EndAt = now.AddDays(1),
            Status = "Open"
        };
    }

    private static CreateEnrollmentRequest ValidCreate()
    {
        return new CreateEnrollmentRequest
        {
            StudentId = 1,
            SectionId = 1
        };
    }

    private static UpdateEnrollmentStatusRequest UpdateRequest(
        string status)
    {
        return new UpdateEnrollmentStatusRequest
        {
            EnrollmentId = 1,
            RegistrationStatus = status
        };
    }

    private static EnrollmentService CreateService(
        FakeEnrollmentRepository repository,
        FakeEnrollmentTransaction? transaction = null,
        FakeUnitOfWork? unitOfWork = null)
    {
        return new EnrollmentService(
            repository,
            transaction ?? new FakeEnrollmentTransaction(),
            unitOfWork ?? new FakeUnitOfWork());
    }

    // ==========================================
    // 2. GetAll Tests
    // ==========================================

    [Fact]
    public async Task GetAll_WithData_ReturnsEnrollments()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Enrollments.Add(FirstEnrollment());
        repository.Enrollments.Add(SecondEnrollment());

        var service = CreateService(repository);

        var result = await service.GetAllAsync();

        Assert.Equal(2, result.Count);
        Assert.Contains(result, x => x.EnrollmentId == 1);
        Assert.Contains(result, x => x.EnrollmentId == 2);
    }

    [Fact]
    public async Task GetAll_Empty_ReturnsEmpty()
    {
        var repository = new FakeEnrollmentRepository();
        var service = CreateService(repository);

        var result = await service.GetAllAsync();

        Assert.Empty(result);
    }

    // ==========================================
    // 3. GetById Tests
    // ==========================================

    [Fact]
    public async Task GetById_Existing_ReturnsEnrollment()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Enrollments.Add(FirstEnrollment());

        var service = CreateService(repository);

        var result = await service.GetByIdAsync(1);

        Assert.NotNull(result);
        Assert.Equal(1L, result.EnrollmentId);
        Assert.Equal(1, result.StudentId);
        Assert.Equal(1, result.SectionId);
        Assert.Equal("Registered", result.RegistrationStatus);
    }

    [Fact]
    public async Task GetById_NotFound_ReturnsNull()
    {
        var repository = new FakeEnrollmentRepository();
        var service = CreateService(repository);

        var result = await service.GetByIdAsync(999);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetById_InvalidId_ReturnsNull()
    {
        var repository = new FakeEnrollmentRepository();
        var service = CreateService(repository);

        var result = await service.GetByIdAsync(0);

        Assert.Null(result);
    }

    // ==========================================
    // 4. Search Tests
    // ==========================================

    [Fact]
    public async Task Search_ByStudent_ReturnsMatch()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Enrollments.Add(FirstEnrollment());
        repository.Enrollments.Add(SecondEnrollment());

        var service = CreateService(repository);

        var result = await service.SearchAsync(
            studentId: 2,
            sectionId: null,
            status: null);

        var enrollment = Assert.Single(result);

        Assert.Equal(2, enrollment.StudentId);
    }

    [Fact]
    public async Task Search_BySection_ReturnsMatches()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Enrollments.Add(FirstEnrollment());
        repository.Enrollments.Add(SecondEnrollment());

        var service = CreateService(repository);

        var result = await service.SearchAsync(
            studentId: null,
            sectionId: 1,
            status: null);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task Search_ByStatus_ReturnsMatch()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Enrollments.Add(FirstEnrollment());
        repository.Enrollments.Add(SecondEnrollment());

        var service = CreateService(repository);

        var result = await service.SearchAsync(
            studentId: null,
            sectionId: null,
            status: "Completed");

        var enrollment = Assert.Single(result);

        Assert.Equal(
            "Completed",
            enrollment.RegistrationStatus);
    }

    [Fact]
    public async Task Search_BlankStatus_ReturnsAll()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Enrollments.Add(FirstEnrollment());
        repository.Enrollments.Add(SecondEnrollment());

        var service = CreateService(repository);

        var result = await service.SearchAsync(
            null, null, "   ");

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task Search_InvalidStudentId_Throws()
    {
        var repository = new FakeEnrollmentRepository();
        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.SearchAsync(
                -1, null, null));
    }

    [Fact]
    public async Task Search_InvalidSectionId_Throws()
    {
        var repository = new FakeEnrollmentRepository();
        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.SearchAsync(
                null, 0, null));
    }

    [Fact]
    public async Task Search_InvalidStatus_Throws()
    {
        var repository = new FakeEnrollmentRepository();
        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.SearchAsync(
                null, null, "Unknown"));
    }

    // ==========================================
    // 5. Create Tests
    // ==========================================

    [Fact]
    public async Task Create_Valid_SavesRegisteredEnrollment()
    {
        var repository = new FakeEnrollmentRepository();
        var transaction = new FakeEnrollmentTransaction();
        var unitOfWork = new FakeUnitOfWork();

        var service = CreateService(
            repository,
            transaction,
            unitOfWork);

        var result = await service.CreateAsync(
            ValidCreate());

        Assert.Equal(1, result.StudentId);
        Assert.Equal(1, result.SectionId);
        Assert.Equal("Registered", result.RegistrationStatus);

        Assert.Single(repository.Enrollments);
        Assert.Equal(1, repository.AddCount);
        Assert.Equal(1, unitOfWork.SaveCount);

        Assert.Equal(1, transaction.ExecuteCount);
        Assert.Equal(1, transaction.LastSectionId);

        Assert.True(
            result.RegisteredAt > SchoolNow().AddMinutes(-1));

        Assert.True(
            result.RegisteredAt <= SchoolNow().AddMinutes(1));
    }

    [Fact]
    public async Task Create_ZeroStudentId_Throws()
    {
        var repository = new FakeEnrollmentRepository();
        var transaction = new FakeEnrollmentTransaction();
        var unitOfWork = new FakeUnitOfWork();

        var service = CreateService(
            repository,
            transaction,
            unitOfWork);

        var request = ValidCreate();
        request.StudentId = 0;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Equal(0, transaction.ExecuteCount);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Create_ZeroSectionId_Throws()
    {
        var repository = new FakeEnrollmentRepository();
        var transaction = new FakeEnrollmentTransaction();

        var service = CreateService(
            repository,
            transaction);

        var request = ValidCreate();
        request.SectionId = 0;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Equal(0, transaction.ExecuteCount);
    }

    [Fact]
    public async Task Create_StudentNotFound_Throws()
    {
        var repository = new FakeEnrollmentRepository();

        repository.ValidStudentIds.Clear();

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(
            repository,
            unitOfWork: unitOfWork);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(ValidCreate()));

        Assert.Equal(0, repository.AddCount);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Create_SectionNotFound_Throws()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Sections.Clear();

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(
            repository,
            unitOfWork: unitOfWork);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(ValidCreate()));

        Assert.Equal(0, repository.AddCount);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Create_ClosedSection_Throws()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Sections[0].Status = "Closed";

        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(ValidCreate()));

        Assert.Equal(0, repository.AddCount);
    }

    [Fact]
    public async Task Create_DuplicateActiveEnrollment_Throws()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Enrollments.Add(FirstEnrollment());

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(
            repository,
            unitOfWork: unitOfWork);

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.CreateAsync(ValidCreate()));

        Assert.Contains(
            "active enrollment",
            exception.Message);

        Assert.Equal(0, repository.AddCount);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Create_CompletedEnrollment_Throws()
    {
        var repository = new FakeEnrollmentRepository();

        var existing = FirstEnrollment();
        existing.RegistrationStatus = "Completed";

        repository.Enrollments.Add(existing);

        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(ValidCreate()));

        Assert.Equal(0, repository.AddCount);
    }

    [Fact]
    public async Task Create_CancelledEnrollment_AllowsNew()
    {
        var repository = new FakeEnrollmentRepository();

        var existing = FirstEnrollment();
        existing.RegistrationStatus = "Cancelled";

        repository.Enrollments.Add(existing);

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(
            repository,
            unitOfWork: unitOfWork);

        var result = await service.CreateAsync(
            ValidCreate());

        Assert.Equal("Registered", result.RegistrationStatus);
        Assert.Equal(2, repository.Enrollments.Count);
        Assert.Equal(1, repository.AddCount);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Create_NoRegistrationPeriod_Throws()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Periods.Clear();

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(
            repository,
            unitOfWork: unitOfWork);

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.CreateAsync(ValidCreate()));

        Assert.Contains(
            "Registration period is not open",
            exception.Message);

        Assert.Equal(0, repository.AddCount);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Create_PlannedPeriod_Throws()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Periods[0].Status = "Planned";

        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(ValidCreate()));

        Assert.Equal(0, repository.AddCount);
    }

    [Fact]
    public async Task Create_ExpiredPeriod_Throws()
    {
        var repository = new FakeEnrollmentRepository();

        var now = SchoolNow();

        repository.Periods[0].StartAt =
            now.AddDays(-10);

        repository.Periods[0].EndAt =
            now.AddDays(-1);

        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(ValidCreate()));

        Assert.Equal(0, repository.AddCount);
    }

    [Fact]
    public async Task Create_FuturePeriod_Throws()
    {
        var repository = new FakeEnrollmentRepository();

        var now = SchoolNow();

        repository.Periods[0].StartAt =
            now.AddDays(1);

        repository.Periods[0].EndAt =
            now.AddDays(10);

        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(ValidCreate()));

        Assert.Equal(0, repository.AddCount);
    }

    [Fact]
    public async Task Create_FullSection_Throws()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Sections[0].Capacity = 2;
        repository.RegisteredCount = 2;

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(
            repository,
            unitOfWork: unitOfWork);

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.CreateAsync(ValidCreate()));

        Assert.Contains(
            "Course section is full",
            exception.Message);

        Assert.Equal(0, repository.AddCount);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Create_OneSeatRemaining_Succeeds()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Sections[0].Capacity = 2;
        repository.RegisteredCount = 1;

        var service = CreateService(repository);

        var result = await service.CreateAsync(
            ValidCreate());

        Assert.Equal("Registered", result.RegistrationStatus);
        Assert.Equal(1, repository.AddCount);
    }

    [Fact]
    public async Task Create_InvalidCapacity_Throws()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Sections[0].Capacity = 0;

        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(ValidCreate()));

        Assert.Equal(0, repository.AddCount);
    }

    // ==========================================
    // 6. Update Status Tests
    // ==========================================

    [Fact]
    public async Task Update_RegisteredToCompleted_Saves()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Enrollments.Add(FirstEnrollment());

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(
            repository,
            unitOfWork: unitOfWork);

        var result = await service.UpdateStatusAsync(
            UpdateRequest("Completed"));

        Assert.True(result);

        Assert.Equal(
            "Completed",
            repository.Enrollments[0].RegistrationStatus);

        Assert.True(repository.UpdateCalled);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Update_RegisteredToCancelled_Saves()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Enrollments.Add(FirstEnrollment());

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(
            repository,
            unitOfWork: unitOfWork);

        var result = await service.UpdateStatusAsync(
            UpdateRequest("Cancelled"));

        Assert.True(result);

        Assert.Equal(
            "Cancelled",
            repository.Enrollments[0].RegistrationStatus);

        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Update_SameStatus_DoesNotSave()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Enrollments.Add(FirstEnrollment());

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(
            repository,
            unitOfWork: unitOfWork);

        var result = await service.UpdateStatusAsync(
            UpdateRequest("Registered"));

        Assert.True(result);
        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Update_UnknownEnrollment_ReturnsFalse()
    {
        var repository = new FakeEnrollmentRepository();

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(
            repository,
            unitOfWork: unitOfWork);

        var result = await service.UpdateStatusAsync(
            UpdateRequest("Cancelled"));

        Assert.False(result);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Update_InvalidId_Throws()
    {
        var repository = new FakeEnrollmentRepository();
        var service = CreateService(repository);

        var request = UpdateRequest("Cancelled");
        request.EnrollmentId = 0;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateStatusAsync(request));
    }

    [Fact]
    public async Task Update_InvalidStatus_Throws()
    {
        var repository = new FakeEnrollmentRepository();

        repository.Enrollments.Add(FirstEnrollment());

        var service = CreateService(repository);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateStatusAsync(
                UpdateRequest("Unknown")));
    }

    [Fact]
    public async Task Update_CompletedToRegistered_Throws()
    {
        var repository = new FakeEnrollmentRepository();

        var existing = FirstEnrollment();
        existing.RegistrationStatus = "Completed";

        repository.Enrollments.Add(existing);

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(
            repository,
            unitOfWork: unitOfWork);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateStatusAsync(
                UpdateRequest("Registered")));

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Update_CancelledToRegistered_Throws()
    {
        var repository = new FakeEnrollmentRepository();

        var existing = FirstEnrollment();
        existing.RegistrationStatus = "Cancelled";

        repository.Enrollments.Add(existing);

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(
            repository,
            unitOfWork: unitOfWork);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateStatusAsync(
                UpdateRequest("Registered")));

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    // ==========================================
    // 7. Fake Enrollment Repository
    // ==========================================

    private sealed class FakeEnrollmentRepository
        : IEnrollmentRepository
    {
        public List<Enrollment> Enrollments { get; }
            = new();

        public List<CourseSection> Sections { get; }
            = new() { OpenSection() };

        public List<RegistrationPeriod> Periods { get; }
            = new() { OpenPeriod() };

        public HashSet<int> ValidStudentIds { get; }
            = new() { 1, 2, 3 };

        public int? RegisteredCount { get; set; }

        public int AddCount { get; private set; }

        public bool UpdateCalled { get; private set; }

        public Task<IReadOnlyList<Enrollment>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Enrollment> result = Enrollments
                .OrderByDescending(x => x.RegisteredAt)
                .ToList();

            return Task.FromResult(result);
        }

        public Task<Enrollment?> GetByIdAsync(
            long enrollmentId,
            CancellationToken cancellationToken = default)
        {
            var result = Enrollments.FirstOrDefault(
                x => x.EnrollmentId == enrollmentId);

            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<Enrollment>> SearchAsync(
            int? studentId,
            int? sectionId,
            string? status,
            CancellationToken cancellationToken = default)
        {
            IEnumerable<Enrollment> query = Enrollments;

            if (studentId.HasValue)
            {
                query = query.Where(x =>
                    x.StudentId == studentId.Value);
            }

            if (sectionId.HasValue)
            {
                query = query.Where(x =>
                    x.SectionId == sectionId.Value);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(x =>
                    x.RegistrationStatus == status);
            }

            IReadOnlyList<Enrollment> result =
                query.ToList();

            return Task.FromResult(result);
        }

        public Task<bool> StudentExistsAsync(
            int studentId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                ValidStudentIds.Contains(studentId));
        }

        public Task<bool> SectionExistsAsync(
            int sectionId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                Sections.Any(x =>
                    x.SectionId == sectionId));
        }

        public Task<CourseSection?> GetSectionAsync(
            int sectionId,
            CancellationToken cancellationToken = default)
        {
            var result = Sections.FirstOrDefault(
                x => x.SectionId == sectionId);

            return Task.FromResult(result);
        }

        public Task<bool> ActiveEnrollmentExistsAsync(
            int studentId,
            int sectionId,
            long? excludeEnrollmentId = null,
            CancellationToken cancellationToken = default)
        {
            var exists = Enrollments.Any(x =>
                x.StudentId == studentId &&
                x.SectionId == sectionId &&
                (
                    x.RegistrationStatus == "Registered" ||
                    x.RegistrationStatus == "Completed"
                ) &&
                (
                    !excludeEnrollmentId.HasValue ||
                    x.EnrollmentId !=
                        excludeEnrollmentId.Value
                ));

            return Task.FromResult(exists);
        }

        public Task<int> CountRegisteredAsync(
            int sectionId,
            CancellationToken cancellationToken = default)
        {
            if (RegisteredCount.HasValue)
            {
                return Task.FromResult(
                    RegisteredCount.Value);
            }

            var count = Enrollments.Count(x =>
                x.SectionId == sectionId &&
                x.RegistrationStatus == "Registered");

            return Task.FromResult(count);
        }

        public Task<IReadOnlyList<RegistrationPeriod>>
            GetRegistrationPeriodsAsync(
                int semesterId,
                CancellationToken cancellationToken = default)
        {
            IReadOnlyList<RegistrationPeriod> result =
                Periods.Where(x =>
                    x.SemesterId == semesterId)
                .ToList();

            return Task.FromResult(result);
        }

        public Task AddAsync(
            Enrollment enrollment,
            CancellationToken cancellationToken = default)
        {
            Enrollments.Add(enrollment);
            AddCount++;

            return Task.CompletedTask;
        }

        public void Update(Enrollment enrollment)
        {
            UpdateCalled = true;
        }
    }

    // ==========================================
    // 8. Fake Registration Transaction
    // ==========================================

    private sealed class FakeEnrollmentTransaction
        : IEnrollmentRegistrationTransaction
    {
        public int ExecuteCount { get; private set; }

        public int LastSectionId { get; private set; }

        public async Task<T> ExecuteAsync<T>(
            int sectionId,
            Func<CancellationToken, Task<T>> operation,
            CancellationToken cancellationToken = default)
        {
            ExecuteCount++;
            LastSectionId = sectionId;

            return await operation(cancellationToken);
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
