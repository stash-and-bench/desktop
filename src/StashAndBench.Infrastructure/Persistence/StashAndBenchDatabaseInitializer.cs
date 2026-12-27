using Microsoft.EntityFrameworkCore;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Scales;
using System.Data;
using System.Globalization;

namespace StashAndBench.Infrastructure.Persistence;

public sealed class StashAndBenchDatabaseInitializer
{
    private const string InitialCreateMigrationId = "20260602175255_InitialCreate";
    private const string MakeKitLookupsOptionalMigrationId = "20260602202150_MakeKitLookupsOptional";
    private const string AlignLocalCurrencyColumnsMigrationId = "20260603070215_AlignLocalCurrencyColumns";
    private const string ProductVersion = "10.0.8";

    private readonly IDbContextFactory<StashAndBenchDbContext> _dbContextFactory;
    private readonly TimeProvider _timeProvider;

    private static readonly string[] ScaleNames =
    [
        "1/144",
        "1/100",
        "1/72",
        "1/56",
        "1/48",
        "1/35",
        "1/32",
        "1/24",
        "1/20",
        "1/12",
        "28mm",
        "32mm"
    ];

    private static readonly string[] ManufacturerNames =
    [
        "Bandai",
        "Kotobukiya",
        "Tamiya",
        "Hasegawa",
        "Meng",
        "Takom",
        "Trumpeter",
        "MiniArt",
        "Zvezda",
        "Games Workshop",
        "Vallejo",
        "AMMO by Mig",
        "AK Interactive",
        "Other"
    ];

    private static readonly string[] KitKindNames =
    [
        "Sci-Fi",
        "Mecha",
        "Gundam / Gunpla",
        "Plane",
        "AFV",
        "Ship",
        "Car",
        "Motorcycle",
        "Figure",
        "Miniature",
        "Diorama",
        "Accessories",
        "Other"
    ];

    private static readonly string[] ToolCategoryNames =
    [
        "Airbrushes",
        "Compressors",
        "Cutting Tools",
        "Sanding and Polishing",
        "Drilling",
        "Files",
        "Tweezers and Gripping Tools",
        "Painting Accessories",
        "Assembly Tools",
        "Lighting and Magnification",
        "Spray Booths and Extraction",
        "Measuring Tools",
        "Electrical Tools",
        "Safety Equipment",
        "Storage and Organization",
        "Other"
    ];

    private static readonly string[] ConsumableCategoryNames =
    [
        "Blades",
        "Sandpaper and Sanding Media",
        "Masking Materials",
        "Adhesives",
        "Putty and Fillers",
        "Airbrush Cleaning",
        "Painting Supplies",
        "Polishing Materials",
        "Cotton Swabs and Applicators",
        "Pipettes and Mixing Supplies",
        "Gloves and Safety Supplies",
        "Filters",
        "Replacement Parts",
        "Other"
    ];

    public StashAndBenchDatabaseInitializer(
        IDbContextFactory<StashAndBenchDbContext> dbContextFactory,
        TimeProvider timeProvider)
    {
        _dbContextFactory = dbContextFactory;
        _timeProvider = timeProvider;
    }

    public void Initialize()
    {
        using var dbContext = _dbContextFactory.CreateDbContext();

        BootstrapMigrationHistoryForExistingDatabase(dbContext);
        dbContext.Database.Migrate();
        NormalizeStoredDateColumns(dbContext, _timeProvider.GetUtcNow());

        SeedLookups(dbContext);

        if (dbContext.ChangeTracker.HasChanges())
        {
            dbContext.SaveChanges();
        }
    }

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        BootstrapMigrationHistoryForExistingDatabase(dbContext);
        await dbContext.Database.MigrateAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        NormalizeStoredDateColumns(dbContext, _timeProvider.GetUtcNow());
        SeedLookups(dbContext);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static void BootstrapMigrationHistoryForExistingDatabase(StashAndBenchDbContext dbContext)
    {
        var connection = dbContext.Database.GetDbConnection();

        if (connection.State != ConnectionState.Open)
        {
            connection.Open();
        }

        if (!HasExpectedApplicationTables(connection))
        {
            return;
        }

        var appliedMigrations = GetAppliedMigrationIds(connection);
        EnsureMigrationHistoryTable(connection);

        var modelKitColumns = GetModelKitColumns(connection);
        if (!appliedMigrations.Contains(InitialCreateMigrationId))
        {
            InsertMigrationHistory(connection, InitialCreateMigrationId);
        }

        if (!appliedMigrations.Contains(MakeKitLookupsOptionalMigrationId)
            && LookupForeignKeyColumnsAreOptional(connection))
        {
            InsertMigrationHistory(connection, MakeKitLookupsOptionalMigrationId);
        }

        if (!appliedMigrations.Contains(AlignLocalCurrencyColumnsMigrationId)
            && modelKitColumns.Contains("CostLocal")
            && modelKitColumns.Contains("LocalCurrencyCode"))
        {
            InsertMigrationHistory(connection, AlignLocalCurrencyColumnsMigrationId);
        }
    }

