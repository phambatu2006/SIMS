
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

public sealed class StudentValidationTests
{
    private static Student CreateStudent(
        int id,
        string code,
        string email)
    {
        return new Student
        {
            StudentId = id,
            StudentCode = code,
            FullName = "Existing Student",
            Email = email,
            ClassId = 1,
            Status = "Active"
        };
    }

    private static CreateStudentRequest ValidCreateRequest()
    {
        return new CreateStudentRequest
        {
            StudentCode = "ST100",
            FullName = "Test Student",
            Email = "test@school.edu.vn",
            ClassId = 1,
            Status = "Active"
        };
    }

    private static UpdateStudentRequest ValidUpdateRequest()
    {
        return new UpdateStudentRequest
        {
            StudentId = 1,
            StudentCode = "ST001",
            FullName = "Updated Student",
            Email = "student1@school.edu.vn",
            ClassId = 1,
            Status = "Active"
        };
    }

    // ==========================================
    // 1. Invalid Email
    // ==========================================

    [Fact]
    public async Task CreateAsync_InvalidEmail_ThrowsValidationException()
    {
        var repository = new FakeStudentRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new StudentService(
            repository, unitOfWork);

        var request = ValidCreateRequest();
        request.Email = "invalid-email";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    // ==========================================
    // 2. Empty Student Code
    // ==========================================

    [Fact]
    public async Task CreateAsync_EmptyCode_ThrowsValidationException()
    {
        var repository = new FakeStudentRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new StudentService(
            repository, unitOfWork);

        var request = ValidCreateRequest();
        request.StudentCode = "   ";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    // ==========================================
    // 3. Invalid Class ID
    // ==========================================

    [Fact]
    public async Task CreateAsync_ZeroClassId_ThrowsValidationException()
    {
        var repository = new FakeStudentRepository();
        var unitOfWork = new FakeUnitOfWork();

        var service = new StudentService(
            repository, unitOfWork);

        var request = ValidCreateRequest();
        request.ClassId = 0;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    // ==========================================
    // 4. Duplicate Code On Update
    // ==========================================

    [Fact]
    public async Task UpdateAsync_DuplicateCode_ThrowsValidationException()
    {
        var repository = new FakeStudentRepository();

        repository.Students.Add(
            CreateStudent(
                1,
                "ST001",
                "student1@school.edu.vn"));

        repository.Students.Add(
            CreateStudent(
                2,
                "ST002",
                "student2@school.edu.vn"));

        var unitOfWork = new FakeUnitOfWork();

        var service = new StudentService(
            repository, unitOfWork);

        var request = ValidUpdateRequest();
        request.StudentCode = "ST002";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    // ==========================================
    // 5. Duplicate Email On Update
    // ==========================================

    [Fact]
    public async Task UpdateAsync_DuplicateEmail_ThrowsValidationException()
    {
        var repository = new FakeStudentRepository();

        repository.Students.Add(
            CreateStudent(
                1,
                "ST001",
                "student1@school.edu.vn"));

        repository.Students.Add(
            CreateStudent(
                2,
                "ST002",
                "student2@school.edu.vn"));

        var unitOfWork = new FakeUnitOfWork();

        var service = new StudentService(
            repository, unitOfWork);

        var request = ValidUpdateRequest();
        request.Email = "student2@school.edu.vn";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    // ==========================================
    // 6. Invalid Class On Update
    // ==========================================

    [Fact]
    public async Task UpdateAsync_InvalidClass_ThrowsValidationException()
    {
        var repository = new FakeStudentRepository();

        repository.Students.Add(
            CreateStudent(
                1,
                "ST001",
                "student1@school.edu.vn"));

        var unitOfWork = new FakeUnitOfWork();

        var service = new StudentService(
            repository, unitOfWork);

        var request = ValidUpdateRequest();
        request.ClassId = 999;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.Equal(0, unitOfWork.SaveCount);
    }

    // ==========================================
    // 7. Fake Student Repository
    // ==========================================

    private sealed class FakeStudentRepository
        : IStudentRepository
    {
        public List<Student> Students { get; } = new();

        // ======================================
        // Get Student By ID
        // ======================================

        public Task<Student?> GetByIdAsync(
            int studentId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                Students.FirstOrDefault(
                    s => s.StudentId == studentId));
        }

        // ======================================
        // Get Student By Code
        // ======================================

        public Task<Student?> GetByCodeAsync(
            string studentCode,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                Students.FirstOrDefault(s =>
                    string.Equals(
                        s.StudentCode,
                        studentCode,
                        StringComparison.OrdinalIgnoreCase)));
        }

        // ======================================
        // Get All Students
        // ======================================

        public Task<IReadOnlyList<Student>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Student> result =
                Students.ToList();

            return Task.FromResult(result);
        }

        // ======================================
        // Search & Filter Students
        // NEW: Implements IStudentRepository.SearchAsync
        // ======================================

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

            // Search by StudentCode, FullName or Email.
            if (!string.IsNullOrWhiteSpace(request.Keyword))
            {
                var keyword = request.Keyword.Trim();

                query = query.Where(s =>
                    s.StudentCode.Contains(
                        keyword,
                        StringComparison.OrdinalIgnoreCase)
                    ||
                    s.FullName.Contains(
                        keyword,
                        StringComparison.OrdinalIgnoreCase)
                    ||
                    s.Email.Contains(
                        keyword,
                        StringComparison.OrdinalIgnoreCase));
            }

            // Filter by Administrative Class.
            if (request.ClassId.HasValue)
            {
                var classId = request.ClassId.Value;

                query = query.Where(
                    s => s.ClassId == classId);
            }

            // Filter by Student Status.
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

        // ======================================
        // Check Email Exists
        // ======================================

        public Task<bool> EmailExistsAsync(
            string email,
            int? excludeStudentId = null,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                Students.Any(s =>
                    string.Equals(
                        s.Email,
                        email,
                        StringComparison.OrdinalIgnoreCase)
                    &&
                    (!excludeStudentId.HasValue ||
                     s.StudentId != excludeStudentId.Value)));
        }

        // ======================================
        // Check Administrative Class Exists
        // ======================================

        public Task<bool> ClassExistsAsync(
            int classId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(classId == 1);
        }

        // ======================================
        // Add Student
        // ======================================

        public Task AddAsync(
            Student student,
            CancellationToken cancellationToken = default)
        {
            Students.Add(student);

            return Task.CompletedTask;
        }

        // ======================================
        // Update Student
        // ======================================

        public void Update(Student student)
        {
            // No database operation in unit tests.
        }

        // ======================================
        // Remove Student
        // ======================================

        public void Remove(Student student)
        {
            Students.Remove(student);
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
