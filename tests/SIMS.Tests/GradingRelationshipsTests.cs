
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class GradingRelationshipsTests
{
    [Fact]
    public async Task GradingEntities_HaveValidRelationships()
    {
        // 1. Cấu hình kết nối database
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:SIMSConnection"] =
                        "Server=.\\SQLEXPRESS;" +
                        "Database=SIMSDB;" +
                        "Trusted_Connection=True;" +
                        "TrustServerCertificate=True;"
                })
            .Build();

        // 2. Đăng ký các dịch vụ
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);

        await using var provider =
            services.BuildServiceProvider();

        await using var scope =
            provider.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        // 3. GradeComponent -> Course
        var invalidComponents = await db.GradeComponents
            .AsNoTracking()
            .CountAsync(g => !db.Courses
                .Any(c => c.CourseId == g.CourseId));

        // 4. GradeSheet -> CourseSection
        var invalidSheets = await db.GradeSheets
            .AsNoTracking()
            .CountAsync(g => !db.CourseSections
                .Any(s => s.SectionId == g.SectionId));

        // 5. GradeEntry -> GradeSheet
        var invalidEntrySheets = await db.GradeEntries
            .AsNoTracking()
            .CountAsync(g => !db.GradeSheets
                .Any(s => s.GradeSheetId == g.GradeSheetId));

        // 6. GradeEntry -> Enrollment
        var invalidEntryEnrollments = await db.GradeEntries
            .AsNoTracking()
            .CountAsync(g => !db.Enrollments
                .Any(e => e.EnrollmentId == g.EnrollmentId));

        // 7. GradeEntry -> GradeComponent
        var invalidEntryComponents = await db.GradeEntries
            .AsNoTracking()
            .CountAsync(g => !db.GradeComponents
                .Any(c => c.ComponentId == g.ComponentId));

        // 8. ApprovalRecord -> GradeSheet
        var invalidApprovalSheets = await db.ApprovalRecords
            .AsNoTracking()
            .CountAsync(a => !db.GradeSheets
                .Any(g => g.GradeSheetId == a.GradeSheetId));

        // 9. ApprovalRecord -> UserAccount
        var invalidApprovalUsers = await db.ApprovalRecords
            .AsNoTracking()
            .CountAsync(a => !db.UserAccounts
                .Any(u => u.UserId == a.DecidedBy));

        // 10. GradeChangeHistory -> GradeEntry
        var invalidHistoryEntries = await db.GradeChangeHistories
            .AsNoTracking()
            .CountAsync(h => !db.GradeEntries
                .Any(g => g.GradeEntryId == h.GradeEntryId));

        // 11. GradeChangeHistory -> UserAccount
        var invalidHistoryUsers = await db.GradeChangeHistories
            .AsNoTracking()
            .CountAsync(h => !db.UserAccounts
                .Any(u => u.UserId == h.ChangedBy));

        // 12. Xác nhận không có khóa ngoại sai
        Assert.Equal(0, invalidComponents);
        Assert.Equal(0, invalidSheets);
        Assert.Equal(0, invalidEntrySheets);
        Assert.Equal(0, invalidEntryEnrollments);
        Assert.Equal(0, invalidEntryComponents);
        Assert.Equal(0, invalidApprovalSheets);
        Assert.Equal(0, invalidApprovalUsers);
        Assert.Equal(0, invalidHistoryEntries);
        Assert.Equal(0, invalidHistoryUsers);
    }
}
