
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class GradingDataTests
{
    [Fact]
    public async Task GradingEntities_CanReadDatabase()
    {
        // 1. Cấu hình kết nối SQL Server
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

        // 2. Đăng ký Dependency Injection
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddInfrastructure(configuration);

        await using var provider =
            services.BuildServiceProvider();

        await using var scope =
            provider.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        // 3. Đọc dữ liệu Grading
        var componentCount = await db.GradeComponents
            .AsNoTracking()
            .CountAsync();

        var sheetCount = await db.GradeSheets
            .AsNoTracking()
            .CountAsync();

        var entryCount = await db.GradeEntries
            .AsNoTracking()
            .CountAsync();

        var approvalCount = await db.ApprovalRecords
            .AsNoTracking()
            .CountAsync();

        var historyCount = await db.GradeChangeHistories
            .AsNoTracking()
            .CountAsync();

        // 4. Kiểm tra dữ liệu mẫu chính
        Assert.True(componentCount > 0);
        Assert.True(sheetCount > 0);
        Assert.True(entryCount > 0);

        // Hai bảng lịch sử có thể chưa có dữ liệu
        Assert.True(approvalCount >= 0);
        Assert.True(historyCount >= 0);

        // 5. Kiểm tra RowVersion của GradeSheet
        var sheet = await db.GradeSheets
            .AsNoTracking()
            .FirstAsync();

        Assert.NotNull(sheet.RowVersion);
        Assert.Equal(8, sheet.RowVersion.Length);
    }
}
