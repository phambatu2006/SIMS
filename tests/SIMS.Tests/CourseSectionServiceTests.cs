
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using SIMS.Application.Contracts.CourseSections;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Services;
using SIMS.Domain.CourseEnrollment;

using Xunit;

namespace SIMS.Tests;

public sealed class CourseSectionServiceTests
{
    // ==========================================
    // 1. Test Data
    // ==========================================

    private static CourseSection FirstSection()
    {
        return new CourseSection
        {
            SectionId = 1,
            SectionCode = "CS101-01",
            CourseId = 1,
            SemesterId = 1,
            LecturerId = 1,
            Capacity = 35,
            Status = "Open"
        };
    }

    private static CourseSection SecondSection()
    {
        return new CourseSection
        {
            SectionId = 2,
            SectionCode = "CS102-01",
            CourseId = 2,
            SemesterId = 1,
            LecturerId = 2,
            Capacity = 30,
            Status = "Open"
        };
    }

    private static CreateCourseSectionRequest ValidCreate()
    {
        return new CreateCourseSectionRequest
        {
            SectionCode = "CS301-01",
            CourseId = 1,
            SemesterId = 1,
            LecturerId = 1,
            Capacity = 30,
            Status = "Open"
        };
    }

    private static UpdateCourseSectionRequest ValidUpdate()
    {
        return new UpdateCourseSectionRequest
        {
            SectionId = 1,
            SectionCode = "CS101-01",
            CourseId = 1,
            SemesterId = 1,
            LecturerId = 1,
            Capacity = 40,
            Status = "Open"
        };
    }

    private static CourseSectionService CreateService(
        FakeCourseSectionRepository repository,
        FakeUnitOfWork? unitOfWork = null)
    {
        return new CourseSectionService(
            repository,
            unitOfWork ?? new FakeUnitOfWork());
    }

    // ==========================================
    // 2. GetAll Tests
    // ==========================================

    [Fact]
    public async Task GetAll_WithData_ReturnsSections()
    {
        var repo = new FakeCourseSectionRepository();

        repo.Sections.Add(FirstSection());
        repo.Sections.Add(SecondSection());

        var service = CreateService(repo);

        var result = await service.GetAllAsync();

        Assert.Equal(2, result.Count);
        Assert.Equal("CS101-01", result[0].SectionCode);
        Assert.Equal("CS102-01", result[1].SectionCode);
    }

    [Fact]
    public async Task GetAll_Empty_ReturnsEmpty()
    {
        var repo = new FakeCourseSectionRepository();
        var service = CreateService(repo);

        var result = await service.GetAllAsync();

        Assert.Empty(result);
    }

    // ==========================================
    // 3. GetById Tests
    // ==========================================

    [Fact]
    public async Task GetById_Existing_ReturnsSection()
    {
        var repo = new FakeCourseSectionRepository();
        repo.Sections.Add(FirstSection());

        var service = CreateService(repo);

        var result = await service.GetByIdAsync(1);

        Assert.NotNull(result);
        Assert.Equal(1, result.SectionId);
        Assert.Equal("CS101-01", result.SectionCode);
        Assert.Equal(35, result.Capacity);
    }

