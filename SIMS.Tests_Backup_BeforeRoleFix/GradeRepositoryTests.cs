
using System;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeRepositoryTests
{
    // ==========================================
    // 1. SQL Server Test Configuration
    // ==========================================

    private static async Task<SIMSDbContext>
        CreateContextAsync()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "SIMS_GRADE_READONLY_CONNECTION");

        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            "Missing environment variable: " +
            "SIMS_GRADE_READONLY_CONNECTION");

        var connectionBuilder =
            new SqlConnectionStringBuilder(
                connectionString!);

        // Safety: This group of tests reads
        // only from the existing SIMSDB.

        Assert.True(
            string.Equals(
                connectionBuilder.InitialCatalog,
                "SIMSDB",
                StringComparison.OrdinalIgnoreCase),
            "The connection must target SIMSDB.");

        var options =
            new DbContextOptionsBuilder<SIMSDbContext>()
                .UseSqlServer(connectionString)
                .Options;

        var context = new SIMSDbContext(options);

        try
        {
            var databaseName =
                await context.Database
                    .SqlQueryRaw<string>(
                        """
                        SELECT CAST(DB_NAME() AS nvarchar(128))
                            AS Value
                        """)
                    .SingleAsync();

            Assert.Equal(
                "SIMSDB",
                databaseName,
                ignoreCase: true);

            return context;
        }
        catch
        {
            await context.DisposeAsync();
            throw;
        }
    }

    // ==========================================
    // TC01: Get All GradeSheets
    // ==========================================

    [Fact]
    public async Task GetAllSheets_ReturnsExistingSheets()
    {
        await using var context =
            await CreateContextAsync();

        var repository =
            new GradeRepository(context);

        var sheets =
            await repository.GetAllSheetsAsync();

        Assert.NotEmpty(sheets);

        Assert.All(sheets, sheet =>
        {
            Assert.True(sheet.GradeSheetId > 0);
            Assert.True(sheet.SectionId > 0);
            Assert.False(
                string.IsNullOrWhiteSpace(sheet.Status));
        });
    }

    // ==========================================
    // TC02: Get GradeSheet By ID
    // ==========================================

    [Fact]
    public async Task GetSheetById_ReturnsCorrectSheet()
    {
        await using var context =
            await CreateContextAsync();

        var repository =
            new GradeRepository(context);

        var sheets =
            await repository.GetAllSheetsAsync();

        var expected = Assert.Single(
            sheets.Take(1));

        var actual =
            await repository.GetSheetByIdAsync(
                expected.GradeSheetId);

        Assert.NotNull(actual);

        Assert.Equal(
            expected.GradeSheetId,
            actual.GradeSheetId);

        Assert.Equal(
            expected.SectionId,
            actual.SectionId);
    }

    // ==========================================
    // TC03: Get GradeSheet By SectionId
    // ==========================================

    [Fact]
    public async Task GetSheetBySectionId_ReturnsCorrectSheet()
    {
        await using var context =
            await CreateContextAsync();

        var repository =
            new GradeRepository(context);

        var sheets =
            await repository.GetAllSheetsAsync();

        var expected = Assert.Single(
            sheets.Take(1));

        var actual =
            await repository.GetSheetBySectionIdAsync(
                expected.SectionId);

        Assert.NotNull(actual);

        Assert.Equal(
            expected.GradeSheetId,
            actual.GradeSheetId);
    }

    // ==========================================
    // TC04: Get Components By CourseId
    // ==========================================

    [Fact]
    public async Task GetComponentsByCourse_ReturnsCorrectCourse()
    {
        await using var context =
            await CreateContextAsync();

        var repository =
            new GradeRepository(context);

        var courseId = await context.GradeComponents
            .AsNoTracking()
            .Select(x => x.CourseId)
            .FirstAsync();

        var components =
            await repository
                .GetComponentsByCourseIdAsync(
                    courseId);

        Assert.NotEmpty(components);

        Assert.All(components, component =>
        {
            Assert.Equal(
                courseId,
                component.CourseId);

            Assert.True(component.Weight > 0m);
            Assert.True(component.Weight <= 100m);
        });
    }

    // ==========================================
    // TC05: Get Component By ID
    // ==========================================

    [Fact]
    public async Task GetComponentById_ReturnsCorrectComponent()
    {
        await using var context =
            await CreateContextAsync();

        var repository =
            new GradeRepository(context);

        var expected = await context.GradeComponents
            .AsNoTracking()
            .FirstAsync();

        var actual =
            await repository.GetComponentByIdAsync(
                expected.ComponentId);

        Assert.NotNull(actual);

        Assert.Equal(
            expected.ComponentId,
            actual.ComponentId);

        Assert.Equal(
            expected.CourseId,
            actual.CourseId);

        Assert.Equal(
            expected.Weight,
            actual.Weight);
    }

    // ==========================================
    // TC06: Get GradeEntries By Sheet
    // ==========================================

    [Fact]
    public async Task GetEntriesBySheet_ReturnsCorrectEntries()
    {
        await using var context =
            await CreateContextAsync();

        var repository =
            new GradeRepository(context);

        var sheetId = await context.GradeEntries
            .AsNoTracking()
            .Select(x => x.GradeSheetId)
            .FirstAsync();

        var entries =
            await repository.GetEntriesBySheetIdAsync(
                sheetId);

        Assert.NotEmpty(entries);

        Assert.All(entries, entry =>
        {
            Assert.Equal(
                sheetId,
                entry.GradeSheetId);

            Assert.True(entry.GradeEntryId > 0);
            Assert.True(entry.EnrollmentId > 0);
        });
    }

    // ==========================================
    // TC07: Get GradeEntry By ID
    // ==========================================

    [Fact]
    public async Task GetEntryById_ReturnsCorrectEntry()
    {
        await using var context =
            await CreateContextAsync();

        var repository =
            new GradeRepository(context);

        var expected = await context.GradeEntries
            .AsNoTracking()
            .FirstAsync();

        var actual =
            await repository.GetEntryByIdAsync(
                expected.GradeEntryId);

        Assert.NotNull(actual);

        Assert.Equal(
            expected.GradeEntryId,
            actual.GradeEntryId);

        Assert.Equal(
            expected.EnrollmentId,
            actual.EnrollmentId);

        Assert.Equal(
            expected.ComponentId,
            actual.ComponentId);

        Assert.Equal(
            expected.Score,
            actual.Score);
    }

    // ==========================================
    // TC08: Get GradeChangeHistory
    // ==========================================

    [Fact]
    public async Task GetChangeHistory_ReturnsMatchingEntries()
    {
        await using var context =
            await CreateContextAsync();

        var repository =
            new GradeRepository(context);

        var gradeEntryId = await context.GradeEntries
            .AsNoTracking()
            .Select(x => x.GradeEntryId)
            .FirstAsync();

        var histories =
            await repository
                .GetChangeHistoryByEntryIdAsync(
                    gradeEntryId);

        // An empty history is valid when
        // no scores have been updated yet.

        Assert.All(histories, history =>
        {
            Assert.Equal(
                gradeEntryId,
                history.GradeEntryId);
        });
    }

    // ==========================================
    // TC09: Get Approval Records
    // ==========================================

    [Fact]
    public async Task GetApprovalRecords_ReturnsMatchingSheets()
    {
        await using var context =
            await CreateContextAsync();

        var repository =
            new GradeRepository(context);

        var gradeSheetId = await context.GradeSheets
            .AsNoTracking()
            .Select(x => x.GradeSheetId)
            .FirstAsync();

        var approvals =
            await repository
                .GetApprovalRecordsBySheetIdAsync(
                    gradeSheetId);

        // No approvals is also valid
        // for a Draft GradeSheet.

        Assert.All(approvals, approval =>
        {
            Assert.Equal(
                gradeSheetId,
                approval.GradeSheetId);
        });
    }

    // ==========================================
    // TC10: Validate Related Records
    // ==========================================

    [Fact]
    public async Task ValidateRelations_AndUserAccount()
    {
        await using var context =
            await CreateContextAsync();

        var repository =
            new GradeRepository(context);

        var gradeEntryId = await context.GradeEntries
            .AsNoTracking()
            .Select(x => x.GradeEntryId)
            .FirstAsync();

        var consistent =
            await repository.IsGradeEntryConsistentAsync(
                gradeEntryId);

        Assert.True(
            consistent,
            "GradeEntry must match its " +
            "GradeSheet, Enrollment and Course.");

        // Verify that an invalid user ID
        // does not pass account validation.

        var invalidUserExists =
            await repository.UserAccountExistsAsync(0);

        Assert.False(invalidUserExists);

        var realUserId = await context.UserAccounts
            .AsNoTracking()
            .Select(x => x.UserId)
            .FirstAsync();

        var realUserExists =
            await repository.UserAccountExistsAsync(
                realUserId);

        Assert.True(realUserExists);
    }
}
