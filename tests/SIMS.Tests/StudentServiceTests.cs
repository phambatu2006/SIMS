
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Contracts.Common;
using SIMS.Application.Contracts.Students;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;
using SIMS.Domain.IdentityAcademic;

using Xunit;

namespace SIMS.Tests;

public sealed class StudentServiceTests
{
    // ==========================================
    // 1. Test Data Factory
    // ==========================================

    private static Student CreateExistingStudent()
    {
        return new Student
        {
            StudentId = 1,
            StudentCode = "ST001",
            FullName = "Nguyen Van A",
            Email = "student1@school.edu.vn",
            Phone = "0901234567",
            ClassId = 1,
            Status = "Active"
        };
    }

    private static Student CreateSecondStudent()
    {
        return new Student
        {
            StudentId = 2,
            StudentCode = "ST002",
            FullName = "Tran Van B",
            Email = "student2@school.edu.vn",
            Phone = "0912345678",
            ClassId = 1,
            Status = "Active"
        };
    }

    private static CreateStudentRequest CreateValidRequest()
    {
        return new CreateStudentRequest
        {
            StudentCode = "ST002",
            FullName = "Tran Van B",
            Email = "student2@school.edu.vn",
            Phone = "0912345678",
            ClassId = 1,
            Status = "Active"
        };
    }

    private static UpdateStudentRequest CreateValidUpdateRequest()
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
    // 2. Read Tests
    // ==========================================

