
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeSheetSubmissionReadyIntegrationTests
{
    private const string DatabaseName =
        "SIMS_Concurrency_Test";

    // ==========================================
    // 1. Create SQL Server Options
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

        var builder = new SqlConnectionStringBuilder(
            connectionString!);

        Assert.True(
            string.Equals(
                builder.InitialCatalog,
                DatabaseName,
                StringComparison.OrdinalIgnoreCase),
            "Only SIMS_Concurrency_Test is permitted.");

        return new DbContextOptionsBuilder<SIMSDbContext>()
            .UseSqlServer(connectionString)
            .Options;
    }

    // ==========================================
    // TC04: Complete GradeSheet
    // ==========================================

    [Fact]
    public async Task CompleteRequiredScores_ReturnsTrue()
    {
        var options = CreateOptions();

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(60));

        var ct = timeout.Token;

        await using var context =
            new SIMSDbContext(options);

        // ======================================
        // 2. Verify Actual Database
        // ======================================

        var actualDatabase = await context.Database
            .SqlQueryRaw<string>(
                """
                SELECT CAST(DB_NAME() AS nvarchar(128))
                    AS Value
                """)
            .SingleAsync(ct);

        Assert.Equal(DatabaseName, actualDatabase);

        // ======================================
        // 3. Find Existing Test References
        // ======================================

        // Reuse ONLY the artificial records
        // seeded for Grade Management testing.

        var studentId = await context.Students
            .AsNoTracking()
            .Where(x =>
                x.StudentCode == "TEST-STU-001")
            .Select(x => x.StudentId)
            .SingleAsync(ct);

        var lecturerId = await context.Lecturers
            .AsNoTracking()
            .Where(x =>
                x.LecturerCode == "TEST-LEC-001")
            .Select(x => x.LecturerId)
            .SingleAsync(ct);

        var semesterId = await context.Semesters
            .AsNoTracking()
            .Where(x =>
                x.SemesterName ==
                    "Grade Test Semester 2026")
            .Select(x => x.SemesterId)
            .SingleAsync(ct);

        // Use unique values to prevent collisions
        // with other tests and existing data.

        var suffix = Guid.NewGuid()
            .ToString("N")[..20];

        var courseCode = $"GRT-{suffix}";
        var sectionCode = $"GRT-SEC-{suffix}";

        // ======================================
        // 4. Begin Transaction
        // ======================================

        await using (var transaction =
            await context.Database.BeginTransactionAsync(
                ct))
        {
            // ==================================
            // 5. Create Isolated Test Records
            // ==================================

            // The SQL uses the real SIMS schema.
            // Every inserted row belongs to
            // this transaction and will rollback.

            await context.Database
                .ExecuteSqlInterpolatedAsync(
                    $"""
                    DECLARE @CourseId INT;
                    DECLARE @SectionId INT;
                    DECLARE @EnrollmentId BIGINT;
                    DECLARE @ComponentAId INT;
                    DECLARE @ComponentBId INT;
                    DECLARE @GradeSheetId INT;

                    INSERT INTO dbo.Course
                        (CourseCode, CourseName, Credits)
                    VALUES
                        ({courseCode},
                         N'Isolated Grade Readiness Test',
                         3);

                    SET @CourseId =
                        CONVERT(INT, SCOPE_IDENTITY());

                    INSERT INTO dbo.CourseSection
                    (
                        SectionCode,
                        CourseId,
                        SemesterId,
                        LecturerId,
                        Capacity,
                        Status
                    )
                    VALUES
                    (
                        {sectionCode},
                        @CourseId,
                        {semesterId},
                        {lecturerId},
                        30,
                        'Open'
                    );

                    SET @SectionId =
                        CONVERT(INT, SCOPE_IDENTITY());

                    INSERT INTO dbo.Enrollment
                    (
                        StudentId,
                        SectionId,
                        RegisteredAt,
                        RegistrationStatus
                    )
                    VALUES
                    (
                        {studentId},
                        @SectionId,
                        SYSUTCDATETIME(),
                        'Registered'
                    );

                    SET @EnrollmentId =
                        CONVERT(BIGINT, SCOPE_IDENTITY());

                    INSERT INTO dbo.GradeComponent
                    (
                        CourseId,
                        ComponentName,
                        Weight,
                        IsRequired
                    )
                    VALUES
                    (
                        @CourseId,
                        N'Assignment',
                        40.00,
                        1
                    );

                    SET @ComponentAId =
                        CONVERT(INT, SCOPE_IDENTITY());

                    INSERT INTO dbo.GradeComponent
                    (
                        CourseId,
                        ComponentName,
                        Weight,
                        IsRequired
                    )
                    VALUES
                    (
                        @CourseId,
                        N'Final Exam',
                        60.00,
                        1
                    );

                    SET @ComponentBId =
                        CONVERT(INT, SCOPE_IDENTITY());

                    INSERT INTO dbo.GradeSheet
                        (SectionId, Status)
                    VALUES
                        (@SectionId, 'Draft');

                    SET @GradeSheetId =
                        CONVERT(INT, SCOPE_IDENTITY());

                    INSERT INTO dbo.GradeEntry
                    (
                        GradeSheetId,
                        EnrollmentId,
                        ComponentId,
                        Score,
                        UpdatedAt
                    )
                    VALUES
                    (
                        @GradeSheetId,
                        @EnrollmentId,
                        @ComponentAId,
                        0.00,
                        SYSUTCDATETIME()
                    ),
                    (
                        @GradeSheetId,
                        @EnrollmentId,
                        @ComponentBId,
                        9.50,
                        SYSUTCDATETIME()
                    );
                    """,
                    ct);

            // ==================================
            // 6. Find New GradeSheet
            // ==================================

            var gradeSheetId = await (
                from sheet in context.GradeSheets
                    .AsNoTracking()

                join section in context.CourseSections
                    .AsNoTracking()
                    on sheet.SectionId
                    equals section.SectionId

                where section.SectionCode == sectionCode

                select sheet.GradeSheetId
            ).SingleAsync(ct);

            // ==================================
            // 7. Execute Actual Repository
            // ==================================

            var repository =
                new GradeSheetSubmissionReadinessRepository(
                    context);

            var result =
                await repository
                    .IsReadyForSubmissionAsync(
                        gradeSheetId,
                        ct);

            Assert.True(
                result,
                "A GradeSheet with all required " +
                "scores and 100% total weight " +
                "must be ready for submission.");

            Console.WriteLine(
                "TC04 PASSED: Complete GradeSheet " +
                "is ready for submission.");

            // ==================================
            // 8. Rollback All Test Inserts
            // ==================================

            await transaction.RollbackAsync(ct);
        }

        // ======================================
        // 9. Verify Cleanup
        // ======================================

        await using var verifyContext =
            new SIMSDbContext(options);

        var remainingSections =
            await verifyContext.CourseSections
                .AsNoTracking()
                .CountAsync(
                    x => x.SectionCode == sectionCode,
                    ct);

        var remainingCourses =
            await verifyContext.Courses
                .AsNoTracking()
                .CountAsync(
                    x => x.CourseCode == courseCode,
                    ct);

        Assert.Equal(0, remainingSections);
        Assert.Equal(0, remainingCourses);

        Console.WriteLine(
            "TC04 CLEANUP PASSED: Test transaction " +
            "was rolled back.");
    }
}
