
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Infrastructure;
using SIMS.Infrastructure.Persistence;

namespace SIMS.Tests;

public sealed class DatabaseSchemaConsistencyTests
{
    [Fact]
    public async Task EFCoreColumns_MustMatch_SQLServerSchema()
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

        // ==========================================
        // 2. Dependency Injection
        // ==========================================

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
        // 3. Get SQL Server Column Metadata
        // ==========================================

        var sql = """
            SELECT
                SCHEMA_NAME(t.schema_id) AS SchemaName,
                t.name AS TableName,
                c.name AS ColumnName,
                ty.name AS DataType,
                c.max_length AS MaxLength,
                c.precision AS NumericPrecision,
                c.scale AS NumericScale,
                c.is_nullable AS IsNullable
            FROM sys.tables AS t
            INNER JOIN sys.columns AS c
                ON t.object_id = c.object_id
            INNER JOIN sys.types AS ty
                ON c.user_type_id = ty.user_type_id
            WHERE SCHEMA_NAME(t.schema_id) = 'dbo';
            """;

        var sqlColumns = new Dictionary<
            string, (string Type, bool Nullable)>();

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
                var schema = reader.GetString(0);
                var table = reader.GetString(1);
                var column = reader.GetString(2);
                var dataType = reader.GetString(3);

                var maxLength = reader.GetInt16(4);
                var precision = reader.GetByte(5);
                var scale = reader.GetByte(6);
                var isNullable = reader.GetBoolean(7);

                var type = dataType.ToLowerInvariant();

                if (type is "nvarchar" or "nchar")
                {
                    type += maxLength == -1
                        ? "(max)"
                        : $"({maxLength / 2})";
                }
                else if (type is "varchar" or "char"
                         or "varbinary" or "binary")
                {
                    type += maxLength == -1
                        ? "(max)"
                        : $"({maxLength})";
                }
                else if (type is "decimal" or "numeric")
                {
                    type += $"({precision},{scale})";
                }

                var key = MakeKey(schema, table, column);

                sqlColumns[key] = (Normalize(type), isNullable);
            }
        }
        finally
        {
            await connection.CloseAsync();
        }

        // ==========================================
        // 4. Compare EF Core With SQL Server
        // ==========================================

        var errors = new List<string>();

        var entities = db.Model.GetEntityTypes()
            .Where(e => e.GetTableName() != null)
            .ToList();

        if (entities.Count != 24)
        {
            errors.Add(
                $"Expected 24 entities, found {entities.Count}.");
        }

        foreach (var entity in entities)
        {
            var table = entity.GetTableName()!;
            var schema = entity.GetSchema() ?? "dbo";

            var storeObject =
                StoreObjectIdentifier.Table(table, schema);

            foreach (var property in entity.GetProperties())
            {
                var column =
                    property.GetColumnName(storeObject);

                if (column == null)
                    continue;

                var key = MakeKey(schema, table, column);

                if (!sqlColumns.TryGetValue(key, out var actual))
                {
                    errors.Add(
                        $"{table}.{column}: column not found.");
                    continue;
                }

                var expectedType = Normalize(
                    property.GetColumnType()
                    ?? property.GetRelationalTypeMapping().StoreType);

                if (expectedType != actual.Type)
                {
                    errors.Add(
                        $"{table}.{column}: " +
                        $"EF={expectedType}, SQL={actual.Type}");
                }

                if (property.IsNullable != actual.Nullable)
                {
                    errors.Add(
                        $"{table}.{column}: " +
                        $"EF Nullable={property.IsNullable}, " +
                        $"SQL Nullable={actual.Nullable}");
                }
            }
        }

        // ==========================================
        // 5. Test Result
        // ==========================================

        Assert.True(
            errors.Count == 0,
            "EF Core and SQL Server schema mismatches:" +
            Environment.NewLine +
            string.Join(Environment.NewLine, errors));
    }

    private static string MakeKey(
        string schema,
        string table,
        string column)
    {
        return $"{schema}.{table}.{column}"
            .ToLowerInvariant();
    }

    private static string Normalize(string type)
    {
        type = type.ToLowerInvariant()
            .Replace(" ", "");

        // SQL Server uses timestamp as an alias
        // for rowversion.
        if (type == "rowversion")
            return "timestamp";

        // These SQL types may omit their
        // default precision in EF Core.
        if (type == "datetime2(7)")
            return "datetime2";

        if (type == "datetimeoffset(7)")
            return "datetimeoffset";

        return type;
    }
}
