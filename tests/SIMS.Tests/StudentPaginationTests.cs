using Microsoft.EntityFrameworkCore;
using SIMS.Application.Contracts.Students;
using SIMS.Domain.IdentityAcademic;
using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;

namespace SIMS.Tests;

public sealed class StudentPaginationTests
{
    [Fact]
    public async Task GetPageAsync_FiltersBeforeCountingAndPaginatesByStudentId()
    {
        await using var context = await CreateContextAsync();
        var repository = new StudentRepository(context);
        var request = new StudentSearchRequest
        {
            Keyword = "match",
            ClassId = 1,
            Status = "Active"
        };

        var first = await repository.GetPageAsync(request, 1, 2);
        var second = await repository.GetPageAsync(request, 2, 2);
        var unpaged = await repository.SearchAsync(request);

        Assert.Equal(3, first.TotalCount);
        Assert.Equal(2, first.TotalPages);
        Assert.False(first.HasPreviousPage);
        Assert.True(first.HasNextPage);
        Assert.Equal(new[] { 1, 2 }, first.Items.Select(student => student.StudentId));
        Assert.Equal(new[] { 5 }, second.Items.Select(student => student.StudentId));
        Assert.True(second.HasPreviousPage);
        Assert.False(second.HasNextPage);
        Assert.Equal(
            unpaged.Select(student => student.StudentId),
            first.Items.Concat(second.Items).Select(student => student.StudentId));
    }

    [Theory]
    [InlineData(int.MinValue, 1)]
    [InlineData(int.MaxValue, 3)]
    public async Task GetPageAsync_OutOfRangePage_ClampsToAvailablePages(int requested, int expected)
    {
        await using var context = await CreateContextAsync();
        var repository = new StudentRepository(context);

        var page = await repository.GetPageAsync(new StudentSearchRequest(), requested, 2);

        Assert.Equal(expected, page.PageNumber);
        Assert.Equal(6, page.TotalCount);
        Assert.Equal(2, page.Items.Count);
    }

    [Fact]
    public async Task GetPageAsync_NoMatches_ReturnsEmptyFirstPage()
    {
        await using var context = await CreateContextAsync();
        var repository = new StudentRepository(context);

        var page = await repository.GetPageAsync(new StudentSearchRequest { ClassId = 99 }, 2, 20);

        Assert.Equal(1, page.PageNumber);
        Assert.Equal(0, page.TotalPages);
        Assert.Equal(0, page.TotalCount);
        Assert.Empty(page.Items);
        Assert.False(page.HasPreviousPage);
        Assert.False(page.HasNextPage);
    }

    private static async Task<SIMSDbContext> CreateContextAsync()
    {
        var options = new DbContextOptionsBuilder<SIMSDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var context = new SIMSDbContext(options);
        context.Students.AddRange(
            new Student { StudentId = 5, StudentCode = "S5", FullName = "Student Five", Email = "match5@example.com", ClassId = 1, Status = "Active" },
            new Student { StudentId = 4, StudentCode = "match4", FullName = "Student Four", Email = "s4@example.com", ClassId = 2, Status = "Active" },
            new Student { StudentId = 1, StudentCode = "match1", FullName = "Student One", Email = "s1@example.com", ClassId = 1, Status = "Active" },
            new Student { StudentId = 3, StudentCode = "match3", FullName = "Student Three", Email = "s3@example.com", ClassId = 1, Status = "Graduated" },
            new Student { StudentId = 2, StudentCode = "S2", FullName = "match two", Email = "s2@example.com", ClassId = 1, Status = "Active" },
            new Student { StudentId = 6, StudentCode = "S6", FullName = "Student Six", Email = "s6@example.com", ClassId = 1, Status = "Active" });
        await context.SaveChangesAsync();
        return context;
    }
}
