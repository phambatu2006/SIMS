
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Contracts.Faculties;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;
using SIMS.Domain.IdentityAcademic;

using Xunit;

namespace SIMS.Tests;

public sealed class FacultyServiceTests
{
    // ==========================================
    // 1. Test Data Factory
    // ==========================================

    private static Faculty CreateFirstFaculty()
    {
        return new Faculty
        {
            FacultyId = 1,
            FacultyName = "Information Technology"
        };
    }

    private static Faculty CreateSecondFaculty()
    {
        return new Faculty
        {
            FacultyId = 2,
            FacultyName = "Business"
        };
    }

    private static CreateFacultyRequest CreateValidRequest()
    {
        return new CreateFacultyRequest
        {
            FacultyName = "Foreign Languages"
        };
    }

    private static UpdateFacultyRequest CreateUpdateRequest()
    {
        return new UpdateFacultyRequest
        {
            FacultyId = 1,
            FacultyName = "Computer Science"
        };
    }

    // ==========================================
    // 2. Get All Tests
    // ==========================================

    [Fact]
    public async Task GetAllAsync_WithFaculties_ReturnsAll()
    {
        var repository = new FakeFacultyRepository();

        repository.Faculties.Add(
            CreateFirstFaculty());

        repository.Faculties.Add(
            CreateSecondFaculty());

        var unitOfWork = new FakeUnitOfWork();

        var service = new FacultyService(
            repository,
            unitOfWork);

        var result = await service.GetAllAsync();

        Assert.Equal(2, result.Count);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task GetAllAsync_EmptyRepository_ReturnsEmpty()
    {
        var service = new FacultyService(
            new FakeFacultyRepository(),
            new FakeUnitOfWork());

        var result = await service.GetAllAsync();

        Assert.Empty(result);
    }

    // ==========================================
    // 3. Get By ID Tests
    // ==========================================

    [Fact]
    public async Task GetByIdAsync_ExistingId_ReturnsFaculty()
    {
        var repository = new FakeFacultyRepository();

        repository.Faculties.Add(
            CreateFirstFaculty());

        var service = new FacultyService(
            repository,
            new FakeUnitOfWork());

        var result = await service.GetByIdAsync(1);

        Assert.NotNull(result);

        Assert.Equal(
            1,
            result.FacultyId);

        Assert.Equal(
            "Information Technology",
            result.FacultyName);
    }

    [Fact]
    public async Task GetByIdAsync_UnknownId_ReturnsNull()
    {
        var service = new FacultyService(
            new FakeFacultyRepository(),
            new FakeUnitOfWork());

        var result = await service.GetByIdAsync(999);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetByIdAsync_InvalidId_ReturnsNull()
    {
        var service = new FacultyService(
            new FakeFacultyRepository(),
            new FakeUnitOfWork());

        var result = await service.GetByIdAsync(0);

        Assert.Null(result);
    }

    // ==========================================
    // 4. Search Tests
    // ==========================================

    [Fact]
    public async Task SearchAsync_ValidKeyword_ReturnsMatch()
    {
        var repository = new FakeFacultyRepository();

        repository.Faculties.Add(
            CreateFirstFaculty());

        repository.Faculties.Add(
            CreateSecondFaculty());

        var service = new FacultyService(
            repository,
            new FakeUnitOfWork());

        var result = await service.SearchAsync(
            "Information");

        Assert.Single(result);

        Assert.Equal(
            "Information Technology",
            result[0].FacultyName);
    }

    [Fact]
    public async Task SearchAsync_NoMatch_ReturnsEmpty()
    {
        var repository = new FakeFacultyRepository();

        repository.Faculties.Add(
            CreateFirstFaculty());

        var service = new FacultyService(
            repository,
            new FakeUnitOfWork());

        var result = await service.SearchAsync(
            "Mathematics");

        Assert.Empty(result);
    }

    [Fact]
    public async Task SearchAsync_EmptyKeyword_ReturnsAll()
    {
        var repository = new FakeFacultyRepository();

        repository.Faculties.Add(
            CreateFirstFaculty());

        repository.Faculties.Add(
            CreateSecondFaculty());

        var service = new FacultyService(
            repository,
            new FakeUnitOfWork());

        var result = await service.SearchAsync(" ");

        Assert.Equal(2, result.Count);
    }

    // ==========================================
    // 5. Create Tests
    // ==========================================

    [Fact]
    public async Task CreateAsync_ValidFaculty_SavesChanges()
    {
        var repository = new FakeFacultyRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new FacultyService(
            repository,
            unitOfWork);

        var result = await service.CreateAsync(
            CreateValidRequest());

        Assert.Equal(
            "Foreign Languages",
            result.FacultyName);

        Assert.Single(repository.Faculties);

        Assert.Equal(
            1,
            unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_DuplicateName_ThrowsError()
    {
        var repository = new FakeFacultyRepository();

        repository.Faculties.Add(
            CreateFirstFaculty());

        var unitOfWork = new FakeUnitOfWork();

        var service = new FacultyService(
            repository,
            unitOfWork);

        var request = new CreateFacultyRequest
        {
            FacultyName = "Information Technology"
        };

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.CreateAsync(request));

        Assert.Contains(
            "Faculty name already exists",
            exception.Message);

        Assert.Single(repository.Faculties);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_EmptyName_ThrowsError()
    {
        var repository = new FakeFacultyRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new FacultyService(
            repository,
            unitOfWork);

        var request = new CreateFacultyRequest
        {
            FacultyName = ""
        };

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Empty(repository.Faculties);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_WhitespaceName_ThrowsError()
    {
        var repository = new FakeFacultyRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new FacultyService(
            repository,
            unitOfWork);

        var request = new CreateFacultyRequest
        {
            FacultyName = "   "
        };

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Empty(repository.Faculties);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_TooLongName_ThrowsError()
    {
        var repository = new FakeFacultyRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new FacultyService(
            repository,
            unitOfWork);

        var request = new CreateFacultyRequest
        {
            FacultyName = new string('A', 151)
        };

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Empty(repository.Faculties);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_ValidName_TrimsWhitespace()
    {
        var repository = new FakeFacultyRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new FacultyService(
            repository,
            unitOfWork);

        var request = new CreateFacultyRequest
        {
            FacultyName = "  Foreign Languages  "
        };

        var result = await service.CreateAsync(request);

        Assert.Equal(
            "Foreign Languages",
            result.FacultyName);

        Assert.Equal(
            "Foreign Languages",
            repository.Faculties[0].FacultyName);

        Assert.Equal(1, unitOfWork.SaveCount);
    }

    // ==========================================
    // 6. Update Tests
    // ==========================================

    [Fact]
    public async Task UpdateAsync_ValidFaculty_SavesChanges()
    {
        var repository = new FakeFacultyRepository();

        repository.Faculties.Add(
            CreateFirstFaculty());

        var unitOfWork = new FakeUnitOfWork();

        var service = new FacultyService(
            repository,
            unitOfWork);

        var result = await service.UpdateAsync(
            CreateUpdateRequest());

        Assert.True(result);

        Assert.Equal(
            "Computer Science",
            repository.Faculties[0].FacultyName);

        Assert.True(repository.UpdateCalled);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_UnknownId_ReturnsFalse()
    {
        var repository = new FakeFacultyRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new FacultyService(
            repository,
            unitOfWork);

        var request = new UpdateFacultyRequest
        {
            FacultyId = 999,
            FacultyName = "Computer Science"
        };

        var result = await service.UpdateAsync(request);

        Assert.False(result);
        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_DuplicateName_ThrowsError()
    {
        var repository = new FakeFacultyRepository();

        repository.Faculties.Add(
            CreateFirstFaculty());

        repository.Faculties.Add(
            CreateSecondFaculty());

        var unitOfWork = new FakeUnitOfWork();

        var service = new FacultyService(
            repository,
            unitOfWork);

        var request = new UpdateFacultyRequest
        {
            FacultyId = 1,
            FacultyName = "Business"
        };

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.UpdateAsync(request));

        Assert.Contains(
            "Faculty name already exists",
            exception.Message);

        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_SameName_IsAllowed()
    {
        var repository = new FakeFacultyRepository();

        repository.Faculties.Add(
            CreateFirstFaculty());

        var unitOfWork = new FakeUnitOfWork();

        var service = new FacultyService(
            repository,
            unitOfWork);

        var request = new UpdateFacultyRequest
        {
            FacultyId = 1,
            FacultyName = "Information Technology"
        };

        var result = await service.UpdateAsync(request);

        Assert.True(result);
        Assert.True(repository.UpdateCalled);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_WhitespaceName_ThrowsError()
    {
        var repository = new FakeFacultyRepository();

        repository.Faculties.Add(
            CreateFirstFaculty());

        var unitOfWork = new FakeUnitOfWork();

        var service = new FacultyService(
            repository,
            unitOfWork);

        var request = new UpdateFacultyRequest
        {
            FacultyId = 1,
            FacultyName = "   "
        };

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_TooLongName_ThrowsError()
    {
        var repository = new FakeFacultyRepository();

        repository.Faculties.Add(
            CreateFirstFaculty());

        var unitOfWork = new FakeUnitOfWork();

        var service = new FacultyService(
            repository,
            unitOfWork);

        var request = new UpdateFacultyRequest
        {
            FacultyId = 1,
            FacultyName = new string('A', 151)
        };

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    // ==========================================
    // 7. Fake Faculty Repository
    // ==========================================

    private sealed class FakeFacultyRepository
        : IFacultyRepository
    {
        public List<Faculty> Faculties { get; } = new();

        public bool UpdateCalled { get; private set; }

        public Task<IReadOnlyList<Faculty>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Faculty> result =
                Faculties.ToList();

            return Task.FromResult(result);
        }

        public Task<Faculty?> GetByIdAsync(
            int facultyId,
            CancellationToken cancellationToken = default)
        {
            var faculty = Faculties.FirstOrDefault(
                f => f.FacultyId == facultyId);

            return Task.FromResult(faculty);
        }

        public Task<IReadOnlyList<Faculty>> SearchAsync(
            string? keyword,
            CancellationToken cancellationToken = default)
        {
            IEnumerable<Faculty> query = Faculties;

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var searchText = keyword.Trim();

                query = query.Where(f =>
                    f.FacultyName.Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase));
            }

            IReadOnlyList<Faculty> result =
                query.OrderBy(f => f.FacultyName)
                     .ToList();

            return Task.FromResult(result);
        }

        public Task<bool> NameExistsAsync(
            string facultyName,
            int? excludeFacultyId = null,
            CancellationToken cancellationToken = default)
        {
            var normalizedName = facultyName.Trim();

            var exists = Faculties.Any(f =>
                string.Equals(
                    f.FacultyName,
                    normalizedName,
                    StringComparison.OrdinalIgnoreCase)
                &&
                (!excludeFacultyId.HasValue ||
                 f.FacultyId != excludeFacultyId.Value));

            return Task.FromResult(exists);
        }

        public Task AddAsync(
            Faculty faculty,
            CancellationToken cancellationToken = default)
        {
            Faculties.Add(faculty);

            return Task.CompletedTask;
        }

        public void Update(Faculty faculty)
        {
            UpdateCalled = true;
        }
    }

    // ==========================================
    // 8. Fake Unit of Work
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
