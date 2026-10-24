using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Desktop.ViewModels;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Tests;

public sealed class DiagnosticsTests
{
    [Fact]
    public void Logging_RotatesAcrossReopen_AndBoundsOversizedConcurrentEntries()
    {
        using var files = new Files();
        for (var run = 0; run < 2; run++)
        {
            using var diagnostics = new LocalDiagnostics(new TestTimeProvider(), files.Logs, maximumBytes: 2048, retainedFiles: 3);
            var logger = diagnostics.CreateLogger("ModelKitManager.Test");
            Parallel.For(0, 30, _ => logger.LogError(new IOException(new string('x', 10000)), new string('y', 5000)));
            logger.LogInformation("Newest operation completed.");
        }
        var logs = Directory.GetFiles(files.Logs);
        Assert.Equal(3, logs.Length);
        Assert.All(logs, path => Assert.InRange(new FileInfo(path).Length, 1, 2048));
        Assert.Contains("Newest operation completed", File.ReadAllText(Path.Combine(files.Logs, "model-kit-manager.log")));
    }

    [Fact]
    public void Logging_FallsBack_ReportsUnavailable_AndCanRecover()
    {
        using var files = new Files();
        var blocked = Path.Combine(files.Root, "blocked");
        File.WriteAllText(blocked, "keep");
        using (var diagnostics = new LocalDiagnostics(new TestTimeProvider(), blocked, files.Logs))
        {
            Assert.True(diagnostics.IsAvailable);
            Assert.Equal(files.Logs, diagnostics.LogDirectory);
            Assert.Contains(files.Logs, diagnostics.LocationMessage);
        }
        using (var diagnostics = new LocalDiagnostics(new TestTimeProvider(), blocked, blocked))
        {
            Assert.False(diagnostics.IsAvailable);
            Assert.Contains("could not be written", diagnostics.LocationMessage);
            File.Delete(blocked);
            diagnostics.CreateLogger("ModelKitManager.Test").LogWarning("Storage recovered.");
            Assert.True(diagnostics.IsAvailable);
        }
    }

    [Fact]
    public void Logging_RedactsMemoPhotoCsvAndSqlPayloads_ButKeepsExceptionChainAndCodes()
    {
        using var files = new Files();
        using var diagnostics = new LocalDiagnostics(new TestTimeProvider(), files.Logs);
        var secret = "PRIVATE_MEMO_PHOTO_OR_CSV_CONTENT";
        Exception exception;
        try { throw new InvalidOperationException(secret, new SqliteException(secret, 14)); }
        catch (Exception caught) { exception = caught; }
        exception.Data["Notes"] = secret;
        var logger = diagnostics.CreateLogger("ModelKitManager.Test");
        using (logger.BeginScope(secret)) logger.LogError(exception, "Operation failed for {Notes} {Photo}", secret, new byte[] { 1, 2, 3 });
        diagnostics.CreateLogger("Microsoft.EntityFrameworkCore.Database.Command").LogError(exception, "SELECT '{Secret}'", secret);
        var log = files.ReadLogs();
        Assert.DoesNotContain(secret, log);
        Assert.DoesNotContain("SELECT", log);
        Assert.Contains("Operation failed", log);
        Assert.Contains(nameof(InvalidOperationException), log);
        Assert.Contains(nameof(SqliteException), log);
        Assert.Contains("SQLite error=14", log);
        Assert.Contains(nameof(Logging_RedactsMemoPhotoCsvAndSqlPayloads_ButKeepsExceptionChainAndCodes), log);
    }

