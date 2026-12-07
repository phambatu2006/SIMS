
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Contracts.Lecturers;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;
using SIMS.Domain.IdentityAcademic;

using Xunit;

namespace SIMS.Tests;

public sealed class LecturerServiceTests
{
    // ==========================================
    // 1. Test Data Factory
    // ==========================================

    private static Lecturer CreateExistingLecturer()
    {
        return new Lecturer
        {
            LecturerId = 1,
            LecturerCode = "GV001",
            FullName = "Lecturer One",
            Email = "gv001@example.test",
            FacultyId = 1,
            Status = "Active"
        };
    }

    private static Lecturer CreateSecondLecturer()
    {
        return new Lecturer
        {
            LecturerId = 2,
            LecturerCode = "GV002",
            FullName = "Lecturer Two",
            Email = "gv002@example.test",
            FacultyId = 2,
            Status = "Active"
        };
    }

    private static CreateLecturerRequest CreateValidRequest()
    {
        return new CreateLecturerRequest
        {
            LecturerCode = "GV003",
            FullName = "Lecturer Three",
            Email = "gv003@example.test",
            FacultyId = 1,
            Status = "Active"
        };
    }

    private static UpdateLecturerRequest CreateUpdateRequest()
    {
        return new UpdateLecturerRequest
        {
            LecturerId = 1,
            LecturerCode = "GV001",
            FullName = "Lecturer One Updated",
            Email = "gv001@example.test",
            FacultyId = 1,
            Status = "Inactive"
        };
    }

    // ==========================================
    // 2. Read Tests
    // ==========================================