    [Fact]
    public async Task GetAllAsync_ReturnsStudentDtos()
    {
        var repository = new FakeStudentRepository();
        repository.Students.Add(CreateExistingStudent());

        var unitOfWork = new FakeUnitOfWork();
        var service = new StudentService(repository, unitOfWork);

        var result = await service.GetAllAsync();

        Assert.Single(result);
        Assert.Equal("ST001", result[0].StudentCode);
        Assert.Equal("Nguyen Van A", result[0].FullName);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsCorrectStudent()
    {
        var repository = new FakeStudentRepository();
        repository.Students.Add(CreateExistingStudent());

        var service = new StudentService(
            repository,
            new FakeUnitOfWork());

        var result = await service.GetByIdAsync(1);

        Assert.NotNull(result);
        Assert.Equal(1, result.StudentId);
        Assert.Equal("ST001", result.StudentCode);
    }

    // ==========================================
    // 3. Create Tests
    // ==========================================

    [Fact]
    public async Task CreateAsync_ValidStudent_SavesChanges()
    {
        var repository = new FakeStudentRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new StudentService(repository, unitOfWork);

        var result = await service.CreateAsync(
            CreateValidRequest());

        Assert.Equal("ST002", result.StudentCode);
        Assert.Equal("Tran Van B", result.FullName);
        Assert.Single(repository.Students);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_DuplicateCode_ThrowsError()
    {
        var repository = new FakeStudentRepository();
        repository.Students.Add(CreateExistingStudent());

        var unitOfWork = new FakeUnitOfWork();
        var service = new StudentService(repository, unitOfWork);

        var request = CreateValidRequest();
        request.StudentCode = "ST001";

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.CreateAsync(request));

        Assert.Contains(
            "Student code already exists",
            exception.Message);

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_DuplicateEmail_ThrowsError()
    {
        var repository = new FakeStudentRepository();
        repository.Students.Add(CreateExistingStudent());

        var unitOfWork = new FakeUnitOfWork();
        var service = new StudentService(repository, unitOfWork);

        var request = CreateValidRequest();
        request.Email = "student1@school.edu.vn";

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.CreateAsync(request));

        Assert.Contains(
            "Student email already exists",
            exception.Message);

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_InvalidClass_ThrowsError()
    {
        var repository = new FakeStudentRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new StudentService(repository, unitOfWork);

        var request = CreateValidRequest();
        request.ClassId = 999;

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.CreateAsync(request));

        Assert.Contains(
            "Administrative class does not exist",
            exception.Message);

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    // ==========================================
    // 4. Update Tests
    // ==========================================

    [Fact]
    public async Task UpdateAsync_ValidStudent_SavesChanges()
    {
        var repository = new FakeStudentRepository();
        repository.Students.Add(CreateExistingStudent());

        var unitOfWork = new FakeUnitOfWork();
        var service = new StudentService(repository, unitOfWork);

        var result = await service.UpdateAsync(
            CreateValidUpdateRequest());

        Assert.True(result);

        Assert.Equal(
            "Nguyen Van A Updated",
            repository.Students[0].FullName);

        Assert.Equal(
            "0987654321",
            repository.Students[0].Phone);

        Assert.True(repository.UpdateCalled);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_StudentNotFound_ReturnsFalse()
    {
        var repository = new FakeStudentRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new StudentService(repository, unitOfWork);

        var request = CreateValidUpdateRequest();
        request.StudentId = 999;

        var result = await service.UpdateAsync(request);

        Assert.False(result);
        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_DuplicateCode_ThrowsError()
    {
        var repository = new FakeStudentRepository();

        repository.Students.Add(CreateExistingStudent());
        repository.Students.Add(CreateSecondStudent());

        var unitOfWork = new FakeUnitOfWork();
        var service = new StudentService(repository, unitOfWork);

        var request = CreateValidUpdateRequest();
        request.StudentCode = "ST002";

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.UpdateAsync(request));

        Assert.Contains(
            "Student code already exists",
            exception.Message);

        Assert.Equal("ST001", repository.Students[0].StudentCode);
        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_DuplicateEmail_ThrowsError()
    {
        var repository = new FakeStudentRepository();

        repository.Students.Add(CreateExistingStudent());
        repository.Students.Add(CreateSecondStudent());

        var unitOfWork = new FakeUnitOfWork();
        var service = new StudentService(repository, unitOfWork);

        var request = CreateValidUpdateRequest();
        request.Email = "student2@school.edu.vn";

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.UpdateAsync(request));

        Assert.Contains(
            "Student email already exists",
            exception.Message);

        Assert.Equal(
            "student1@school.edu.vn",
            repository.Students[0].Email);

        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_InvalidClass_ThrowsError()
    {
        var repository = new FakeStudentRepository();
        repository.Students.Add(CreateExistingStudent());

        var unitOfWork = new FakeUnitOfWork();
        var service = new StudentService(repository, unitOfWork);

        var request = CreateValidUpdateRequest();
        request.ClassId = 999;

        var exception =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.UpdateAsync(request));

        Assert.Contains(
            "Administrative class does not exist",
            exception.Message);

        Assert.Equal(1, repository.Students[0].ClassId);
        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Theory]
    [InlineData("Pending")]
    [InlineData("Deleted")]
    [InlineData("Unknown")]
    public async Task UpdateAsync_InvalidStatus_ThrowsError(
        string status)
    {
        var repository = new FakeStudentRepository();
        repository.Students.Add(CreateExistingStudent());

        var unitOfWork = new FakeUnitOfWork();
        var service = new StudentService(repository, unitOfWork);

        var request = CreateValidUpdateRequest();
        request.Status = status;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.Equal("Active", repository.Students[0].Status);
        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_Whitespace_TrimsInput()
    {
        var repository = new FakeStudentRepository();
        repository.Students.Add(CreateExistingStudent());

        var unitOfWork = new FakeUnitOfWork();
        var service = new StudentService(repository, unitOfWork);

        var request = CreateValidUpdateRequest();

        request.StudentCode = "  ST001  ";
        request.FullName = "  Nguyen Van A Updated  ";
        request.Email = "  student1@school.edu.vn  ";
        request.Phone = "  0987654321  ";

        var result = await service.UpdateAsync(request);

        Assert.True(result);

        var student = repository.Students[0];

        Assert.Equal("ST001", student.StudentCode);
        Assert.Equal("Nguyen Van A Updated", student.FullName);
        Assert.Equal("student1@school.edu.vn", student.Email);
        Assert.Equal("0987654321", student.Phone);

        Assert.True(repository.UpdateCalled);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_ChangeStatus_SavesChanges()
    {
        var repository = new FakeStudentRepository();
        repository.Students.Add(CreateExistingStudent());

        var unitOfWork = new FakeUnitOfWork();
        var service = new StudentService(repository, unitOfWork);

        var request = CreateValidUpdateRequest();
        request.Status = "Graduated";

        var result = await service.UpdateAsync(request);

        Assert.True(result);
        Assert.Equal("Graduated", repository.Students[0].Status);
        Assert.True(repository.UpdateCalled);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateAsync_InvalidStudentId_ThrowsError()
    {
        var repository = new FakeStudentRepository();
        repository.Students.Add(CreateExistingStudent());

        var unitOfWork = new FakeUnitOfWork();
        var service = new StudentService(repository, unitOfWork);

        var request = CreateValidUpdateRequest();
        request.StudentId = 0;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.False(repository.UpdateCalled);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    // ==========================================
    // 5. Search Repository Contract Tests
    // ==========================================

    [Fact]
    public async Task SearchAsync_Keyword_ReturnsMatchingStudents()
    {
        var repository = CreateRepositoryWithSearchData();

        var result = await repository.SearchAsync(
            new StudentSearchRequest
            {
                Keyword = "nguyen"
            });

        Assert.Single(result);
        Assert.Equal("ST001", result[0].StudentCode);
    }

    [Fact]
    public async Task SearchAsync_ClassAndStatus_FiltersStudents()
    {
        var repository = CreateRepositoryWithSearchData();

        var result = await repository.SearchAsync(
            new StudentSearchRequest
            {
                ClassId = 1,
                Status = "Active"
            });

        Assert.Single(result);
        Assert.Equal("ST001", result[0].StudentCode);
    }

    [Fact]
    public async Task SearchAsync_NoFilters_ReturnsAllStudents()
    {
        var repository = CreateRepositoryWithSearchData();

        var result = await repository.SearchAsync(
            new StudentSearchRequest());

        Assert.Equal(3, result.Count);

        Assert.Equal(
            new[] { 1, 2, 3 },
            result.Select(s => s.StudentId).ToArray());
    }

    private static FakeStudentRepository
        CreateRepositoryWithSearchData()
    {
        var repository = new FakeStudentRepository();

        repository.Students.Add(CreateExistingStudent());

        repository.Students.Add(new Student
        {
            StudentId = 2,
            StudentCode = "ST002",
            FullName = "Tran Van B",
            Email = "student2@school.edu.vn",
            Phone = "0912345678",
            ClassId = 1,
            Status = "Graduated"
        });

        repository.Students.Add(new Student
        {
            StudentId = 3,
            StudentCode = "ST003",
            FullName = "Le Van C",
            Email = "student3@school.edu.vn",
            ClassId = 2,
            Status = "Active"
        });

        return repository;
    }

    // ==========================================
    // 6. Fake Student Repository
    // ==========================================

    private sealed class FakeStudentRepository
        : IStudentRepository
    {
        public List<Student> Students { get; } = new();

        public bool UpdateCalled { get; private set; }

        public Task<Student?> GetByIdAsync(
            int studentId,
            CancellationToken cancellationToken = default)
        {
            var student = Students.FirstOrDefault(
                s => s.StudentId == studentId);

            return Task.FromResult(student);
        }

        public Task<Student?> GetByCodeAsync(
            string studentCode,
            CancellationToken cancellationToken = default)
        {
            var student = Students.FirstOrDefault(
                s => string.Equals(
                    s.StudentCode,
                    studentCode,
                    StringComparison.OrdinalIgnoreCase));

            return Task.FromResult(student);
        }

        public Task<IReadOnlyList<Student>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Student> result = Students
                .OrderBy(s => s.StudentId)
                .ToList();

            return Task.FromResult(result);
        }

        public Task<PaginatedList<Student>> GetPageAsync(
            StudentSearchRequest request,
            int pageNumber,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<IReadOnlyList<Student>> SearchAsync(
            StudentSearchRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            IEnumerable<Student> query = Students;

            // Keyword filter
            if (!string.IsNullOrWhiteSpace(request.Keyword))
            {
                var keyword = request.Keyword.Trim();

                query = query.Where(s =>
                    s.StudentCode.Contains(
                        keyword,
                        StringComparison.OrdinalIgnoreCase) ||
                    s.FullName.Contains(
                        keyword,
                        StringComparison.OrdinalIgnoreCase) ||
                    s.Email.Contains(
                        keyword,
                        StringComparison.OrdinalIgnoreCase));
            }

            // Class filter
            if (request.ClassId.HasValue)
            {
                query = query.Where(s =>
                    s.ClassId == request.ClassId.Value);
            }

            // Status filter
            if (!string.IsNullOrWhiteSpace(request.Status))
            {
                var status = request.Status.Trim();

                query = query.Where(s =>
                    string.Equals(
                        s.Status,
                        status,
                        StringComparison.OrdinalIgnoreCase));
            }

            IReadOnlyList<Student> result = query
                .OrderBy(s => s.StudentId)
                .ToList();

            return Task.FromResult(result);
        }

        public Task<bool> EmailExistsAsync(
            string email,
            int? excludeStudentId = null,
            CancellationToken cancellationToken = default)
        {
            var exists = Students.Any(s =>
                string.Equals(
                    s.Email,
                    email,
                    StringComparison.OrdinalIgnoreCase) &&
                (!excludeStudentId.HasValue ||
                 s.StudentId != excludeStudentId.Value));

            return Task.FromResult(exists);
        }

        public Task<bool> ClassExistsAsync(
            int classId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(classId == 1);
        }

        public Task AddAsync(
            Student student,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(student);

            student.StudentId = Students.Count == 0
                ? 1
                : Students.Max(s => s.StudentId) + 1;

            Students.Add(student);

            return Task.CompletedTask;
        }

        public void Update(Student student)
        {
            ArgumentNullException.ThrowIfNull(student);

            UpdateCalled = true;
        }

        public void Remove(Student student)
        {
            ArgumentNullException.ThrowIfNull(student);

            Students.Remove(student);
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