    [Theory]
    [InlineData("{bad json")]
    [InlineData("{\"Currency\":{\"LocalCurrency\":\"CHF\"}}")]
    [InlineData("{\"ConsumablePhotos\":{\"MaximumSourcePixelCount\":0}}")]
    public void Startup_InvalidConfiguration_DoesNotTouchExistingDatabase_AndLogsBeforeDI(string configuration)
    {
        using var files = new Files();
        File.WriteAllText(files.Paths.ConfigurationPath, configuration);
        var original = new byte[] { 1, 2, 3, 4, 5 };
        File.WriteAllBytes(files.Paths.DatabasePath, original);
        using var diagnostics = new LocalDiagnostics(new TestTimeProvider(), files.Logs);
        var shellStarted = false;
        var result = DesktopStartup.Start(diagnostics, files.Paths, _ => shellStarted = true);
        Assert.Null(result.Services);
        Assert.Equal(StartupStage.Configuration, result.Failure?.Stage);
        Assert.False(shellStarted);
        Assert.Equal(original, File.ReadAllBytes(files.Paths.DatabasePath));
        Assert.Contains("Startup configuration failed", files.ReadLogs());
        Assert.Equal(files.Logs, result.Failure!.LogLocation);
        // Failure cleanup must leave the bootstrap logger available for recovery actions.
        diagnostics.CreateLogger("ModelKitManager.Recovery").LogWarning("Recovery surface available.");
        Assert.Contains("Recovery surface available", files.ReadLogs());
    }

    [Fact]
    public void Startup_InaccessibleDatabase_DoesNotOpenShellOrRemovePath()
    {
        using var files = new Files();
        Directory.CreateDirectory(files.Paths.DatabasePath); // SQLite cannot open a directory as a database.
        File.WriteAllText(Path.Combine(files.Paths.DatabasePath, "keep.txt"), "keep");
        using var diagnostics = new LocalDiagnostics(new TestTimeProvider(), files.Logs);
        var result = DesktopStartup.Start(diagnostics, files.Paths, _ => throw new Xunit.Sdk.XunitException("Shell must not start"));
        Assert.Null(result.Services);
        Assert.Equal(StartupStage.Database, result.Failure?.Stage);
        Assert.Contains("Check access", result.Failure!.Message);
        Assert.True(File.Exists(Path.Combine(files.Paths.DatabasePath, "keep.txt")));
        Assert.Contains("SQLite error=14", files.ReadLogs());
    }

    [Fact]
    public void Startup_CorruptDatabase_IsPreservedByteForByte()
    {
        using var files = new Files();
        var original = System.Text.Encoding.UTF8.GetBytes("This is not a SQLite database. Preserve it.");
        File.WriteAllBytes(files.Paths.DatabasePath, original);
        using var diagnostics = new LocalDiagnostics(new TestTimeProvider(), files.Logs);
        var result = DesktopStartup.Start(diagnostics, files.Paths);
        Assert.Equal(StartupStage.Database, result.Failure?.Stage);
        Assert.Equal(original, File.ReadAllBytes(files.Paths.DatabasePath));
        Assert.Contains("SQLite error=26", files.ReadLogs());
    }

