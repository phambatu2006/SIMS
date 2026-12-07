
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class DatabaseUniqueIndexTests
{
    [Fact]
    public async Task ImportantUniqueIndexes_MustMatch_SQLServer()
    {
        // ==========================================
        // 1. Database Configuration
        // ==========================================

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

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddInfrastructure(configuration);

        await using var provider =
            services.BuildServiceProvider();

        await using var scope =
            provider.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<SIMSDbContext>();

        // ==========================================
        // 2. Read SQL Server Unique Indexes
        // ==========================================

        const string sql = """
            SELECT
                t.name AS TableName,
                i.name AS IndexName,
                c.name AS ColumnName,
                i.filter_definition AS FilterDefinition
            FROM sys.indexes i
            INNER JOIN sys.tables t
                ON i.object_id = t.object_id
            INNER JOIN sys.index_columns ic
                ON ic.object_id = i.object_id
                AND ic.index_id = i.index_id
            INNER JOIN sys.columns c
                ON c.object_id = ic.object_id
                AND c.column_id = ic.column_id
            WHERE SCHEMA_NAME(t.schema_id) = 'dbo'
              AND i.is_unique = 1
              AND i.is_primary_key = 0
              AND ic.key_ordinal > 0
            ORDER BY
                t.name,
                i.name,
                ic.key_ordinal;
            """;

        var sqlRows = new List<IndexRow>();

        var connection = db.Database.GetDbConnection();

        await connection.OpenAsync();

        try
        {
            await using var command =
                connection.CreateCommand();

            command.CommandText = sql;

            await using var reader =
                await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                sqlRows.Add(new IndexRow(
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.IsDBNull(3)
                        ? null
                        : reader.GetString(3)
                ));
            }
        }
        finally
        {
            await connection.CloseAsync();
        }

        // Group columns belonging to the same index.
        var sqlIndexes = sqlRows
            .GroupBy(r => new
            {
                r.Table,
                r.IndexName
            })
            .Select(g => new IndexInfo(
                g.Key.Table,
                g.Select(x => x.Column).ToArray(),
                g.First().Filter
            ))
            .ToList();

        // ==========================================
        // 3. Read EF Core Unique Indexes
        // ==========================================

        var efIndexes = new List<IndexInfo>();

        foreach (var entity in db.Model.GetEntityTypes())
        {
            var table = entity.GetTableName();

            if (table == null)
                continue;

            var schema = entity.GetSchema() ?? "dbo";

            var store = StoreObjectIdentifier.Table(
                table, schema);

            foreach (var index in entity.GetIndexes())
            {
                if (!index.IsUnique)
                    continue;

                var columns = index.Properties
                    .Select(p => p.GetColumnName(store)!)
                    .ToArray();

                efIndexes.Add(new IndexInfo(
                    table,
                    columns,
                    index.GetFilter()
                ));
            }
        }

        // ==========================================
        // 4. Check Important Unique Indexes
        // ==========================================

        var expected = new[]
        {
            new IndexInfo(
                "Enrollment",
                new[] { "StudentId", "SectionId" },
                "[RegistrationStatus] IN " +
                "('Registered', 'Completed')"
            ),

            new IndexInfo(
                "UserRoleAssignment",
                new[] { "UserId", "RoleId" },
                "[Status] = 'Active'"
            ),

            new IndexInfo(
                "GradeComponent",
                new[] { "CourseId", "ComponentName" },
                null
            ),

            new IndexInfo(
                "GradeEntry",
                new[] { "EnrollmentId", "ComponentId" },
                null
            ),

            new IndexInfo(
                "UserAccount",
                new[] { "StudentId" },
                "[StudentId] IS NOT NULL"
            ),

            new IndexInfo(
                "UserAccount",
                new[] { "LecturerId" },
                "[LecturerId] IS NOT NULL"
            ),

            new IndexInfo(
                "GradeSheet",
                new[] { "SectionId" },
                null
            )
        };

        var errors = new List<string>();

        foreach (var item in expected)
        {
            var sqlMatch = sqlIndexes.Any(
                i => SameIndex(i, item));

            var efMatch = efIndexes.Any(
                i => SameIndex(i, item));

            var description =
                $"{item.Table} ({string.Join(", ", item.Columns)})";

            if (!sqlMatch)
            {
                errors.Add(
                    $"SQL Server index missing: {description}");
            }

            if (!efMatch)
            {
                errors.Add(
                    $"EF Core index missing: {description}");
            }
        }

        // ==========================================
        // 5. Assert Results
        // ==========================================

        Assert.True(
            errors.Count == 0,
            "Unique index mismatches:" +
            Environment.NewLine +
            string.Join(Environment.NewLine, errors));
    }

    private static bool SameIndex(
        IndexInfo actual,
        IndexInfo expected)
    {
        return string.Equals(
                   actual.Table,
                   expected.Table,
                   StringComparison.OrdinalIgnoreCase)
            && actual.Columns.SequenceEqual(
                   expected.Columns,
                   StringComparer.OrdinalIgnoreCase)
            && NormalizeFilter(actual.Filter)
                == NormalizeFilter(expected.Filter);
    }

    private static string NormalizeFilter(string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
            return string.Empty;

        return new string(
            filter.Where(c =>
                !char.IsWhiteSpace(c) &&
                c != '[' &&
                c != ']' &&
                c != '(' &&
                c != ')')
            .Select(char.ToUpperInvariant)
            .ToArray());
    }

    private sealed record IndexRow(
        string Table,
        string IndexName,
        string Column,
        string? Filter);

    private sealed record IndexInfo(
        string Table,
        string[] Columns,
        string? Filter);
}
