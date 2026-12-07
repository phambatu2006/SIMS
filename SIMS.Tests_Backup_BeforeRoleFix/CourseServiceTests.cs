
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Contracts.Courses;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;
using SIMS.Domain.CourseEnrollment;

using Xunit;

namespace SIMS.Tests;

public sealed class CourseServiceTests
{
    // ==========================================
    // 1. Test Data Factory
    // ==========================================

    private static Course CreateFirstCourse()
    {
        return new Course
        {
            CourseId = 1,
            CourseCode = "CS101",
            CourseName = "Introduction to Programming",
            Credits = 3
        };
    }

    private static Course CreateSecondCourse()
    {
        return new Course
        {
            CourseId = 2,
            CourseCode = "CS102",
            CourseName = "Object Oriented Programming",
            Credits = 3
        };
    }

    private static CreateCourseRequest CreateValidRequest()
    {
        return new CreateCourseRequest
        {
            CourseCode = "CS301",
            CourseName = "Web Development",
            Credits = 3
        };
    }

    private static UpdateCourseRequest CreateUpdateRequest()
    {
        return new UpdateCourseRequest
        {
            CourseId = 1,
            CourseCode = "CS101",
            CourseName = "Advanced Programming",
            Credits = 4
        };
    }

    private static CourseService CreateService(
        FakeCourseRepository repository,
        FakeUnitOfWork? unitOfWork = null)
    {
        return new CourseService(
            repository,
            unitOfWork ?? new FakeUnitOfWork());
    }

    // ==========================================
    // 2. Get All Tests
    // ==========================================