    [Fact]
    public async Task GetById_NotFound_ReturnsNull()
    {
        var repo = new FakeCourseSectionRepository();
        var service = CreateService(repo);

        var result = await service.GetByIdAsync(999);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetById_InvalidId_ReturnsNull()
    {
        var repo = new FakeCourseSectionRepository();
        var service = CreateService(repo);

        var result = await service.GetByIdAsync(0);

        Assert.Null(result);
    }

    // ==========================================
    // 4. GetByCode Tests
    // ==========================================

    [Fact]
    public async Task GetByCode_Existing_ReturnsSection()
    {
        var repo = new FakeCourseSectionRepository();
        repo.Sections.Add(FirstSection());

        var service = CreateService(repo);

        var result =
            await service.GetByCodeAsync("CS101-01");

        Assert.NotNull(result);
        Assert.Equal(1, result.SectionId);
    }

    [Fact]
    public async Task GetByCode_Unknown_ReturnsNull()
    {
        var repo = new FakeCourseSectionRepository();
        var service = CreateService(repo);

        var result =
            await service.GetByCodeAsync("UNKNOWN");

        Assert.Null(result);
    }

    [Fact]
    public async Task GetByCode_Blank_ReturnsNull()
    {
        var repo = new FakeCourseSectionRepository();
        var service = CreateService(repo);

        var result =
            await service.GetByCodeAsync("   ");

        Assert.Null(result);
    }

    // ==========================================
    // 5. Search Tests
    // ==========================================

    [Fact]
    public async Task Search_ByCode_ReturnsMatch()
    {
        var repo = new FakeCourseSectionRepository();

        repo.Sections.Add(FirstSection());
        repo.Sections.Add(SecondSection());

        var service = CreateService(repo);

        var result = await service.SearchAsync(
            "CS101", null, null, null, null);

        var section = Assert.Single(result);
        Assert.Equal("CS101-01", section.SectionCode);
    }

    [Fact]
    public async Task Search_ByMultipleFilters_ReturnsMatch()
    {
        var repo = new FakeCourseSectionRepository();

        repo.Sections.Add(FirstSection());
        repo.Sections.Add(SecondSection());

        var service = CreateService(repo);

        var result = await service.SearchAsync(
            null,
            courseId: 2,
            semesterId: 1,
            lecturerId: 2,
            status: "Open");

        var section = Assert.Single(result);
        Assert.Equal("CS102-01", section.SectionCode);
    }

    [Fact]
    public async Task Search_EmptyFilters_ReturnsAll()
    {
        var repo = new FakeCourseSectionRepository();

        repo.Sections.Add(FirstSection());
        repo.Sections.Add(SecondSection());

        var service = CreateService(repo);

        var result = await service.SearchAsync(
            "  ", null, null, null, "  ");

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task Search_InvalidFilterId_Throws()
    {
        var repo = new FakeCourseSectionRepository();
        var service = CreateService(repo);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.SearchAsync(
                null, -1, null, null, null));
    }

    // ==========================================
    // 6. Create Tests
    // ==========================================

    [Fact]
    public async Task Create_Valid_SavesChanges()
    {
        var repo = new FakeCourseSectionRepository();
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        var result = await service.CreateAsync(
            ValidCreate());

        Assert.Equal("CS301-01", result.SectionCode);
        Assert.Equal(30, result.Capacity);
        Assert.Equal("Open", result.Status);

        Assert.Single(repo.Sections);
        Assert.Equal(1, repo.AddCount);
        Assert.Equal(1, uow.SaveCount);
    }

    [Fact]
    public async Task Create_TrimsText()
    {
        var repo = new FakeCourseSectionRepository();
        var service = CreateService(repo);

        var request = ValidCreate();

        request.SectionCode = "  CS301-01  ";
        request.Status = "  Open  ";

        var result = await service.CreateAsync(request);

        Assert.Equal("CS301-01", result.SectionCode);
        Assert.Equal("Open", result.Status);
    }

    [Fact]
    public async Task Create_DuplicateCode_Throws()
    {
        var repo = new FakeCourseSectionRepository();
        repo.Sections.Add(FirstSection());

        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        var request = ValidCreate();
        request.SectionCode = "CS101-01";

        var error =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.CreateAsync(request));

        Assert.Contains(
            "Section code already exists",
            error.Message);

        Assert.Equal(0, repo.AddCount);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task Create_BlankCode_Throws()
    {
        var repo = new FakeCourseSectionRepository();
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        var request = ValidCreate();
        request.SectionCode = "   ";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Empty(repo.Sections);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task Create_TooLongCode_Throws()
    {
        var repo = new FakeCourseSectionRepository();
        var service = CreateService(repo);

        var request = ValidCreate();
        request.SectionCode = new string('A', 46);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));
    }

