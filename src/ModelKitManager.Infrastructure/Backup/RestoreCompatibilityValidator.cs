using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Infrastructure.Backup;

internal sealed class RestoreCompatibilityValidator
{
    private readonly TimeProvider _timeProvider;

    public RestoreCompatibilityValidator(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public async Task ValidateAndUpgradeAsync(string stagedPath, CancellationToken cancellationToken)
    {
        var factory = new StagedContextFactory(stagedPath, _timeProvider);
        await using (var context = factory.CreateDbContext())
        {
            await context.Database.OpenConnectionAsync(cancellationToken);
            await using var tables = context.Database.GetDbConnection().CreateCommand();
            tables.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('ModelKits', 'Manufacturers', 'Scales', 'Sellers', 'KitKinds');";
            if (Convert.ToInt32(await tables.ExecuteScalarAsync(cancellationToken)) != 5)
                throw new InvalidDataException("The backup is not a Model Kit Manager catalog.");
            var known = context.Database.GetMigrations().ToArray();
            var applied = (await context.Database.GetAppliedMigrationsAsync(cancellationToken)).ToArray();
            if (!known.Take(applied.Length).SequenceEqual(applied, StringComparer.Ordinal))
                throw new InvalidDataException("The backup has an unsupported migration history.");
        }

        // Exercise exactly the startup upgrade path, but never against the source or live catalog.
        await new ModelKitManagerDatabaseInitializer(factory, _timeProvider).InitializeAsync(cancellationToken);

        await using var upgraded = factory.CreateDbContext();
        await upgraded.Database.OpenConnectionAsync(cancellationToken);
        var connection = upgraded.Database.GetDbConnection();
        foreach (var table in upgraded.Model.GetRelationalModel().Tables)
        {
            var columns = new Dictionary<string, (string Type, bool NotNull, int KeyOrder, bool HasDefault)>(StringComparer.Ordinal);
            await using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA table_info({Quote(table.Name)});";
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                    columns.Add(reader.GetString(1), (reader.GetString(2), reader.GetInt32(3) != 0, reader.GetInt32(5), !reader.IsDBNull(4)));
            }

            foreach (var column in table.Columns)
            {
                if (!columns.TryGetValue(column.Name, out var stored)
                    || !StringComparer.OrdinalIgnoreCase.Equals(stored.Type, column.StoreType)
                    || column.IsNullable == stored.NotNull)
                    throw new InvalidDataException($"The backup has an incompatible {table.Name}.{column.Name} column.");
            }

            var expectedColumns = table.Columns.Select(column => column.Name).ToHashSet(StringComparer.Ordinal);
            if (columns.Any(column => !expectedColumns.Contains(column.Key) && column.Value.NotNull && !column.Value.HasDefault))
                throw new InvalidDataException($"The backup requires unsupported columns in {table.Name}.");
            var primaryKey = columns.Where(column => column.Value.KeyOrder > 0)
                .OrderBy(column => column.Value.KeyOrder).Select(column => column.Key);
            if (!primaryKey.SequenceEqual(table.PrimaryKey!.Columns.Select(column => column.Name), StringComparer.Ordinal))
                throw new InvalidDataException($"The backup has an incompatible primary key in {table.Name}.");

            var foreignKeys = new Dictionary<int, List<(int Order, string Table, string From, string To, string Delete)>>();
            command.CommandText = $"PRAGMA foreign_key_list({Quote(table.Name)});";
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    var id = reader.GetInt32(0);
                    if (!foreignKeys.TryGetValue(id, out var parts)) foreignKeys.Add(id, parts = []);
                    parts.Add((reader.GetInt32(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(6)));
                }
            }
            var actualKeys = foreignKeys.Values.Select(parts =>
                string.Join("|", parts.OrderBy(part => part.Order).Select(part => $"{part.Table}:{part.From}:{part.To}:{part.Delete.Replace(" ", "", StringComparison.Ordinal)}")))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var expectedKeys = table.ForeignKeyConstraints.Select(key =>
                string.Join("|", key.Columns.Select((column, index) => $"{key.PrincipalTable.Name}:{column.Name}:{key.PrincipalColumns[index].Name}:{key.OnDeleteAction}")))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!actualKeys.SetEquals(expectedKeys))
                throw new InvalidDataException($"The backup has incompatible relationships in {table.Name}.");
        }

        await using var integrity = connection.CreateCommand();
        integrity.CommandText = "PRAGMA integrity_check;";
        if (!Equals(await integrity.ExecuteScalarAsync(cancellationToken), "ok"))
            throw new InvalidDataException("The upgraded backup failed its integrity check.");
        integrity.CommandText = "PRAGMA foreign_key_check;";
        await using var violations = await integrity.ExecuteReaderAsync(cancellationToken);
        if (await violations.ReadAsync(cancellationToken))
            throw new InvalidDataException("The backup contains invalid relationships.");
    }

    private static string Quote(string value) => $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private sealed class StagedContextFactory
        : IDbContextFactory<ModelKitManagerDbContext>
    {
        private readonly string _path;
        private readonly TimeProvider _timeProvider;

        public StagedContextFactory(
            string path,
            TimeProvider timeProvider)
        {
            _path = path;
            _timeProvider = timeProvider;
        }

        public ModelKitManagerDbContext CreateDbContext() => new(
            new DbContextOptionsBuilder<ModelKitManagerDbContext>().UseSqlite(
                new SqliteConnectionStringBuilder { DataSource = _path, Pooling = false }.ToString()).Options,
            _timeProvider);
    }
}
