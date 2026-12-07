
using System;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeOwnershipRepositoryIntegrationTests
{
    // ==========================================
    // 1. TEST DATABASE CONFIGURATION
    // ==========================================

    private const string TestDatabase =
        "SIMS_Concurrency_Test";

    private const int TestSectionId = 1;

    private const int TestGradeSheetId = 1;

    // ==========================================
    // 2. CREATE DATABASE OPTIONS
    // ==========================================

    private static DbContextOptions<SIMSDbContext>
        CreateOptions()
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "SIMS_CONCURRENCY_TEST_CONNECTION");

        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            "Missing SIMS_CONCURRENCY_TEST_CONNECTION.");

        var builder =
            new SqlConnectionStringBuilder(
                connectionString!);

        Assert.True(
            string.Equals(
                builder.InitialCatalog,
                TestDatabase,
                StringComparison.OrdinalIgnoreCase),
            "Only SIMS_Concurrency_Test is allowed.");

        return new DbContextOptionsBuilder<SIMSDbContext>()
            .UseSqlServer(connectionString)
            .Options;
    }

    // ==========================================
    // 3. VERIFY ACTUAL DATABASE
    // ==========================================

    private static async Task VerifyDatabaseAsync(
        SIMSDbContext context)
    {
        var databaseName =
            await context.Database
                .SqlQueryRaw<string>(
                    """
                    SELECT CAST(
                        DB_NAME() AS nvarchar(128)
                    ) AS Value
                    """)
                .SingleAsync();

        Assert.Equal(
            TestDatabase,
            databaseName);
    }

    // ==========================================
    // TC01: LECTURER SECTION OWNERSHIP
    // ==========================================

    [Fact]
    public async Task LecturerSectionOwnership_MatchesDatabase()
    {
        var options = CreateOptions();

        await using var context =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(context);

        var section =
            await context.CourseSections
                .AsNoTracking()
                .SingleAsync(x =>
                    x.SectionId == TestSectionId);

        var users =
            await context.UserAccounts
                .AsNoTracking()
                .Select(x => new
                {
                    x.UserId,
                    x.LecturerId
                })
                .ToListAsync();

        Assert.NotEmpty(users);

        var repository =
            new GradeOwnershipRepository(context);

        foreach (var user in users)
        {
            var expected =
                user.LecturerId.HasValue &&
                user.LecturerId.Value ==
                    section.LecturerId;

            var actual =
                await repository
                    .IsLecturerAssignedToSectionAsync(
                        user.UserId,
                        section.SectionId);

            Assert.Equal(expected, actual);
        }

        Console.WriteLine(
            "TC01 PASSED: Lecturer section ownership " +
            "matches UserAccount and CourseSection.");
    }

    // ==========================================
    // TC02: LECTURER GRADESHEET OWNERSHIP
    // ==========================================

    [Fact]
    public async Task LecturerGradeSheetOwnership_MatchesDatabase()
    {
        var options = CreateOptions();

        await using var context =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(context);

        var sheet =
            await context.GradeSheets
                .AsNoTracking()
                .SingleAsync(x =>
                    x.GradeSheetId == TestGradeSheetId);

        var section =
            await context.CourseSections
                .AsNoTracking()
                .SingleAsync(x =>
                    x.SectionId == sheet.SectionId);

        var users =
            await context.UserAccounts
                .AsNoTracking()
                .Select(x => new
                {
                    x.UserId,
                    x.LecturerId
                })
                .ToListAsync();

        Assert.NotEmpty(users);

        var repository =
            new GradeOwnershipRepository(context);

        foreach (var user in users)
        {
            var expected =
                user.LecturerId.HasValue &&
                user.LecturerId.Value ==
                    section.LecturerId;

            var actual =
                await repository
                    .IsLecturerAssignedToGradeSheetAsync(
                        user.UserId,
                        sheet.GradeSheetId);

            Assert.Equal(expected, actual);
        }

        Console.WriteLine(
            "TC02 PASSED: Lecturer GradeSheet ownership " +
            "matches the assigned CourseSection.");
    }

    // ==========================================
    // TC03: STUDENTS CANNOT VIEW DRAFT GRADES
    // ==========================================

    [Fact]
    public async Task DraftGrades_AreNotVisibleToStudents()
    {
        var options = CreateOptions();

        await using var context =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(context);

        var sheet =
            await context.GradeSheets
                .AsNoTracking()
                .SingleAsync(x =>
                    x.GradeSheetId == TestGradeSheetId);

        Assert.Equal("Draft", sheet.Status);

        var entries =
            await context.GradeEntries
                .AsNoTracking()
                .Where(x =>
                    x.GradeSheetId == TestGradeSheetId)
                .Select(x => x.GradeEntryId)
                .ToListAsync();

        Assert.NotEmpty(entries);

        var userIds =
            await context.UserAccounts
                .AsNoTracking()
                .Select(x => x.UserId)
                .ToListAsync();

        Assert.NotEmpty(userIds);

        var repository =
            new GradeOwnershipRepository(context);

        foreach (var userId in userIds)
        {
            foreach (var entryId in entries)
            {
                var canView =
                    await repository
                        .CanStudentViewGradeEntryAsync(
                            userId,
                            entryId);

                Assert.False(canView);
            }
        }

        Console.WriteLine(
            "TC03 PASSED: Draft GradeEntries " +
            "are not visible to students.");
    }

    // ==========================================
    // TC04: INVALID AND NONEXISTENT IDS
    // ==========================================

    [Fact]
    public async Task InvalidIdentifiers_AreRejected()
    {
        var options = CreateOptions();

        await using var context =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(context);

        var repository =
            new GradeOwnershipRepository(context);

        // Invalid lecturer user ID.

        Assert.False(
            await repository
                .IsLecturerAssignedToSectionAsync(
                    0,
                    TestSectionId));

        Assert.False(
            await repository
                .IsLecturerAssignedToSectionAsync(
                    -1,
                    TestSectionId));

        // Invalid section ID.

        Assert.False(
            await repository
                .IsLecturerAssignedToSectionAsync(
                    1,
                    0));

        // Nonexistent section.

        Assert.False(
            await repository
                .IsLecturerAssignedToSectionAsync(
                    1,
                    int.MaxValue));

        // Invalid GradeSheet.

        Assert.False(
            await repository
                .IsLecturerAssignedToGradeSheetAsync(
                    0,
                    TestGradeSheetId));

        Assert.False(
            await repository
                .IsLecturerAssignedToGradeSheetAsync(
                    1,
                    0));

        Assert.False(
            await repository
                .IsLecturerAssignedToGradeSheetAsync(
                    1,
                    int.MaxValue));

        // Invalid GradeEntry.

        Assert.False(
            await repository
                .CanStudentViewGradeEntryAsync(
                    0,
                    1));

        Assert.False(
            await repository
                .CanStudentViewGradeEntryAsync(
                    1,
                    0));

        Assert.False(
            await repository
                .CanStudentViewGradeEntryAsync(
                    1,
                    long.MaxValue));

        Console.WriteLine(
            "TC04 PASSED: Invalid and nonexistent " +
            "identifiers are rejected.");
    }
}
