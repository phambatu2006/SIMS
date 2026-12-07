
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class DatabaseKeyConsistencyTests
{
    [Fact]
    public async Task PrimaryKeysAndForeignKeys_MustMatch_SQLServer()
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
        // 2. Read SQL Server Primary Keys
        // ==========================================

        const string pkSql = """
            SELECT
                t.name AS TableName,
                c.name AS ColumnName
            FROM sys.tables t
            JOIN sys.indexes i
                ON i.object_id = t.object_id
                AND i.is_primary_key = 1
            JOIN sys.index_columns ic
                ON ic.object_id = i.object_id
                AND ic.index_id = i.index_id
            JOIN sys.columns c
                ON c.object_id = ic.object_id
                AND c.column_id = ic.column_id
            WHERE SCHEMA_NAME(t.schema_id) = 'dbo'
              AND t.name <> N'sysdiagrams'
              AND ic.key_ordinal > 0
            ORDER BY t.name, ic.key_ordinal;
            """;

        // ==========================================
        // 3. Read SQL Server Foreign Keys
        // ==========================================

        const string fkSql = """
            SELECT
                fk.object_id AS ForeignKeyId,
                pt.name AS SourceTable,
                pc.name AS SourceColumn,
                rt.name AS TargetTable,
                rc.name AS TargetColumn
            FROM sys.foreign_keys fk
            JOIN sys.foreign_key_columns fkc
                ON fkc.constraint_object_id = fk.object_id
            JOIN sys.tables pt
                ON pt.object_id = fk.parent_object_id
            JOIN sys.columns pc
                ON pc.object_id = fkc.parent_object_id
                AND pc.column_id = fkc.parent_column_id
            JOIN sys.tables rt
                ON rt.object_id = fk.referenced_object_id
            JOIN sys.columns rc
                ON rc.object_id = fkc.referenced_object_id
                AND rc.column_id = fkc.referenced_column_id
            WHERE SCHEMA_NAME(pt.schema_id) = 'dbo'
            ORDER BY fk.object_id, fkc.constraint_column_id;
            """;

        var connection = db.Database.GetDbConnection();

        var sqlPrimaryKeys =
            new Dictionary<string, List<string>>(
                StringComparer.OrdinalIgnoreCase);

        var sqlForeignKeyRows =
            new List<(int Id, string SourceTable,
                string SourceColumn, string TargetTable,
                string TargetColumn)>();

        await connection.OpenAsync();

        try
        {
            await using (var command =
                connection.CreateCommand())
            {
                command.CommandText = pkSql;

                await using var reader =
                    await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    var table = reader.GetString(0);
                    var column = reader.GetString(1);

                    if (!sqlPrimaryKeys.ContainsKey(table))
                        sqlPrimaryKeys[table] = new List<string>();

                    sqlPrimaryKeys[table].Add(column);
                }
            }

            await using (var command =
                connection.CreateCommand())
            {
                command.CommandText = fkSql;

                await using var reader =
                    await command.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    sqlForeignKeyRows.Add((
                        reader.GetInt32(0),
                        reader.GetString(1),
                        reader.GetString(2),
                        reader.GetString(3),
                        reader.GetString(4)
                    ));
                }
            }
        }
        finally
        {
            await connection.CloseAsync();
        }

        // ==========================================
        // 4. Compare Primary Keys
        // ==========================================

        var errors = new List<string>();

        var entities = db.Model.GetEntityTypes()
            .Where(e => e.GetTableName() != null)
            .ToList();

        Assert.Equal(24, entities.Count);

        foreach (var entity in entities)
        {
            var table = entity.GetTableName()!;
            var schema = entity.GetSchema() ?? "dbo";

            var store = StoreObjectIdentifier.Table(
                table, schema);

            var pk = entity.FindPrimaryKey();

            if (pk == null)
            {
                errors.Add($"{table}: EF primary key missing.");
                continue;
            }

            var efColumns = pk.Properties
                .Select(p => p.GetColumnName(store)!)
                .ToArray();

            if (!sqlPrimaryKeys.TryGetValue(
                    table, out var sqlColumns))
            {
                errors.Add(
                    $"{table}: SQL primary key missing.");
                continue;
            }

            if (!efColumns.SequenceEqual(
                    sqlColumns,
                    StringComparer.OrdinalIgnoreCase))
            {
                errors.Add(
                    $"{table}: PK mismatch. " +
                    $"EF=[{string.Join(", ", efColumns)}], " +
                    $"SQL=[{string.Join(", ", sqlColumns)}]");
            }
        }

        // ==========================================
        // 5. Compare Foreign Keys
        // ==========================================

        var sqlForeignKeys = sqlForeignKeyRows
            .GroupBy(x => x.Id)
            .Select(group =>
            {
                var first = group.First();

                return MakeForeignKeySignature(
                    first.SourceTable,
                    group.Select(x => x.SourceColumn),
                    first.TargetTable,
                    group.Select(x => x.TargetColumn));
            })
            .OrderBy(x => x)
            .ToArray();

        var efForeignKeys = new List<string>();

        foreach (var entity in entities)
        {
            var sourceTable = entity.GetTableName()!;
            var sourceSchema = entity.GetSchema() ?? "dbo";

            var sourceStore = StoreObjectIdentifier.Table(
                sourceTable, sourceSchema);

            foreach (var fk in entity.GetForeignKeys())
            {
                var principal = fk.PrincipalEntityType;

                var targetTable = principal.GetTableName();

                if (targetTable == null)
                    continue;

                var targetSchema =
                    principal.GetSchema() ?? "dbo";

                var targetStore =
                    StoreObjectIdentifier.Table(
                        targetTable, targetSchema);

                var sourceColumns = fk.Properties
                    .Select(p => p.GetColumnName(sourceStore)!)
                    .ToArray();

                var targetColumns =
                    fk.PrincipalKey.Properties
                        .Select(p =>
                            p.GetColumnName(targetStore)!)
                        .ToArray();

                efForeignKeys.Add(
                    MakeForeignKeySignature(
                        sourceTable,
                        sourceColumns,
                        targetTable,
                        targetColumns));
            }
        }

        efForeignKeys.Sort(StringComparer.Ordinal);

        var missingInEF = sqlForeignKeys
            .Except(efForeignKeys)
            .ToArray();

        var extraInEF = efForeignKeys
            .Except(sqlForeignKeys)
            .ToArray();

        foreach (var fk in missingInEF)
            errors.Add($"Missing in EF Core: {fk}");

        foreach (var fk in extraInEF)
            errors.Add($"Extra in EF Core: {fk}");

        // ==========================================
        // 6. Verify Expected Counts
        // ==========================================

        Assert.True(
            errors.Count == 0,
            "Database key mismatches:" +
            Environment.NewLine +
            string.Join(Environment.NewLine, errors));

        Assert.Equal(24, sqlPrimaryKeys.Count);
        Assert.Equal(29, sqlForeignKeys.Length);
        Assert.Equal(29, efForeignKeys.Count);
    }

    private static string MakeForeignKeySignature(
        string sourceTable,
        IEnumerable<string> sourceColumns,
        string targetTable,
        IEnumerable<string> targetColumns)
    {
        var source = string.Join(
            ",", sourceColumns).ToLowerInvariant();

        var target = string.Join(
            ",", targetColumns).ToLowerInvariant();

        return $"{sourceTable.ToLowerInvariant()}." +
               $"({source})->" +
               $"{targetTable.ToLowerInvariant()}." +
               $"({target})";
    }
}
