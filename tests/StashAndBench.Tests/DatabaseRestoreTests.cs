using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Application;
using StashAndBench.Application.Backup;
using StashAndBench.Application.Currencies;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.ModelKits;
using StashAndBench.Application.Persistence;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Enums;
using StashAndBench.Infrastructure;
using StashAndBench.Infrastructure.Persistence;

namespace StashAndBench.Tests;

public sealed class DatabaseRestoreTests
{
    [Fact]
    public async Task ScaleMerge_RestoringBackupDoesNotRecreateUnusedDefaultSpelling()
    {
        using var catalog = new TemporaryCatalog();
        var lookups = catalog.Services.GetRequiredService<ILookupManagementService>();
        var source = (await lookups.ListAsync(LookupType.Scale)).Single(scale => scale.Name == "1/24");
        var target = (await lookups.CreateAsync(LookupType.Scale, "1:24")).Lookup!;
        await using (var db = catalog.Factory.CreateDbContext())
        {
            db.ModelKits.Single().ScaleId = target.Id;
            await db.SaveChangesAsync();
        }
        var preview = Assert.IsType<ScaleMergePreview>(await lookups.PreviewScaleMergeAsync(source, target));
        Assert.Equal(0, preview.KitCount);
        Assert.True(await lookups.TryMergeScalesAsync(preview));
        var backup = await catalog.Services.GetRequiredService<IDatabaseBackupService>().BackupAsync(default);
        Assert.True(backup.Succeeded);
        await lookups.CreateAsync(LookupType.Scale, source.Name);
        var result = await catalog.Restore.RestoreAsync(backup.BackupPath!, default);
        Assert.True(result.Success, result.ErrorMessage);
        await using var restarted = catalog.Open();
        var scales = await restarted.GetRequiredService<ILookupManagementService>().ListAsync(LookupType.Scale);
        Assert.DoesNotContain(scales, scale => scale.Name == source.Name);
        Assert.Contains(scales, scale => scale.Id == target.Id && scale.Name == target.Name);
    }