    private static ISet<string> GetAppliedMigrationIds(System.Data.Common.DbConnection connection)
    {
        if (!TableExists(connection, "__EFMigrationsHistory"))
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"MigrationId\" FROM \"__EFMigrationsHistory\";";

        using var reader = command.ExecuteReader();
        var migrationIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        while (reader.Read())
        {
            migrationIds.Add(reader.GetString(0));
        }

        return migrationIds;
    }

    private static void NormalizeStoredDateColumns(
        StashAndBenchDbContext dbContext,
        DateTimeOffset fallbackTimestamp)
    {
        var connection = dbContext.Database.GetDbConnection();

        if (connection.State != ConnectionState.Open)
        {
            connection.Open();
        }

        NormalizeStoredModelKitDateColumns(connection, fallbackTimestamp);

        foreach (var lookupTableName in new[] { "Manufacturers", "Scales", "Sellers", "KitKinds" })
        {
            NormalizeStoredRequiredDateTimeOffsetColumn(
                connection,
                lookupTableName,
                "CreatedAt",
                fallbackTimestamp);
            NormalizeStoredRequiredDateTimeOffsetColumn(
                connection,
                lookupTableName,
                "UpdatedAt",
                fallbackTimestamp);
        }
    }

    private static void NormalizeStoredModelKitDateColumns(
        System.Data.Common.DbConnection connection,
        DateTimeOffset fallbackTimestamp)
    {
        if (!TableExists(connection, "ModelKits"))
        {
            return;
        }

        var modelKitColumns = GetModelKitColumns(connection);

        if (modelKitColumns.Contains("BoughtDate"))
        {
            NormalizeStoredBoughtDateColumn(connection);
        }

        if (modelKitColumns.Contains("ExchangeRateUpdatedAt"))
        {
            NormalizeStoredNullableDateTimeOffsetColumn(connection, "ModelKits", "ExchangeRateUpdatedAt");
        }

        if (modelKitColumns.Contains("CreatedAt"))
        {
            NormalizeStoredRequiredDateTimeOffsetColumn(
                connection,
                "ModelKits",
                "CreatedAt",
                fallbackTimestamp);
        }

        if (modelKitColumns.Contains("UpdatedAt"))
        {
            NormalizeStoredRequiredDateTimeOffsetColumn(
                connection,
                "ModelKits",
                "UpdatedAt",
                fallbackTimestamp);
        }
    }

