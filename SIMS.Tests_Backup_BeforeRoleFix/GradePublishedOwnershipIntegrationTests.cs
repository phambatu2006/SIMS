
using System;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;

using Xunit;

namespace SIMS.Tests;

public sealed class GradePublishedOwnershipIntegrationTests
{
    // ==========================================
    // 1. TEST CONFIGURATION
    // ==========================================

    private const string TestDatabase =
        "SIMS_Concurrency_Test";

    private const int ReferenceSectionId = 1;

    // ==========================================
    // 2. DATABASE OPTIONS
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
            "Only SIMS_Concurrency_Test is permitted.");

        return new DbContextOptionsBuilder<SIMSDbContext>()
            .UseSqlServer(connectionString)
            .Options;
    }

    // ==========================================
    // 3. VERIFY DATABASE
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
    // 4. PUBLISHED OWNERSHIP TEST
    // ==========================================

    [Fact]
    public async Task PublishedGrade_IsVisibleOnlyToOwner()
    {
        var options = CreateOptions();

        // ======================================
        // A. UNIQUE TEST IDENTIFIERS
        // ======================================

        var suffix =
            Guid.NewGuid().ToString("N")[..20];

        var sectionCode =
            $"GPO-SEC-{suffix}";

        var ownerStudentCode =
            $"GPO-S1-{suffix}";

        var otherStudentCode =
            $"GPO-S2-{suffix}";

        var ownerUsername =
            $"gpo_owner_{suffix}";

        var otherUsername =
            $"gpo_other_{suffix}";

        var ownerEmail =
            $"gpo1_{suffix}@example.test";

        var otherEmail =
            $"gpo2_{suffix}@example.test";

        // ======================================
        // B. CREATE CONTEXT
        // ======================================

        await using (var context =
            new SIMSDbContext(options))
        {
            await VerifyDatabaseAsync(context);

            // ==================================
            // C. VERIFY REFERENCE DATA
            // ==================================

            var referenceExists =
                await context.CourseSections
                    .AsNoTracking()
                    .AnyAsync(x =>
                        x.SectionId ==
                        ReferenceSectionId);

            Assert.True(
                referenceExists,
                "Reference CourseSectionId = 1 is missing.");

            // ==================================
            // D. BEGIN TRANSACTION
            // ==================================

            await using var transaction =
                await context.Database
                    .BeginTransactionAsync();

            // The entire test uses one
            // SQL transaction.
            //
            // No CommitAsync is called.
            // Disposing an uncommitted
            // transaction performs rollback.

            // ==================================
            // E. CREATE ISOLATED TEST DATA
            // ==================================

            await context.Database
                .ExecuteSqlInterpolatedAsync(
                    $"""
                    SET XACT_ABORT ON;

                    DECLARE @CourseId INT;
                    DECLARE @SectionId INT;
                    DECLARE @ClassId INT;

                    DECLARE @Student1 INT;
                    DECLARE @Student2 INT;

                    DECLARE @EnrollmentId BIGINT;
                    DECLARE @GradeSheetId INT;
                    DECLARE @ComponentId INT;

                    -- =========================
                    -- 1. REFERENCE COURSE
                    -- =========================

                    SELECT
                        @CourseId = CourseId
                    FROM dbo.CourseSection
                    WHERE SectionId =
                        {ReferenceSectionId};

                    IF @CourseId IS NULL
                    BEGIN
                        THROW 51000,
                            'Reference section missing.',
                            1;
                    END;

                    -- =========================
                    -- 2. REFERENCE COMPONENT
                    -- =========================

                    SELECT TOP (1)
                        @ComponentId = ComponentId
                    FROM dbo.GradeComponent
                    WHERE CourseId = @CourseId
                    ORDER BY ComponentId;

                    IF @ComponentId IS NULL
                    BEGIN
                        THROW 51001,
                            'Reference grade component missing.',
                            1;
                    END;

                    -- =========================
                    -- 3. REFERENCE CLASS
                    -- =========================

                    -- FIX:
                    -- Student.ClassId is NOT NULL.
                    --
                    -- Reuse a valid ClassId from
                    -- an existing test Student.
                    --
                    -- The referenced Class row
                    -- is not modified.

                    SELECT TOP (1)
                        @ClassId = ClassId
                    FROM dbo.Student
                    WHERE ClassId IS NOT NULL
                    ORDER BY StudentId;

                    IF @ClassId IS NULL
                    BEGIN
                        THROW 51002,
                            'No valid Student.ClassId found.',
                            1;
                    END;

                    -- =========================
                    -- 4. CREATE COURSE SECTION
                    -- =========================

                    INSERT INTO dbo.CourseSection
                    (
                        SectionCode,
                        CourseId,
                        SemesterId,
                        LecturerId,
                        Capacity,
                        Status
                    )
                    SELECT
                        {sectionCode},
                        CourseId,
                        SemesterId,
                        LecturerId,
                        30,
                        'Open'
                    FROM dbo.CourseSection
                    WHERE SectionId =
                        {ReferenceSectionId};

                    IF @@ROWCOUNT <> 1
                    BEGIN
                        THROW 51003,
                            'CourseSection insert failed.',
                            1;
                    END;

                    SET @SectionId =
                        CONVERT(INT, SCOPE_IDENTITY());

                    -- =========================
                    -- 5. CREATE OWNER STUDENT
                    -- =========================

                    -- FIX:
                    -- Include ClassId in INSERT.

                    INSERT INTO dbo.Student
                    (
                        StudentCode,
                        FullName,
                        Email,
                        ClassId
                    )
                    VALUES
                    (
                        {ownerStudentCode},
                        N'Grade Ownership Test Student 1',
                        {ownerEmail},
                        @ClassId
                    );

                    SET @Student1 =
                        CONVERT(INT, SCOPE_IDENTITY());

                    -- =========================
                    -- 6. CREATE OTHER STUDENT
                    -- =========================

                    INSERT INTO dbo.Student
                    (
                        StudentCode,
                        FullName,
                        Email,
                        ClassId
                    )
                    VALUES
                    (
                        {otherStudentCode},
                        N'Grade Ownership Test Student 2',
                        {otherEmail},
                        @ClassId
                    );

                    SET @Student2 =
                        CONVERT(INT, SCOPE_IDENTITY());

                    -- =========================
                    -- 7. CREATE USER ACCOUNTS
                    -- =========================

                    INSERT INTO dbo.UserAccount
                    (
                        Username,
                        PasswordHash,
                        StudentId
                    )
                    VALUES
                    (
                        {ownerUsername},
                        N'TEST_ONLY_NOT_A_REAL_PASSWORD_HASH',
                        @Student1
                    ),
                    (
                        {otherUsername},
                        N'TEST_ONLY_NOT_A_REAL_PASSWORD_HASH',
                        @Student2
                    );

                    -- =========================
                    -- 8. CREATE ENROLLMENT
                    -- =========================

                    INSERT INTO dbo.Enrollment
                    (
                        StudentId,
                        SectionId,
                        RegisteredAt,
                        RegistrationStatus
                    )
                    VALUES
                    (
                        @Student1,
                        @SectionId,
                        SYSUTCDATETIME(),
                        'Registered'
                    );

                    SET @EnrollmentId =
                        CONVERT(BIGINT, SCOPE_IDENTITY());

                    -- =========================
                    -- 9. CREATE PUBLISHED SHEET
                    -- =========================

                    INSERT INTO dbo.GradeSheet
                    (
                        SectionId,
                        Status,
                        SubmittedAt,
                        ApprovedAt,
                        PublishedAt
                    )
                    VALUES
                    (
                        @SectionId,
                        'Published',
                        SYSUTCDATETIME(),
                        SYSUTCDATETIME(),
                        SYSUTCDATETIME()
                    );

                    SET @GradeSheetId =
                        CONVERT(INT, SCOPE_IDENTITY());

                    -- =========================
                    -- 10. CREATE GRADE ENTRY
                    -- =========================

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
                        @ComponentId,
                        8.50,
                        SYSUTCDATETIME()
                    );
                    """);

            // ==================================
            // F. GET TEST USER IDS
            // ==================================

            var ownerUserId =
                await context.UserAccounts
                    .AsNoTracking()
                    .Where(x =>
                        x.Username == ownerUsername)
                    .Select(x => x.UserId)
                    .SingleAsync();

            var otherUserId =
                await context.UserAccounts
                    .AsNoTracking()
                    .Where(x =>
                        x.Username == otherUsername)
                    .Select(x => x.UserId)
                    .SingleAsync();

            // ==================================
            // G. GET TEST GRADESHEET
            // ==================================

            var gradeSheetId =
                await (
                    from gradeSheetRow
                        in context.GradeSheets
                            .AsNoTracking()

                    join courseSectionRow
                        in context.CourseSections
                            .AsNoTracking()

                        on gradeSheetRow.SectionId
                        equals courseSectionRow.SectionId

                    where courseSectionRow.SectionCode
                        == sectionCode

                    select gradeSheetRow.GradeSheetId
                ).SingleAsync();

            // ==================================
            // H. GET TEST GRADE ENTRY
            // ==================================

            var gradeEntryId =
                await context.GradeEntries
                    .AsNoTracking()
                    .Where(x =>
                        x.GradeSheetId == gradeSheetId)
                    .Select(x => x.GradeEntryId)
                    .SingleAsync();

            var repository =
                new GradeOwnershipRepository(
                    context);

            // ==================================
            // TC01: OWNER CAN VIEW PUBLISHED
            // ==================================

            var ownerCanView =
                await repository
                    .CanStudentViewGradeEntryAsync(
                        ownerUserId,
                        gradeEntryId);

            Assert.True(
                ownerCanView,
                "Owner must be able to view " +
                "their published grade.");

            Console.WriteLine(
                "TC01 PASSED: Student can view " +
                "their own published grade.");

            // ==================================
            // TC02: OTHER STUDENT DENIED
            // ==================================

            var otherCanView =
                await repository
                    .CanStudentViewGradeEntryAsync(
                        otherUserId,
                        gradeEntryId);

            Assert.False(
                otherCanView,
                "Another student must not " +
                "view this grade.");

            Console.WriteLine(
                "TC02 PASSED: Other student " +
                "cannot view the grade.");

            // ==================================
            // TC03: DRAFT GRADE DENIED
            // ==================================

            var sheet =
                await context.GradeSheets
                    .SingleAsync(x =>
                        x.GradeSheetId == gradeSheetId);

            sheet.Status = "Draft";
            sheet.SubmittedAt = null;
            sheet.ApprovedAt = null;
            sheet.PublishedAt = null;

            await context.SaveChangesAsync();

            var draftCanView =
                await repository
                    .CanStudentViewGradeEntryAsync(
                        ownerUserId,
                        gradeEntryId);

            Assert.False(
                draftCanView,
                "Student must not view " +
                "unpublished grades.");

            Console.WriteLine(
                "TC03 PASSED: Draft grade " +
                "is not visible.");

            // ==================================
            // I. ROLLBACK ALL TEST DATA
            // ==================================

            await transaction.RollbackAsync();

            // If an earlier assertion fails,
            // disposing the transaction rolls
            // back the uncommitted changes.
        }

        // ======================================
        // J. VERIFY CLEANUP
        // ======================================

        await using var verifyContext =
            new SIMSDbContext(options);

        await VerifyDatabaseAsync(verifyContext);

        var remainingSections =
            await verifyContext.CourseSections
                .AsNoTracking()
                .CountAsync(x =>
                    x.SectionCode == sectionCode);

        var remainingStudents =
            await verifyContext.Students
                .AsNoTracking()
                .CountAsync(x =>
                    x.StudentCode == ownerStudentCode ||
                    x.StudentCode == otherStudentCode);

        var remainingAccounts =
            await verifyContext.UserAccounts
                .AsNoTracking()
                .CountAsync(x =>
                    x.Username == ownerUsername ||
                    x.Username == otherUsername);

        Assert.Equal(0, remainingSections);
        Assert.Equal(0, remainingStudents);
        Assert.Equal(0, remainingAccounts);

        Console.WriteLine(
            "TC04 PASSED: All isolated test " +
            "data was rolled back.");
    }
}