    [Fact]
    public void Startup_MigrationFailure_PreservesExistingRecords_AndDoesNotOpenShell()
    {
        using var files = new Files();
        using (var connection = new SqliteConnection(ModelKitManagerDatabase.CreateConnectionString(files.Paths.DatabasePath)))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            // Conflict with InitialCreate; this is a real migration failure, not a mocked initializer.
            command.CommandText = "CREATE TABLE Manufacturers (Id INTEGER PRIMARY KEY, Name TEXT); INSERT INTO Manufacturers VALUES (1, 'Keep existing data');";
            command.ExecuteNonQuery();
        }
        using var diagnostics = new LocalDiagnostics(new TestTimeProvider(), files.Logs);
        var result = DesktopStartup.Start(diagnostics, files.Paths, _ => throw new Xunit.Sdk.XunitException("Shell must not start"));
        Assert.Null(result.Services);
        Assert.Equal(StartupStage.Database, result.Failure?.Stage);
        Assert.Contains("partly completed", result.Failure!.Message);
        using var check = new SqliteConnection(ModelKitManagerDatabase.CreateConnectionString(files.Paths.DatabasePath));
        check.Open();
        using var read = check.CreateCommand();
        read.CommandText = "SELECT Name FROM Manufacturers WHERE Id=1";
        Assert.Equal("Keep existing data", read.ExecuteScalar());
        Assert.Contains("migration failed", files.ReadLogs());
        Assert.Contains(nameof(SqliteException), files.ReadLogs());
    }

    [Fact]
    public async Task Startup_Success_UsesIsolatedPaths_AndOperationFailuresAreLoggedWithStableMessages()
    {
        using var files = new Files();
        using var diagnostics = new LocalDiagnostics(new TestTimeProvider(), files.Logs);
        var shellStarted = false;
        var result = DesktopStartup.Start(diagnostics, files.Paths, _ => shellStarted = true);
        Assert.Null(result.Failure);
        Assert.True(shellStarted);
        using var services = result.Services!;
        Assert.Equal(files.Paths.DatabasePath, services.GetRequiredService<ModelKitDatabaseOptions>().DatabasePath);
        Assert.Contains("Startup completed", files.ReadLogs());

        var dialogs = new LoggedDialogs(diagnostics);
        var kitService = EditorLifecycleTests.ServiceProxy.Wrap(services.GetRequiredService<IModelKitService>(), out var kits);
        var lookups = services.GetRequiredService<IKitLookupService>();
        var list = new KitsListViewModel(kitService, lookups, dialogs, new StubExternalLinkService(),
            new(), new StubLocalCurrencySettingsService(), new TestTimeProvider());
        var editor = new KitEditViewModel(kitService, lookups, dialogs, new StubCurrencyConversionService(),
            new(), new StubLocalCurrencySettingsService());
        var failure = new IOException("PRIVATE_MEMO_PHOTO_CONTENT");
        kits.Overrides["ListAsync"] = (_, _) => throw failure;
        await list.InitializeAsync();
        Assert.Contains(dialogs.Errors, error => error.Message == "The kit collection could not be loaded." && error.Exception == failure);

        kits.Overrides["GetDetailsAsync"] = (_, _) => throw failure;
        Assert.False(await editor.LoadForEditAsync(1));
        Assert.Contains(dialogs.Errors, error => error.Message == "The kit could not be loaded for editing." && error.Exception == failure);

        var lookupService = EditorLifecycleTests.ServiceProxy.Wrap(services.GetRequiredService<ILookupManagementService>(), out var lookupProxy);
        lookupProxy.Overrides["ListAsync"] = (_, _) => throw failure;
        var manager = new LookupsViewModel(lookupService, dialogs);
        await manager.InitializeAsync();
        Assert.Contains(dialogs.Errors, error => error.Message == "Lookup values could not be loaded. Try again." && error.Exception == failure);

        // Exercise the production dialog logger without a UI owner (no dialog is opened).
        using var factory = LoggerFactory.Create(builder => builder.AddProvider(diagnostics));
        await new UserDialogService(factory.CreateLogger<UserDialogService>(), diagnostics)
            .ShowErrorAsync("Operation failed", "Please retry.", failure);
        Assert.DoesNotContain(failure.Message, files.ReadLogs());
        Assert.Contains(nameof(IOException), files.ReadLogs());
    }

    [Fact]
    public async Task RealDatabaseOperationFailures_KeepDraftAndSavedData_AndLogWithoutMemo()
    {
        using var files = new Files();
        using var diagnostics = new LocalDiagnostics(new TestTimeProvider(), files.Logs);
        var startup = DesktopStartup.Start(diagnostics, files.Paths);
        Assert.Null(startup.Failure);
        using var services = startup.Services!;
        var factory = services.GetRequiredService<IDbContextFactory<ModelKitManagerDbContext>>();
        int id;
        using (var db = factory.CreateDbContext())
        {
            var kit = new ModelKit
            {
                Name = "Saved kit", Notes = "Saved memo", ManufacturerId = db.Manufacturers.First().Id,
                ScaleId = db.Scales.First().Id, KitKindId = db.KitKinds.First().Id,
                OriginalCostAmount = 10, OriginalCostCurrency = ModelKitManager.Domain.ValueObjects.CurrencyCode.Usd
            };
            db.ModelKits.Add(kit);
            db.SaveChanges();
            id = kit.Id;
        }
        var dialogs = new LoggedDialogs(diagnostics);
        var kits = services.GetRequiredService<IModelKitService>();
        var lookups = services.GetRequiredService<IKitLookupService>();
        var editor = new KitEditViewModel(kits, lookups, dialogs, new StubCurrencyConversionService(),
            new(), new StubLocalCurrencySettingsService());
        Assert.True(await editor.LoadForEditAsync(id));
        editor.Notes = "PRIVATE_MEMO_PHOTO_CONTENT";
        using (var db = factory.CreateDbContext())
            db.Database.ExecuteSqlRaw("CREATE TRIGGER fail_update BEFORE UPDATE ON ModelKits BEGIN SELECT RAISE(ABORT, 'PRIVATE_MEMO_PHOTO_CONTENT'); END;");
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.True(editor.IsDirty);
        Assert.Equal("PRIVATE_MEMO_PHOTO_CONTENT", editor.Notes);
        Assert.False(editor.IsBusy);
        Assert.Equal("Saved memo", (await kits.GetDetailsAsync(id))!.Notes);
        Assert.Contains(dialogs.Errors, error => error.Message == "The kit could not be saved. Try again." && error.Exception is DbUpdateException);

        using (var db = factory.CreateDbContext()) db.Database.ExecuteSqlRaw("DROP TABLE ModelKits;");
        var list = new KitsListViewModel(kits, lookups, dialogs, new StubExternalLinkService(),
            new(), new StubLocalCurrencySettingsService(), new TestTimeProvider());
        await list.InitializeAsync();
        Assert.Contains(dialogs.Errors, error => error.Message == "The kit collection could not be loaded." && error.Exception is SqliteException);
        var log = files.ReadLogs();
        Assert.Contains(nameof(DbUpdateException), log);
        Assert.Contains(nameof(SqliteException), log);
        Assert.DoesNotContain("PRIVATE_MEMO_PHOTO_CONTENT", log);
        Assert.DoesNotContain("Saved memo", log);
    }

    private sealed class LoggedDialogs : IUserDialogService
    {
        private readonly LocalDiagnostics _diagnostics;

        public LoggedDialogs(LocalDiagnostics diagnostics)
        {
            _diagnostics = diagnostics;
        }

        public List<(string Message, Exception Exception)> Errors { get; } = [];
        public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Cancel") => Task.FromResult(true);
        public Task ShowErrorAsync(string title, string message) => Task.CompletedTask;
        public Task ShowErrorAsync(string title, string message, Exception exception)
        {
            Errors.Add((message, exception));
            _diagnostics.CreateLogger("ModelKitManager.Operation").LogError(exception, "Operation failed.");
            return Task.CompletedTask;
        }
    }

    private sealed class Files : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "ModelKitManager.Diagnostics.Tests", Guid.NewGuid().ToString("N"));
        public string Logs => Path.Combine(Root, "Logs");
        public DesktopStartupPaths Paths { get; }
        public Files()
        {
            Directory.CreateDirectory(Root);
            Paths = new(Path.Combine(Root, "appsettings.json"), Path.Combine(Root, "settings.json"), Path.Combine(Root, "catalog.db"));
            File.WriteAllText(Paths.ConfigurationPath, "{}");
        }
        public string ReadLogs() => string.Join("\n", Directory.GetFiles(Logs).Select(File.ReadAllText));
        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(Root, recursive: true);
        }
    }
}