    [Fact]
    public async Task GetAllAsync_WithCourses_ReturnsAll()
    {
        var repository = new FakeCourseRepository();

        repository.Courses.Add(CreateFirstCourse());
        repository.Courses.Add(CreateSecondCourse());

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(repository, unitOfWork);

        var result = await service.GetAllAsync();

        Assert.Equal(2, result.Count);
        Assert.Equal("CS101", result[0].CourseCode);
        Assert.Equal("CS102", result[1].CourseCode);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task GetAllAsync_EmptyRepository_ReturnsEmpty()
    {
        var repository = new FakeCourseRepository();
        var service = CreateService(repository);

        var result = await service.GetAllAsync();

        Assert.Empty(result);
    }

    // ==========================================
    // 3. Get By ID Tests
    // ==========================================

    [Fact]
    public async Task GetByIdAsync_ExistingId_ReturnsCourse()
    {
        var repository = new FakeCourseRepository();

        repository.Courses.Add(CreateFirstCourse());

        var service = CreateService(repository);

        var result = await service.GetByIdAsync(1);

        Assert.NotNull(result);
        Assert.Equal(1, result.CourseId);
        Assert.Equal("CS101", result.CourseCode);
        Assert.Equal(3, result.Credits);
    }

    [Fact]
    public async Task GetByIdAsync_UnknownId_ReturnsNull()
    {
        var repository = new FakeCourseRepository();
        var service = CreateService(repository);

        var result = await service.GetByIdAsync(999);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetByIdAsync_InvalidId_ReturnsNull()
    {
        var repository = new FakeCourseRepository();
        var service = CreateService(repository);

        var result = await service.GetByIdAsync(0);

        Assert.Null(result);
    }

    // ==========================================
    // 4. Get By Code Tests
    // ==========================================

    [Fact]
    public async Task GetByCodeAsync_ExistingCode_ReturnsCourse()
    {
        var repository = new FakeCourseRepository();

        repository.Courses.Add(CreateFirstCourse());

        var service = CreateService(repository);

        var result = await service.GetByCodeAsync("CS101");

        Assert.NotNull(result);
        Assert.Equal("CS101", result.CourseCode);
        Assert.Equal(
            "Introduction to Programming",
            result.CourseName);
    }

    [Fact]
    public async Task GetByCodeAsync_UnknownCode_ReturnsNull()
    {
        var repository = new FakeCourseRepository();

        repository.Courses.Add(CreateFirstCourse());

        var service = CreateService(repository);

        var result = await service.GetByCodeAsync("CS999");

        Assert.Null(result);
    }

    // ==========================================
    // 5. Search Tests
    // ==========================================

    [Fact]
    public async Task SearchAsync_ByCode_ReturnsMatchingCourse()
    {
        var repository = new FakeCourseRepository();

        repository.Courses.Add(CreateFirstCourse());
        repository.Courses.Add(CreateSecondCourse());

        var service = CreateService(repository);

        var result = await service.SearchAsync("CS101");

        Assert.Single(result);
        Assert.Equal("CS101", result[0].CourseCode);
    }

    [Fact]
    public async Task SearchAsync_ByName_ReturnsMatchingCourse()
    {
        var repository = new FakeCourseRepository();

        repository.Courses.Add(CreateFirstCourse());
        repository.Courses.Add(CreateSecondCourse());

        var service = CreateService(repository);

        var result = await service.SearchAsync("Object");

        Assert.Single(result);
        Assert.Equal("CS102", result[0].CourseCode);
    }

    [Fact]
    public async Task SearchAsync_EmptyKeyword_ReturnsAll()
    {
        var repository = new FakeCourseRepository();

        repository.Courses.Add(CreateFirstCourse());
        repository.Courses.Add(CreateSecondCourse());

        var service = CreateService(repository);

        var result = await service.SearchAsync("   ");

        Assert.Equal(2, result.Count);
    }

    // ==========================================
    // 6. Create Tests
    // ==========================================

    [Fact]
    public async Task CreateAsync_ValidCourse_SavesChanges()
    {
        var repository = new FakeCourseRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = CreateService(repository, unitOfWork);

        var result = await service.CreateAsync(
            CreateValidRequest());

        Assert.Equal("CS301", result.CourseCode);
        Assert.Equal("Web Development", result.CourseName);
        Assert.Equal(3, result.Credits);

        Assert.Single(repository.Courses);
        Assert.Equal(1, repository.AddCount);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_DuplicateCode_ThrowsError()
    {
        var repository = new FakeCourseRepository();

        repository.Courses.Add(CreateFirstCourse());

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(repository, unitOfWork);

        var request = CreateValidRequest();
        request.CourseCode = "CS101";

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.CreateAsync(request));

        Assert.Contains(
            "Course code already exists",
            exception.Message);

        Assert.Equal(0, repository.AddCount);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_EmptyCode_ThrowsError()
    {
        var repository = new FakeCourseRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = CreateService(repository, unitOfWork);

        var request = CreateValidRequest();
        request.CourseCode = "";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Empty(repository.Courses);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_EmptyName_ThrowsError()
    {
        var repository = new FakeCourseRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = CreateService(repository, unitOfWork);

        var request = CreateValidRequest();
        request.CourseName = "";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Empty(repository.Courses);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_WhitespaceName_ThrowsError()
    {
        var repository = new FakeCourseRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = CreateService(repository, unitOfWork);

        var request = CreateValidRequest();
        request.CourseName = "   ";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Empty(repository.Courses);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_ZeroCredits_ThrowsError()
    {
        var repository = new FakeCourseRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = CreateService(repository, unitOfWork);

        var request = CreateValidRequest();
        request.Credits = 0;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Empty(repository.Courses);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_NegativeCredits_ThrowsError()
    {
        var repository = new FakeCourseRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = CreateService(repository, unitOfWork);

        var request = CreateValidRequest();
        request.Credits = -1;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Empty(repository.Courses);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    // ==========================================
    // 7. Update Tests
    // ==========================================

    [Fact]
    public async Task UpdateAsync_ValidCourse_SavesChanges()
    {
        var repository = new FakeCourseRepository();

        repository.Courses.Add(CreateFirstCourse());

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(repository, unitOfWork);

        var result = await service.UpdateAsync(
            CreateUpdateRequest());

        Assert.True(result);

        Assert.Equal(
            "Advanced Programming",
            repository.Courses[0].CourseName);

        Assert.Equal(4, repository.Courses[0].Credits);

        Assert.True(repository.UpdateCalled);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_UnknownId_ReturnsFalse()
    {
        var repository = new FakeCourseRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = CreateService(repository, unitOfWork);

        var request = CreateUpdateRequest();
        request.CourseId = 999;

        var result = await service.UpdateAsync(request);

        Assert.False(result);
        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_DuplicateCode_ThrowsError()
    {
        var repository = new FakeCourseRepository();

        repository.Courses.Add(CreateFirstCourse());
        repository.Courses.Add(CreateSecondCourse());

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(repository, unitOfWork);

        var request = CreateUpdateRequest();
        request.CourseCode = "CS102";

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.UpdateAsync(request));

        Assert.Contains(
            "Course code already exists",
            exception.Message);

        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_SameCode_IsAllowed()
    {
        var repository = new FakeCourseRepository();

        repository.Courses.Add(CreateFirstCourse());

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(repository, unitOfWork);

        var request = CreateUpdateRequest();

        // Keep existing course code.
        request.CourseCode = "CS101";

        var result = await service.UpdateAsync(request);

        Assert.True(result);
        Assert.True(repository.UpdateCalled);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_InvalidCredits_ThrowsError()
    {
        var repository = new FakeCourseRepository();

        repository.Courses.Add(CreateFirstCourse());

        var unitOfWork = new FakeUnitOfWork();
        var service = CreateService(repository, unitOfWork);

        var request = CreateUpdateRequest();
        request.Credits = -5;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    // ==========================================
    // 8. Fake Course Repository
    // ==========================================

    private sealed class FakeCourseRepository
        : ICourseRepository
    {
        public List<Course> Courses { get; } = new();

        public bool UpdateCalled { get; private set; }

        public int AddCount { get; private set; }

        public Task<IReadOnlyList<Course>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Course> result =
                Courses.OrderBy(c => c.CourseCode).ToList();

            return Task.FromResult(result);
        }

        public Task<Course?> GetByIdAsync(
            int courseId,
            CancellationToken cancellationToken = default)
        {
            var course = Courses.FirstOrDefault(
                c => c.CourseId == courseId);

            return Task.FromResult(course);
        }

        public Task<Course?> GetByCodeAsync(
            string courseCode,
            CancellationToken cancellationToken = default)
        {
            var course = Courses.FirstOrDefault(c =>
                string.Equals(
                    c.CourseCode,
                    courseCode,
                    StringComparison.OrdinalIgnoreCase));

            return Task.FromResult(course);
        }

        public Task<IReadOnlyList<Course>> SearchAsync(
            string? keyword,
            CancellationToken cancellationToken = default)
        {
            IEnumerable<Course> query = Courses;

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var searchText = keyword.Trim();

                query = query.Where(c =>
                    c.CourseCode.Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase)
                    ||
                    c.CourseName.Contains(
                        searchText,
                        StringComparison.OrdinalIgnoreCase));
            }

            IReadOnlyList<Course> result =
                query.OrderBy(c => c.CourseCode).ToList();

            return Task.FromResult(result);
        }

        public Task<bool> CodeExistsAsync(
            string courseCode,
            int? excludeCourseId = null,
            CancellationToken cancellationToken = default)
        {
            var exists = Courses.Any(c =>
                string.Equals(
                    c.CourseCode,
                    courseCode,
                    StringComparison.OrdinalIgnoreCase)
                &&
                (!excludeCourseId.HasValue ||
                 c.CourseId != excludeCourseId.Value));

            return Task.FromResult(exists);
        }

        public Task AddAsync(
            Course course,
            CancellationToken cancellationToken = default)
        {
            Courses.Add(course);
            AddCount++;

            return Task.CompletedTask;
        }

        public void Update(Course course)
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