    private static void NormalizeStoredBoughtDateColumn(System.Data.Common.DbConnection connection)
    {
        var invalidIds = new List<int>();

        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT "Id", "BoughtDate"
                FROM "ModelKits"
                WHERE "BoughtDate" IS NOT NULL;
                """;

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var boughtDate = ReadNullableString(reader, 1);
                if (!StashAndBenchDbContext.ParseStoredDateOnly(boughtDate).HasValue)
                {
                    invalidIds.Add(reader.GetInt32(0));
                }
            }
        }

        foreach (var id in invalidIds)
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE "ModelKits"
                SET "BoughtDate" = NULL
                WHERE "Id" = @id;
                """;

            var idParameter = command.CreateParameter();
            idParameter.ParameterName = "@id";
            idParameter.Value = id;
            command.Parameters.Add(idParameter);

            command.ExecuteNonQuery();
        }
    }

    private static void NormalizeStoredNullableDateTimeOffsetColumn(
        System.Data.Common.DbConnection connection,
        string tableName,
        string columnName)
    {
        if (!TableExists(connection, tableName)
            || !GetTableColumns(connection, tableName).Contains(columnName))
        {
            return;
        }

        var updates = new List<(int Id, string? Value)>();

        using (var command = connection.CreateCommand())
        {
            command.CommandText = $"""
                SELECT "Id", {QuoteIdentifier(columnName)}
                FROM {QuoteIdentifier(tableName)}
                WHERE {QuoteIdentifier(columnName)} IS NOT NULL;
                """;

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var storedValue = ReadNullableString(reader, 1);
                var parsed = StashAndBenchDbContext.ParseStoredDateTimeOffset(storedValue);
                var normalizedValue = parsed.HasValue
                    ? StashAndBenchDbContext.FormatStoredDateTimeOffset(parsed.Value)
                    : null;

                if (!string.Equals(storedValue, normalizedValue, StringComparison.Ordinal))
                {
                    updates.Add((reader.GetInt32(0), normalizedValue));
                }
            }
        }

        foreach (var update in updates)
        {
            UpdateColumnValue(connection, tableName, columnName, update.Id, update.Value);
        }
    }

    private static void NormalizeStoredRequiredDateTimeOffsetColumn(
        System.Data.Common.DbConnection connection,
        string tableName,
        string columnName,
        DateTimeOffset fallbackTimestamp)
    {
        if (!TableExists(connection, tableName)
            || !GetTableColumns(connection, tableName).Contains(columnName))
        {
            return;
        }

        var fallbackTimestampText =
            StashAndBenchDbContext.FormatStoredDateTimeOffset(fallbackTimestamp);
        var updates = new List<(int Id, string Value)>();

        using (var command = connection.CreateCommand())
        {
            command.CommandText = $"""
                SELECT "Id", {QuoteIdentifier(columnName)}
                FROM {QuoteIdentifier(tableName)};
                """;

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var storedValue = ReadNullableString(reader, 1);
                var parsed = StashAndBenchDbContext.ParseStoredDateTimeOffset(storedValue);
                var normalizedValue = parsed.HasValue
                    ? StashAndBenchDbContext.FormatStoredDateTimeOffset(parsed.Value)
                    : fallbackTimestampText;

                if (!string.Equals(storedValue, normalizedValue, StringComparison.Ordinal))
                {
                    updates.Add((reader.GetInt32(0), normalizedValue));
                }
            }
        }

        foreach (var update in updates)
        {
            UpdateColumnValue(connection, tableName, columnName, update.Id, update.Value);
        }
    }

    private static void UpdateColumnValue(
        System.Data.Common.DbConnection connection,
        string tableName,
        string columnName,
        int id,
        string? value)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            UPDATE {QuoteIdentifier(tableName)}
            SET {QuoteIdentifier(columnName)} = @value
            WHERE "Id" = @id;
            """;

        var valueParameter = command.CreateParameter();
        valueParameter.ParameterName = "@value";
        valueParameter.Value = value is null ? DBNull.Value : value;
        command.Parameters.Add(valueParameter);

        var idParameter = command.CreateParameter();
        idParameter.ParameterName = "@id";
        idParameter.Value = id;
        command.Parameters.Add(idParameter);

        command.ExecuteNonQuery();
    }

    private static string? ReadNullableString(System.Data.Common.DbDataReader reader, int ordinal)
    {
        return reader.IsDBNull(ordinal)
            ? null
            : Convert.ToString(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
    }

    private static string QuoteIdentifier(string identifier)
    {
        return $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    private static bool HasExpectedApplicationTables(System.Data.Common.DbConnection connection)
    {
        return TableExists(connection, "ModelKits")
            && TableExists(connection, "Manufacturers")
            && TableExists(connection, "Scales")
            && TableExists(connection, "Sellers")
            && TableExists(connection, "KitKinds");
    }

    private static bool TableExists(
        System.Data.Common.DbConnection connection,
        string tableName)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @tableName;";

        var parameter = command.CreateParameter();
        parameter.ParameterName = "@tableName";
        parameter.Value = tableName;
        command.Parameters.Add(parameter);

        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
    }

    private static void EnsureMigrationHistoryTable(System.Data.Common.DbConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
                "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
                "ProductVersion" TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();
    }

    private static void InsertMigrationHistory(
        System.Data.Common.DbConnection connection,
        string migrationId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT OR IGNORE INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
            VALUES (@migrationId, @productVersion);
            """;

        var migrationParameter = command.CreateParameter();
        migrationParameter.ParameterName = "@migrationId";
        migrationParameter.Value = migrationId;
        command.Parameters.Add(migrationParameter);

        var versionParameter = command.CreateParameter();
        versionParameter.ParameterName = "@productVersion";
        versionParameter.Value = ProductVersion;
        command.Parameters.Add(versionParameter);

        command.ExecuteNonQuery();
    }

    private static bool LookupForeignKeyColumnsAreOptional(System.Data.Common.DbConnection connection)
    {
        var columns = GetModelKitColumnNullability(connection);

        return columns.TryGetValue("ManufacturerId", out var manufacturerAllowsNull)
            && manufacturerAllowsNull
            && columns.TryGetValue("ScaleId", out var scaleAllowsNull)
            && scaleAllowsNull
            && columns.TryGetValue("KitKindId", out var kitKindAllowsNull)
            && kitKindAllowsNull;
    }

    private static ISet<string> GetModelKitColumns(System.Data.Common.DbConnection connection)
    {
        return GetTableColumns(connection, "ModelKits");
    }

    private static ISet<string> GetTableColumns(
        System.Data.Common.DbConnection connection,
        string tableName)
    {
        return GetTableColumnNullability(connection, tableName).Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static Dictionary<string, bool> GetModelKitColumnNullability(System.Data.Common.DbConnection connection)
    {
        return GetTableColumnNullability(connection, "ModelKits");
    }

    private static Dictionary<string, bool> GetTableColumnNullability(
        System.Data.Common.DbConnection connection,
        string tableName)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info({QuoteIdentifier(tableName)});";

        using var reader = command.ExecuteReader();
        var columns = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        while (reader.Read())
        {
            var name = reader.GetString(1);
            var notNull = reader.GetInt32(3) == 1;
            columns[name] = !notNull;
        }

        return columns;
    }

    private static void SeedLookups(StashAndBenchDbContext dbContext)
    {
        AddMissingLookups(dbContext.Scales, ScaleNames, ModelScaleParser.AlternateName);
        AddMissingLookups(dbContext.Manufacturers, ManufacturerNames);
        AddMissingLookups(dbContext.KitKinds, KitKindNames);
        AddMissingWorkshopCategories(dbContext.ToolCategories, ToolCategoryNames);
        AddMissingWorkshopCategories(
            dbContext.ConsumableCategories,
            ConsumableCategoryNames);
    }

    private static void AddMissingLookups<TLookup>(DbSet<TLookup> lookups, IEnumerable<string> names,
        Func<string, string?>? alternateName = null)
        where TLookup : LookupEntity, new()
    {
        var existingNames = lookups
            .AsNoTracking()
            .Select(lookup => lookup.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var name in names)
        {
            if (alternateName?.Invoke(name) is { } alternate && existingNames.Contains(alternate)) continue;
            if (existingNames.Add(name))
            {
                lookups.Add(new TLookup
                {
                    Name = name
                });
            }
        }
    }

    private static void AddMissingWorkshopCategories<TCategory>(
        DbSet<TCategory> categories,
        IReadOnlyList<string> names)
        where TCategory : WorkshopLookupEntity, new()
    {
        var existingNames = categories
            .AsNoTracking()
            .Select(category => category.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < names.Count; index++)
        {
            var name = names[index];
            if (existingNames.Add(name))
            {
                categories.Add(new TCategory
                {
                    Name = name,
                    SortOrder = index
                });
            }
        }
    }
}
