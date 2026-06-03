using Microsoft.EntityFrameworkCore;
using ModelKitManager.Domain.Entities;
using System.Data;
using System.Globalization;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class ModelKitManagerDatabaseInitializer(IDbContextFactory<ModelKitManagerDbContext> dbContextFactory)
{
    private const string InitialCreateMigrationId = "20260602175255_InitialCreate";
    private const string MakeKitLookupsOptionalMigrationId = "20260602202150_MakeKitLookupsOptional";
    private const string AlignLocalCurrencyColumnsMigrationId = "20260603070215_AlignLocalCurrencyColumns";
    private const string ProductVersion = "10.0.8";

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

    public void Initialize()
    {
        using var dbContext = dbContextFactory.CreateDbContext();

        BootstrapMigrationHistoryForExistingDatabase(dbContext);
        dbContext.Database.Migrate();

        SeedLookups(dbContext);

        if (dbContext.ChangeTracker.HasChanges())
        {
            dbContext.SaveChanges();
        }
    }

    private static void BootstrapMigrationHistoryForExistingDatabase(ModelKitManagerDbContext dbContext)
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
        return GetModelKitColumnNullability(connection).Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static Dictionary<string, bool> GetModelKitColumnNullability(System.Data.Common.DbConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA table_info(\"ModelKits\");";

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

    private static void SeedLookups(ModelKitManagerDbContext dbContext)
    {
        AddMissingLookups(dbContext.Scales, ScaleNames);
        AddMissingLookups(dbContext.Manufacturers, ManufacturerNames);
        AddMissingLookups(dbContext.KitKinds, KitKindNames);
    }

    private static void AddMissingLookups<TLookup>(DbSet<TLookup> lookups, IEnumerable<string> names)
        where TLookup : LookupEntity, new()
    {
        var existingNames = lookups
            .AsNoTracking()
            .Select(lookup => lookup.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var name in names)
        {
            if (existingNames.Add(name))
            {
                lookups.Add(new TLookup
                {
                    Name = name
                });
            }
        }
    }
}
