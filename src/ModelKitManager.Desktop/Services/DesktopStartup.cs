using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelKitManager.Application.Configuration;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Desktop.Services;

public sealed record DesktopStartupPaths(string ConfigurationPath, string SettingsPath, string DatabasePath)
{
    public static DesktopStartupPaths Default => new(
        Path.Combine(AppContext.BaseDirectory, ConfigurationNames.SettingsFileName),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ModelKitManager", "desktop-settings.json"),
        ModelKitManagerDatabase.GetDefaultDatabasePath());
}

internal enum StartupStage { Configuration, Database, Shell }

internal sealed record StartupFailure(StartupStage Stage, DesktopStartupPaths? Paths, LocalDiagnostics Diagnostics)
{
    public string Title => Stage switch
    {
        StartupStage.Configuration => "Configuration could not be loaded",
        StartupStage.Database => "Database could not be opened or upgraded",
        _ => "Application could not be started"
    };

    public string Message => Stage switch
    {
        StartupStage.Configuration => "Check appsettings.json for valid settings and confirm that it can be read. Correct the settings, then close and reopen Model Kit Manager.",
        StartupStage.Database => "Check access to the database folder and available disk space. Close other copies of Model Kit Manager and try again. If an upgrade failed, keep the database and its sidecar files and use the logs to investigate or recover from a known backup. An upgrade may have partly completed.",
        _ => "Close and reopen Model Kit Manager. If the problem continues, use the diagnostic logs to investigate."
    };

    public string PreservationMessage => "The application will not delete or recreate a failing database.";
    public string LogLocation => Diagnostics.LogDirectory;
    public string LogStatus => Diagnostics.LocationMessage;
}

internal sealed record DesktopStartupResult(ServiceProvider? Services, StartupFailure? Failure);

internal static class DesktopStartup
{
    internal static DesktopStartupResult Start(LocalDiagnostics diagnostics, DesktopStartupPaths? paths = null,
        Action<ServiceProvider>? startShell = null)
    {
        var stage = StartupStage.Configuration;
        ServiceProvider? provider = null;
        var logger = diagnostics.CreateLogger("ModelKitManager.Startup");
        try
        {
            paths ??= DesktopStartupPaths.Default;
            var services = new ServiceCollection();
            services.AddSingleton(diagnostics);
            services.AddLogging(builder => builder.AddProvider(diagnostics));
            services.AddDesktop(paths);
            provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
            // This desktop application has no generic host to run ValidateOnStart.
            provider.GetRequiredService<IStartupValidator>().Validate();
            stage = StartupStage.Database;
            logger.LogInformation("Database initialization starting.");
            using (var scope = provider.CreateScope())
                scope.ServiceProvider.GetRequiredService<ModelKitManagerDatabaseInitializer>().Initialize();
            stage = StartupStage.Shell;
            startShell?.Invoke(provider);
            logger.LogInformation("Startup completed.");
            return new(provider, null);
        }
        catch (Exception exception)
        {
            // Separate constant templates identify the failing phase without configuration values.
            var template = stage switch
            {
                StartupStage.Configuration => "Startup configuration failed.",
                StartupStage.Database => "Startup database initialization or migration failed.",
                _ => "Startup shell initialization failed."
            };
            logger.LogCritical(exception, template);
            try { provider?.Dispose(); }
            catch (Exception cleanup) { logger.LogError(cleanup, "Startup cleanup failed."); }
            if (stage != StartupStage.Configuration && paths is not null)
            {
                try
                {
                    using var connection = new SqliteConnection(ModelKitManagerDatabase.CreateConnectionString(paths.DatabasePath));
                    SqliteConnection.ClearPool(connection);
                }
                catch (Exception cleanup) { logger.LogError(cleanup, "Could not release the startup database connection pool."); }
            }
            return new(null, new(stage, paths, diagnostics));
        }
    }
}