    [Fact]
    public async Task GetAllAsync_ReturnsLecturers()
    {
        var repository = new FakeLecturerRepository();
        repository.Lecturers.Add(CreateExistingLecturer());

        var unitOfWork = new FakeUnitOfWork();
        var service = new LecturerService(
            repository, unitOfWork);

        var result = await service.GetAllAsync();

        Assert.Single(result);
        Assert.Equal("GV001", result[0].LecturerCode);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task GetByIdAsync_ExistingLecturer_ReturnsDto()
    {
        var repository = new FakeLecturerRepository();
        repository.Lecturers.Add(CreateExistingLecturer());

        var service = new LecturerService(
            repository, new FakeUnitOfWork());

        var result = await service.GetByIdAsync(1);

        Assert.NotNull(result);
        Assert.Equal("GV001", result.LecturerCode);
    }

    [Fact]
    public async Task GetByIdAsync_UnknownId_ReturnsNull()
    {
        var service = new LecturerService(
            new FakeLecturerRepository(),
            new FakeUnitOfWork());

        var result = await service.GetByIdAsync(999);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetByCodeAsync_ExistingCode_ReturnsDto()
    {
        var repository = new FakeLecturerRepository();
        repository.Lecturers.Add(CreateExistingLecturer());

        var service = new LecturerService(
            repository, new FakeUnitOfWork());

        var result = await service.GetByCodeAsync("GV001");

        Assert.NotNull(result);
        Assert.Equal(1, result.LecturerId);
    }

    // ==========================================
    // 3. Create Tests
    // ==========================================

    [Fact]
    public async Task CreateAsync_ValidLecturer_SavesChanges()
    {
        var repository = new FakeLecturerRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new LecturerService(
            repository, unitOfWork);

        var result = await service.CreateAsync(
            CreateValidRequest());

        Assert.Equal("GV003", result.LecturerCode);
        Assert.Single(repository.Lecturers);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_DuplicateCode_ThrowsError()
    {
        var repository = new FakeLecturerRepository();
        repository.Lecturers.Add(CreateExistingLecturer());

        var unitOfWork = new FakeUnitOfWork();
        var service = new LecturerService(
            repository, unitOfWork);

        var request = CreateValidRequest();
        request.LecturerCode = "GV001";

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.CreateAsync(request));

        Assert.Contains(
            "Lecturer code already exists",
            exception.Message);

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_DuplicateEmail_ThrowsError()
    {
        var repository = new FakeLecturerRepository();
        repository.Lecturers.Add(CreateExistingLecturer());

        var unitOfWork = new FakeUnitOfWork();
        var service = new LecturerService(
            repository, unitOfWork);

        var request = CreateValidRequest();
        request.Email = "gv001@example.test";

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.CreateAsync(request));

        Assert.Contains(
            "Lecturer email already exists",
            exception.Message);

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_InvalidFaculty_ThrowsError()
    {
        var repository = new FakeLecturerRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new LecturerService(
            repository, unitOfWork);

        var request = CreateValidRequest();
        request.FacultyId = 999;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Empty(repository.Lecturers);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_InvalidEmail_ThrowsError()
    {
        var repository = new FakeLecturerRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new LecturerService(
            repository, unitOfWork);

        var request = CreateValidRequest();
        request.Email = "invalid-email";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_InvalidStatus_ThrowsError()
    {
        var repository = new FakeLecturerRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new LecturerService(
            repository, unitOfWork);

        var request = CreateValidRequest();
        request.Status = "Unknown";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    // ==========================================
    // 4. Update Tests
    // ==========================================

    [Fact]
    public async Task UpdateAsync_ValidLecturer_SavesChanges()
    {
        var repository = new FakeLecturerRepository();
        repository.Lecturers.Add(CreateExistingLecturer());

        var unitOfWork = new FakeUnitOfWork();

        var service = new LecturerService(
            repository, unitOfWork);

        var result = await service.UpdateAsync(
            CreateUpdateRequest());

        Assert.True(result);
        Assert.Equal(
            "Lecturer One Updated",
            repository.Lecturers[0].FullName);

        Assert.Equal(
            "Inactive",
            repository.Lecturers[0].Status);

        Assert.True(repository.UpdateCalled);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_NotFound_ReturnsFalse()
    {
        var repository = new FakeLecturerRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new LecturerService(
            repository, unitOfWork);

        var request = CreateUpdateRequest();
        request.LecturerId = 999;

        var result = await service.UpdateAsync(request);

        Assert.False(result);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_DuplicateCode_ThrowsError()
    {
        var repository = new FakeLecturerRepository();
        repository.Lecturers.Add(CreateExistingLecturer());
        repository.Lecturers.Add(CreateSecondLecturer());

        var unitOfWork = new FakeUnitOfWork();
        var service = new LecturerService(
            repository, unitOfWork);

        var request = CreateUpdateRequest();
        request.LecturerCode = "GV002";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_DuplicateEmail_ThrowsError()
    {
        var repository = new FakeLecturerRepository();
        repository.Lecturers.Add(CreateExistingLecturer());
        repository.Lecturers.Add(CreateSecondLecturer());

        var unitOfWork = new FakeUnitOfWork();
        var service = new LecturerService(
            repository, unitOfWork);

        var request = CreateUpdateRequest();
        request.Email = "gv002@example.test";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_InvalidStatus_ThrowsError()
    {
        var repository = new FakeLecturerRepository();
        repository.Lecturers.Add(CreateExistingLecturer());

        var unitOfWork = new FakeUnitOfWork();
        var service = new LecturerService(
            repository, unitOfWork);

        var request = CreateUpdateRequest();
        request.Status = "Unknown";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    // ==========================================
    // 5. Search Tests
    // ==========================================

    [Fact]
    public async Task SearchAsync_Keyword_ReturnsMatchingLecturer()
    {
        var repository = new FakeLecturerRepository();
        repository.Lecturers.Add(CreateExistingLecturer());
        repository.Lecturers.Add(CreateSecondLecturer());

        var service = new LecturerService(
            repository, new FakeUnitOfWork());

        var result = await service.SearchAsync(
            "GV001", null, null);

        Assert.Single(result);
        Assert.Equal("GV001", result[0].LecturerCode);
    }

    [Fact]
    public async Task SearchAsync_Faculty_ReturnsMatchingLecturers()
    {
        var repository = new FakeLecturerRepository();
        repository.Lecturers.Add(CreateExistingLecturer());
        repository.Lecturers.Add(CreateSecondLecturer());

        var service = new LecturerService(
            repository, new FakeUnitOfWork());

        var result = await service.SearchAsync(
            null, 2, null);

        Assert.Single(result);
        Assert.Equal(2, result[0].FacultyId);
    }

    // ==========================================
    // 6. Fake Lecturer Repository
    // ==========================================

    private sealed class FakeLecturerRepository
        : ILecturerRepository
    {
        public List<Lecturer> Lecturers { get; } = new();

        public bool UpdateCalled { get; private set; }

        public Task<Lecturer?> GetByIdAsync(
            int lecturerId,
            CancellationToken cancellationToken = default)
        {
            var lecturer = Lecturers.FirstOrDefault(
                l => l.LecturerId == lecturerId);

            return Task.FromResult(lecturer);
        }

        public Task<Lecturer?> GetByCodeAsync(
            string lecturerCode,
            CancellationToken cancellationToken = default)
        {
            var lecturer = Lecturers.FirstOrDefault(
                l => l.LecturerCode == lecturerCode);

            return Task.FromResult(lecturer);
        }

        public Task<IReadOnlyList<Lecturer>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Lecturer> result =
                Lecturers.ToList();

            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<Lecturer>> SearchAsync(
            string? keyword,
            int? facultyId,
            string? status,
            CancellationToken cancellationToken = default)
        {
            IEnumerable<Lecturer> query = Lecturers;

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(l =>
                    l.LecturerCode.Contains(
                        keyword,
                        StringComparison.OrdinalIgnoreCase) ||
                    l.FullName.Contains(
                        keyword,
                        StringComparison.OrdinalIgnoreCase) ||
                    l.Email.Contains(
                        keyword,
                        StringComparison.OrdinalIgnoreCase));
            }

            if (facultyId.HasValue)
            {
                query = query.Where(
                    l => l.FacultyId == facultyId.Value);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(l =>
                    l.Status == status);
            }

            IReadOnlyList<Lecturer> result =
                query.ToList();

            return Task.FromResult(result);
        }

        public Task<bool> CodeExistsAsync(
            string lecturerCode,
            int? excludeLecturerId = null,
            CancellationToken cancellationToken = default)
        {
            var exists = Lecturers.Any(l =>
                l.LecturerCode == lecturerCode &&
                (!excludeLecturerId.HasValue ||
                 l.LecturerId != excludeLecturerId.Value));

            return Task.FromResult(exists);
        }

        public Task<bool> EmailExistsAsync(
            string email,
            int? excludeLecturerId = null,
            CancellationToken cancellationToken = default)
        {
            var exists = Lecturers.Any(l =>
                l.Email == email &&
                (!excludeLecturerId.HasValue ||
                 l.LecturerId != excludeLecturerId.Value));

            return Task.FromResult(exists);
        }

        public Task<bool> FacultyExistsAsync(
            int facultyId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                facultyId == 1 || facultyId == 2);
        }

        public Task AddAsync(
            Lecturer lecturer,
            CancellationToken cancellationToken = default)
        {
            Lecturers.Add(lecturer);
            return Task.CompletedTask;
        }

        public void Update(Lecturer lecturer)
        {
            UpdateCalled = true;
        }

        public void Remove(Lecturer lecturer)
        {
            Lecturers.Remove(lecturer);
        }
    }

    // ==========================================
    // 7. Fake Unit of Work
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
