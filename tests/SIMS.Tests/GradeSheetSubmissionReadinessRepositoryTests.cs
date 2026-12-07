
using System;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using SIMS.Infrastructure.Persistence;
using SIMS.Infrastructure.Repositories;

using Xunit;

namespace SIMS.Tests;

public sealed class GradeSheetSubmissionReadinessRepositoryTests
{
    // ==========================================
    // 1. Test Database Configuration
    // ==========================================

    private const string TestDatabase =
        "SIMS_Concurrency_Test";

    private static async Task<SIMSDbContext>
        CreateContextAsync()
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

        var options =
            new DbContextOptionsBuilder<SIMSDbContext>()
                .UseSqlServer(connectionString)
                .Options;

        var context =
            new SIMSDbContext(options);

        try
        {
            var actualDatabase =
                await context.Database
                    .SqlQueryRaw<string>(
                        """
                        SELECT
                            CAST(DB_NAME() AS nvarchar(128))
                            AS Value
                        """)
                    .SingleAsync();

            Assert.Equal(
                TestDatabase,
                actualDatabase);

            return context;
        }
        catch
        {
            await context.DisposeAsync();
            throw;
        }
    }

    // ==========================================
    // TC01: Invalid GradeSheetId
    // ==========================================

    [Fact]
    public async Task InvalidGradeSheetId_ReturnsFalse()
    {
        await using var context =
            await CreateContextAsync();

        var repository =
            new GradeSheetSubmissionReadinessRepository(
                context);

        var result =
            await repository
                .IsReadyForSubmissionAsync(0);

        Assert.False(result);
    }

    // ==========================================
    // TC02: Nonexistent GradeSheet
    // ==========================================

    [Fact]
    public async Task MissingGradeSheet_ReturnsFalse()
    {
        await using var context =
            await CreateContextAsync();

        var repository =
            new GradeSheetSubmissionReadinessRepository(
                context);

        // The seeded test database contains
        // GradeSheetId = 1.
        //
        // Use a deliberately nonexistent ID.

        var result =
            await repository
                .IsReadyForSubmissionAsync(
                    int.MaxValue);

        Assert.False(result);
    }

    // ==========================================
    // TC03: Missing Required Grades
    // ==========================================

    [Fact]
    public async Task MissingRequiredScores_ReturnsFalse()
    {
        await using var context =
            await CreateContextAsync();

        var repository =
            new GradeSheetSubmissionReadinessRepository(
                context);

        const int gradeSheetId = 1;

        // Verify the initial seeded state.

        var sheet = await context.GradeSheets
            .AsNoTracking()
            .SingleAsync(
                x => x.GradeSheetId == gradeSheetId);

        Assert.Equal("Draft", sheet.Status);

        var entries = await context.GradeEntries
            .AsNoTracking()
            .Where(
                x => x.GradeSheetId == gradeSheetId)
            .ToListAsync();

        Assert.Equal(2, entries.Count);

        Assert.All(entries, entry =>
        {
            Assert.Null(entry.Score);
        });

        var result =
            await repository
                .IsReadyForSubmissionAsync(
                    gradeSheetId);

        Assert.False(result);

        Console.WriteLine(
            "TC03 PASSED: Missing required " +
            "scores prevent submission.");
    }
}