    [Fact]
    public async Task BackupUsesLocalClockAndCollisionSuffixAndPreservesPersistedCatalog()
    {
        using var catalog = new TemporaryCatalog();
        var clock = Assert.IsType<TestTimeProvider>(catalog.Services.GetRequiredService<TimeProvider>());
        var backups = catalog.Services.GetRequiredService<IDatabaseBackupService>();
        var first = await backups.BackupAsync(default);
        var second = await backups.BackupAsync(default);
        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.Equal("stash-and-bench-backup-20261024-120000.db", Path.GetFileName(first.BackupPath));
        Assert.Equal("stash-and-bench-backup-20261024-120000-1.db", Path.GetFileName(second.BackupPath));
        Assert.Equal("Current kit", await ReadKitNameAsync(first.BackupPath!));
        Assert.Equal("Current kit", await ReadKitNameAsync(second.BackupPath!));
        clock.Advance(TimeSpan.FromSeconds(1));
        var third = await backups.BackupAsync(default);
        Assert.True(third.Succeeded);
        Assert.Equal("stash-and-bench-backup-20261024-120001.db", Path.GetFileName(third.BackupPath));
        Assert.Equal("Current kit", await ReadKitNameAsync(catalog.DatabasePath));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("20260603070215_AlignLocalCurrencyColumns")]
    [InlineData("20260728223703_AddWorkshopFoundation")]
    [InlineData("legacy-no-history")]
    public async Task Restore_CurrentAndOlderCatalogs_UpgradesOnlyStageAndRequiresRestart(string? migration)
    {
        using var catalog = new TemporaryCatalog();
        var source = await catalog.CreateSourceAsync(migration, "model-kits-backup-20261024-120000.db");
        var sourceHash = Hash(source);
        var result = await catalog.Restore.RestoreAsync(source, CancellationToken.None);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(result.RestartRequired);
        Assert.False(result.CurrentDatabaseUnchanged);
        Assert.True(catalog.State.RestartRequired);
        Assert.False(catalog.State.IsRestoring);
        Assert.Equal(sourceHash, Hash(source));
        Assert.Equal(result.SafetyBackupPath, catalog.State.SafetyBackupPath);
        Assert.Matches(@"^stash-and-bench-before-restore-20261024-120000-[0-9a-f]{32}\.db$",
            Path.GetFileName(result.SafetyBackupPath!));
        Assert.True(File.Exists(result.SafetyBackupPath));
        Assert.Equal("Current kit", await ReadKitNameAsync(result.SafetyBackupPath!));
        Assert.Throws<InvalidOperationException>(() => catalog.Factory.CreateDbContext());
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.Factory.CreateDbContextAsync());
        using (var scope = catalog.Services.CreateScope())
            Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<StashAndBenchDbContext>());
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.Restore.RestoreAsync(source, CancellationToken.None));
        AssertNoStagingFiles(catalog);

        await using var restarted = catalog.Open();
        Assert.False(restarted.GetRequiredService<IDatabaseOperationState>().RestartRequired);
        await using var restored = restarted.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        Assert.Equal("Restored kit", (await restored.ModelKits.SingleAsync()).Name);
        Assert.Empty(await restored.Database.GetPendingMigrationsAsync());
        Assert.Empty(await restored.ConsumablePhotos.ToListAsync());
        Assert.True(await restored.ToolCategories.AnyAsync());
    }

    [Theory]
    [InlineData("unrelated")]
    [InlineData("table-names-only")]
    [InlineData("missing-column")]
    [InlineData("missing-photo-table")]
    [InlineData("future-migration")]
    [InlineData("broken-history")]
    [InlineData("invalid-relationship")]
    public async Task Restore_IncompatibleCatalog_DoesNotTouchLiveDatabaseOrSource(string kind)
    {
        using var catalog = new TemporaryCatalog();
        var source = await catalog.CreateSourceAsync();
        await using (var connection = OpenConnection(source))
        {
            await connection.OpenAsync();
            await ExecuteAsync(connection, "PRAGMA foreign_keys=OFF;");
            await ExecuteAsync(connection, kind switch
            {
                "unrelated" => "DROP TABLE ModelKits;",
                "table-names-only" => "DROP TABLE ModelKits; CREATE TABLE ModelKits (Id INTEGER PRIMARY KEY); DELETE FROM __EFMigrationsHistory;",
                "missing-column" => "ALTER TABLE ModelKits RENAME COLUMN Name TO UnsupportedName;",
                "missing-photo-table" => "DROP TABLE ConsumablePhotos;",
                "future-migration" => "INSERT INTO __EFMigrationsHistory VALUES ('20990101000000_FutureSchema','99.0.0');",
                "broken-history" => "DELETE FROM __EFMigrationsHistory WHERE MigrationId='20260602202150_MakeKitLookupsOptional';",
                _ => "UPDATE ModelKits SET ManufacturerId=999999;"
            });
        }
        var sourceHash = Hash(source);
        var result = await catalog.Restore.RestoreAsync(source, CancellationToken.None);

        Assert.False(result.Success);
        Assert.True(result.CurrentDatabaseUnchanged);
        Assert.False(result.RestartRequired);
        Assert.Contains("not compatible", result.ErrorMessage);
        Assert.Null(result.SafetyBackupPath);
        Assert.Equal(sourceHash, Hash(source));
        AssertAvailable(catalog);
        await AssertCurrentKitAsync(catalog);
        AssertNoStagingFiles(catalog);
    }

    [Fact]
    public async Task Restore_WaitsForContexts_RejectsConcurrentOperationsAndCancelsWaiting()
    {
        using var catalog = new TemporaryCatalog();
        var source = await catalog.CreateSourceAsync();
        await using var held = catalog.Factory.CreateDbContext();
        await held.Database.OpenConnectionAsync();
        using var cancellation = new CancellationTokenSource();
        var started = RestoringSignal(catalog.State);
        var restore = catalog.Restore.RestoreAsync(source, cancellation.Token);
        await started.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.False(restore.IsCompleted);
        Assert.Throws<InvalidOperationException>(() => catalog.Factory.CreateDbContext());
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.Restore.RestoreAsync(source, CancellationToken.None));
        var backup = await catalog.Services.GetRequiredService<IDatabaseBackupService>().BackupAsync(CancellationToken.None);
        Assert.False(backup.Succeeded);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => restore);
        AssertAvailable(catalog);
        Assert.Equal("Current kit", (await held.ModelKits.SingleAsync()).Name);
        AssertNoStagingFiles(catalog);
    }

    [Fact]
    public async Task Restore_DrainsExistingContextBeforeReplacement()
    {
        using var catalog = new TemporaryCatalog();
        var source = await catalog.CreateSourceAsync();
        var held = catalog.Factory.CreateDbContext();
        held.ModelKits.Single().Name = "Saved before restore";
        var started = RestoringSignal(catalog.State);
        var restore = catalog.Restore.RestoreAsync(source, CancellationToken.None);
        await started.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(restore.IsCompleted);
        await held.SaveChangesAsync();
        await held.DisposeAsync();
        var result = await restore;
        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal("Saved before restore", await ReadKitNameAsync(result.SafetyBackupPath!));
    }

    [Fact]
    public async Task Restore_CanceledBeforeStarting_DoesNotCreateSafetyBackup()
    {
        using var catalog = new TemporaryCatalog();
        var source = await catalog.CreateSourceAsync();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => catalog.Restore.RestoreAsync(source, cancellation.Token));
        AssertAvailable(catalog);
        await AssertCurrentKitAsync(catalog);
        Assert.Empty(Directory.EnumerateFiles(catalog.BackupPath));
    }

    [Fact]
    public async Task Restore_CanceledAfterSafetyBackup_PreservesBackupAndCurrentDatabase()
    {
        using var catalog = new TemporaryCatalog();
        var source = await catalog.CreateSourceAsync();
        using var cancellation = new CancellationTokenSource();
        catalog.State.Changed += (_, _) =>
        {
            if (catalog.State.SafetyBackupPath is not null) cancellation.Cancel();
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => catalog.Restore.RestoreAsync(source, cancellation.Token));
        AssertAvailable(catalog);
        Assert.True(File.Exists(catalog.State.SafetyBackupPath));
        Assert.Equal("Current kit", await ReadKitNameAsync(catalog.State.SafetyBackupPath!));
        await AssertCurrentKitAsync(catalog);
        AssertNoStagingFiles(catalog);
    }

    [Fact]
    public async Task Restore_ExternalWriterLock_FailsWithoutReplacingDatabase()
    {
        using var catalog = new TemporaryCatalog();
        var source = await catalog.CreateSourceAsync();
        await using (var connection = OpenConnection(catalog.DatabasePath))
        {
            await connection.OpenAsync();
            await ExecuteAsync(connection, "BEGIN IMMEDIATE; UPDATE ModelKits SET Name='Uncommitted';");
            var result = await catalog.Restore.RestoreAsync(source, CancellationToken.None);
            Assert.False(result.Success);
            Assert.True(result.CurrentDatabaseUnchanged);
            Assert.Contains("checkpointing", result.ErrorMessage);
            Assert.True(File.Exists(result.SafetyBackupPath));
            Assert.Equal("Current kit", await ReadKitNameAsync(result.SafetyBackupPath!));
            await ExecuteAsync(connection, "ROLLBACK;");
        }
        AssertAvailable(catalog);
        await AssertCurrentKitAsync(catalog);
        AssertNoStagingFiles(catalog);
    }

    [Fact]
    public async Task Restore_BusyCheckpoint_PreservesWalAndSafetyBackup()
    {
        using var catalog = new TemporaryCatalog();
        var source = await catalog.CreateSourceAsync();
        await using (var readerConnection = OpenConnection(catalog.DatabasePath))
        {
            await readerConnection.OpenAsync();
            await ExecuteAsync(readerConnection, "PRAGMA journal_mode=WAL; BEGIN; SELECT * FROM ModelKits;");
            await using (var writer = catalog.Factory.CreateDbContext())
            {
                writer.ModelKits.Single().Name = "Committed WAL kit";
                await writer.SaveChangesAsync();
            }
            var result = await catalog.Restore.RestoreAsync(source, CancellationToken.None);
            Assert.False(result.Success);
            Assert.True(result.CurrentDatabaseUnchanged);
            Assert.Contains("checkpointing", result.ErrorMessage);
            Assert.True(new FileInfo(catalog.DatabasePath + "-wal").Length > 0);
            Assert.True(File.Exists(result.SafetyBackupPath));
            Assert.Equal("Committed WAL kit", await ReadKitNameAsync(result.SafetyBackupPath!));
            await ExecuteAsync(readerConnection, "ROLLBACK;");
        }
        AssertAvailable(catalog);
        await using var current = catalog.Factory.CreateDbContext();
        Assert.Equal("Committed WAL kit", (await current.ModelKits.SingleAsync()).Name);
    }

    [Fact]
    public async Task Restore_FileReplacementDenied_ReportsUnchangedAndRetainsSafetyBackup()
    {
        using var catalog = new TemporaryCatalog();
        var source = await catalog.CreateSourceAsync();
        FileStream? fileLock = null;
        // Allow reads/writes, but deny the deletion access needed for File.Replace.
        catalog.State.Changed += (_, _) =>
        {
            if (catalog.State.SafetyBackupPath is not null && catalog.State.IsRestoring && fileLock is null)
                fileLock = File.Open(catalog.DatabasePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        };
        DatabaseRestoreResult result;
        try { result = await catalog.Restore.RestoreAsync(source, CancellationToken.None); }
        finally { fileLock?.Dispose(); }
        Assert.False(result.Success);
        Assert.True(result.CurrentDatabaseUnchanged);
        Assert.False(result.RestartRequired);
        Assert.Contains("replacing the active database", result.ErrorMessage);
        Assert.True(File.Exists(result.SafetyBackupPath));
        Assert.Equal("Current kit", await ReadKitNameAsync(result.SafetyBackupPath!));
        AssertAvailable(catalog);
        await AssertCurrentKitAsync(catalog);
    }

    [Fact]
    public async Task Restore_CachedEditorAndStores_CannotWriteAfterReplacement()
    {
        using var catalog = new TemporaryCatalog();
        var dialogs = new RecordingDialogs();
        var editor = new KitEditViewModel(
            catalog.Services.GetRequiredService<IModelKitService>(),
            catalog.Services.GetRequiredService<IKitLookupService>(), dialogs,
            catalog.Services.GetRequiredService<ICurrencyConversionService>(),
            catalog.Services.GetRequiredService<CurrencyOptions>(), new StubLocalCurrencySettingsService());
        await editor.LoadForEditAsync(1);
        editor.OriginalCostAmountText = "10";
        editor.SelectedOriginalCostCurrency = editor.Currencies.First();
        editor.Name = "Stale edit";
        var source = await catalog.CreateSourceAsync();
        Assert.True((await catalog.Restore.RestoreAsync(source, CancellationToken.None)).Success);
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Failed to save kit", editor.StatusText);
        Assert.Single(dialogs.Errors);
        var store = catalog.Services.GetRequiredService<IModelKitStore>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.AddAsync(new ModelKit { Name = "Stale create" }));
        var lookups = catalog.Services.GetRequiredService<ILookupStore<Manufacturer>>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => lookups.AddAsync(new Manufacturer { Name = "Stale lookup" }));
        await using var restarted = catalog.Open();
        await using var context = restarted.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        Assert.Equal("Restored kit", (await context.ModelKits.SingleAsync()).Name);
    }

    [Fact]
    public async Task Restore_LateCancellation_ReturnsCommittedSuccess()
    {
        using var catalog = new TemporaryCatalog();
        var source = await catalog.CreateSourceAsync();
        using var cancellation = new CancellationTokenSource();
        catalog.State.Changed += (_, _) => { if (catalog.State.RestartRequired) cancellation.Cancel(); };
        var result = await catalog.Restore.RestoreAsync(source, cancellation.Token);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(result.RestartRequired);
        Assert.True(File.Exists(result.SafetyBackupPath));
    }

    [Fact]
    public async Task Restore_SourceWithCommittedWal_StagesConsistentSnapshot()
    {
        using var catalog = new TemporaryCatalog();
        var source = await catalog.CreateSourceAsync();
        await using var connection = OpenConnection(source);
        await connection.OpenAsync();
        await ExecuteAsync(connection, "PRAGMA journal_mode=WAL; UPDATE ModelKits SET Name='Kit from source WAL';");
        Assert.True(new FileInfo(source + "-wal").Length > 0);
        var result = await catalog.Restore.RestoreAsync(source, CancellationToken.None);
        Assert.True(result.Success, result.ErrorMessage);
        await using var restarted = catalog.Open();
        await using var restored = restarted.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        Assert.Equal("Kit from source WAL", (await restored.ModelKits.SingleAsync()).Name);
    }

    [Fact]
    public async Task Restore_SafetyBackupDestinationUnavailable_LeavesCurrentDatabaseUnchanged()
    {
        using var catalog = new TemporaryCatalog();
        var source = await catalog.CreateSourceAsync();
        catalog.Services.GetRequiredService<DatabaseBackupOptions>().FallbackBackupFolder = source;
        var result = await catalog.Restore.RestoreAsync(source, CancellationToken.None);
        Assert.False(result.Success);
        Assert.Contains("creating the safety backup", result.ErrorMessage);
        Assert.True(result.CurrentDatabaseUnchanged);
        Assert.Null(result.SafetyBackupPath);
        AssertAvailable(catalog);
        await AssertCurrentKitAsync(catalog);
        AssertNoStagingFiles(catalog);
    }

    [Fact]
    public async Task Restore_ObserverThrows_CannotUndoRestartStateOrChangeSuccess()
    {
        using var catalog = new TemporaryCatalog();
        var source = await catalog.CreateSourceAsync();
        catalog.State.Changed += (_, _) => throw new InvalidOperationException("Observer error");
        var result = await catalog.Restore.RestoreAsync(source, CancellationToken.None);
        Assert.True(result.Success, result.ErrorMessage);
        Assert.True(catalog.State.RestartRequired);
        Assert.False(catalog.State.IsRestoring);
        Assert.Throws<InvalidOperationException>(() => catalog.Factory.CreateDbContext());
    }

    private static Task RestoringSignal(IDatabaseOperationState state)
    {
        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        state.Changed += (_, _) => { if (state.IsRestoring) signal.TrySetResult(); };
        return signal.Task;
    }

    private static void AssertAvailable(TemporaryCatalog catalog)
    {
        Assert.False(catalog.State.IsRestoring);
        Assert.False(catalog.State.RestartRequired);
    }

    private static async Task AssertCurrentKitAsync(TemporaryCatalog catalog)
    {
        await using var context = catalog.Factory.CreateDbContext();
        Assert.Equal("Current kit", (await context.ModelKits.SingleAsync()).Name);
    }

    private static void AssertNoStagingFiles(TemporaryCatalog catalog) =>
        Assert.Empty(Directory.EnumerateFiles(catalog.RootPath, "stash-and-bench-restore-*"));

    private static byte[] Hash(string path) => SHA256.HashData(File.ReadAllBytes(path));

    private static async Task<string> ReadKitNameAsync(string path)
    {
        await using var connection = OpenConnection(path);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Name FROM ModelKits;";
        return (string)(await command.ExecuteScalarAsync())!;
    }

    private static SqliteConnection OpenConnection(string path) => new(
        new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadWrite, Pooling = false, DefaultTimeout = 1 }.ToString());

    private static async Task ExecuteAsync(SqliteConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private sealed class TemporaryCatalog : IDisposable
    {
        public string RootPath { get; } = Path.Combine(Path.GetTempPath(), "StashAndBench-RestoreTests", Guid.NewGuid().ToString("N"));
        public string DatabasePath => Path.Combine(RootPath, "active.db");
        public string BackupPath => Path.Combine(RootPath, "Backups");
        public ServiceProvider Services { get; }
        public IDbContextFactory<StashAndBenchDbContext> Factory => Services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>();
        public IDatabaseRestoreService Restore => Services.GetRequiredService<IDatabaseRestoreService>();
        public IDatabaseOperationState State => Services.GetRequiredService<IDatabaseOperationState>();

        public TemporaryCatalog()
        {
            Directory.CreateDirectory(BackupPath);
            Services = Open();
            using var context = Factory.CreateDbContext();
            context.ModelKits.Add(new ModelKit
            {
                Name = "Current kit", Status = KitStatus.Owned,
                ManufacturerId = context.Manufacturers.First().Id,
                ScaleId = context.Scales.First().Id, KitKindId = context.KitKinds.First().Id
            });
            context.SaveChanges();
        }

        public ServiceProvider Open()
        {
            var registrations = new ServiceCollection();
            registrations.AddLogging();
            registrations.AddSingleton<TimeProvider>(new TestTimeProvider(3));
            registrations.AddSingleton(new DatabaseBackupOptions { FallbackBackupFolder = BackupPath, UseOneDriveWhenAvailable = false });
            registrations.AddApplication();
            registrations.AddInfrastructure(DatabasePath);
            var services = registrations.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
            services.GetRequiredService<StashAndBenchDatabaseInitializer>().Initialize();
            return services;
        }

        public async Task<string> CreateSourceAsync(string? migration = null, string? fileName = null)
        {
            var path = Path.Combine(RootPath, fileName ?? $"source-{Guid.NewGuid():N}.db");
            var options = new DbContextOptionsBuilder<StashAndBenchDbContext>().UseSqlite(
                new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()).Options;
            await using var context = new StashAndBenchDbContext(options, new TestTimeProvider());
            var legacy = migration == "legacy-no-history";
            await context.Database.GetService<IMigrator>().MigrateAsync(legacy ? "20260603070215_AlignLocalCurrencyColumns" : migration);
            context.ModelKits.Add(new ModelKit { Name = "Restored kit", Status = KitStatus.Owned });
            await context.SaveChangesAsync();
            if (legacy) await context.Database.ExecuteSqlRawAsync("DROP TABLE __EFMigrationsHistory;");
            return path;
        }

        public void Dispose()
        {
            Services.Dispose();
            SqliteConnection.ClearAllPools();
            Directory.Delete(RootPath, recursive: true);
        }
    }

    private sealed class RecordingDialogs : IUserDialogService
    {
        public List<string> Errors { get; } = [];
        public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Cancel") => Task.FromResult(true);
        public Task ShowErrorAsync(string title, string message) { Errors.Add(message); return Task.CompletedTask; }
    }
}