    [Fact]
    public async Task Create_ZeroCapacity_Throws()
    {
        var repo = new FakeCourseSectionRepository();
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        var request = ValidCreate();
        request.Capacity = 0;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));

        Assert.Equal(0, repo.AddCount);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task Create_NegativeCapacity_Throws()
    {
        var repo = new FakeCourseSectionRepository();
        var service = CreateService(repo);

        var request = ValidCreate();
        request.Capacity = -1;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));
    }

    [Fact]
    public async Task Create_InvalidCourse_Throws()
    {
        var repo = new FakeCourseSectionRepository();
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        repo.ValidCourseIds.Clear();

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(ValidCreate()));

        Assert.Equal(0, repo.AddCount);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task Create_InvalidSemester_Throws()
    {
        var repo = new FakeCourseSectionRepository();
        var service = CreateService(repo);

        repo.ValidSemesterIds.Clear();

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(ValidCreate()));
    }

    [Fact]
    public async Task Create_InvalidLecturer_Throws()
    {
        var repo = new FakeCourseSectionRepository();
        var service = CreateService(repo);

        repo.ValidLecturerIds.Clear();

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(ValidCreate()));
    }

    [Fact]
    public async Task Create_BlankStatus_Throws()
    {
        var repo = new FakeCourseSectionRepository();
        var service = CreateService(repo);

        var request = ValidCreate();
        request.Status = "   ";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));
    }

    [Fact]
    public async Task Create_TooLongStatus_Throws()
    {
        var repo = new FakeCourseSectionRepository();
        var service = CreateService(repo);

        var request = ValidCreate();
        request.Status = new string('S', 25);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(request));
    }

    // ==========================================
    // 7. Update Tests
    // ==========================================

    [Fact]
    public async Task Update_Valid_SavesChanges()
    {
        var repo = new FakeCourseSectionRepository();
        repo.Sections.Add(FirstSection());

        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        var result = await service.UpdateAsync(
            ValidUpdate());

        Assert.True(result);
        Assert.Equal(40, repo.Sections[0].Capacity);
        Assert.True(repo.UpdateCalled);
        Assert.Equal(1, uow.SaveCount);
    }

    [Fact]
    public async Task Update_NotFound_ReturnsFalse()
    {
        var repo = new FakeCourseSectionRepository();
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        var request = ValidUpdate();
        request.SectionId = 999;

        var result = await service.UpdateAsync(request);

        Assert.False(result);
        Assert.False(repo.UpdateCalled);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task Update_DuplicateCode_Throws()
    {
        var repo = new FakeCourseSectionRepository();

        repo.Sections.Add(FirstSection());
        repo.Sections.Add(SecondSection());

        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        var request = ValidUpdate();
        request.SectionCode = "CS102-01";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.False(repo.UpdateCalled);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task Update_SameCode_IsAllowed()
    {
        var repo = new FakeCourseSectionRepository();
        repo.Sections.Add(FirstSection());

        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        var result = await service.UpdateAsync(
            ValidUpdate());

        Assert.True(result);
        Assert.Equal("CS101-01", repo.Sections[0].SectionCode);
        Assert.Equal(1, uow.SaveCount);
    }

    [Fact]
    public async Task Update_InvalidCapacity_Throws()
    {
        var repo = new FakeCourseSectionRepository();
        repo.Sections.Add(FirstSection());

        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        var request = ValidUpdate();
        request.Capacity = -5;

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.False(repo.UpdateCalled);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task Update_InvalidLecturer_Throws()
    {
        var repo = new FakeCourseSectionRepository();
        repo.Sections.Add(FirstSection());

        repo.ValidLecturerIds.Clear();

        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(ValidUpdate()));

        Assert.False(repo.UpdateCalled);
        Assert.Equal(0, uow.SaveCount);
    }

    [Fact]
    public async Task Update_BlankCode_Throws()
    {
        var repo = new FakeCourseSectionRepository();
        repo.Sections.Add(FirstSection());

        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        var request = ValidUpdate();
        request.SectionCode = " ";

        await Assert.ThrowsAsync<ValidationException>(
            () => service.UpdateAsync(request));

        Assert.False(repo.UpdateCalled);
        Assert.Equal(0, uow.SaveCount);
    }

    // ==========================================
    // 8. Fake Repository
    // ==========================================

    private sealed class FakeCourseSectionRepository
        : ICourseSectionRepository
    {
        public List<CourseSection> Sections { get; }
            = new();

        public HashSet<int> ValidCourseIds { get; }
            = new() { 1, 2, 3 };

        public HashSet<int> ValidSemesterIds { get; }
            = new() { 1, 2 };

        public HashSet<int> ValidLecturerIds { get; }
            = new() { 1, 2, 3 };

        public int AddCount { get; private set; }

        public bool UpdateCalled { get; private set; }

        public Task<IReadOnlyList<CourseSection>> GetAllAsync(
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<CourseSection> result = Sections
                .OrderBy(x => x.SectionCode)
                .ToList();

            return Task.FromResult(result);
        }

        public Task<CourseSection?> GetByIdAsync(
            int sectionId,
            CancellationToken cancellationToken = default)
        {
            var result = Sections.FirstOrDefault(
                x => x.SectionId == sectionId);

            return Task.FromResult(result);
        }

        public Task<CourseSection?> GetByCodeAsync(
            string sectionCode,
            CancellationToken cancellationToken = default)
        {
            var result = Sections.FirstOrDefault(x =>
                string.Equals(
                    x.SectionCode,
                    sectionCode,
                    StringComparison.OrdinalIgnoreCase));

            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<CourseSection>> SearchAsync(
            string? keyword,
            int? courseId,
            int? semesterId,
            int? lecturerId,
            string? status,
            CancellationToken cancellationToken = default)
        {
            IEnumerable<CourseSection> query = Sections;

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var value = keyword.Trim();

                query = query.Where(x =>
                    x.SectionCode.Contains(
                        value,
                        StringComparison.OrdinalIgnoreCase));
            }

            if (courseId.HasValue)
            {
                query = query.Where(x =>
                    x.CourseId == courseId.Value);
            }

            if (semesterId.HasValue)
            {
                query = query.Where(x =>
                    x.SemesterId == semesterId.Value);
            }

            if (lecturerId.HasValue)
            {
                query = query.Where(x =>
                    x.LecturerId == lecturerId.Value);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                var value = status.Trim();

                query = query.Where(x =>
                    string.Equals(
                        x.Status,
                        value,
                        StringComparison.OrdinalIgnoreCase));
            }

            IReadOnlyList<CourseSection> result = query
                .OrderBy(x => x.SectionCode)
                .ToList();

            return Task.FromResult(result);
        }

        public Task<bool> CodeExistsAsync(
            string sectionCode,
            int? excludeSectionId = null,
            CancellationToken cancellationToken = default)
        {
            var exists = Sections.Any(x =>
                string.Equals(
                    x.SectionCode,
                    sectionCode,
                    StringComparison.OrdinalIgnoreCase)
                &&
                (!excludeSectionId.HasValue ||
                 x.SectionId != excludeSectionId.Value));

            return Task.FromResult(exists);
        }

        public Task<bool> CourseExistsAsync(
            int courseId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                ValidCourseIds.Contains(courseId));
        }

        public Task<bool> SemesterExistsAsync(
            int semesterId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                ValidSemesterIds.Contains(semesterId));
        }

        public Task<bool> LecturerExistsAsync(
            int lecturerId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                ValidLecturerIds.Contains(lecturerId));
        }

        public Task AddAsync(
            CourseSection section,
            CancellationToken cancellationToken = default)
        {
            Sections.Add(section);
            AddCount++;

            return Task.CompletedTask;
        }

        public void Update(CourseSection section)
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
