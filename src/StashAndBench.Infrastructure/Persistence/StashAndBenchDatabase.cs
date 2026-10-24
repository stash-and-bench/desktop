using Microsoft.Data.Sqlite;

namespace StashAndBench.Infrastructure.Persistence;

public static class StashAndBenchDatabase
{
    // Stable storage identity: rebranding must keep existing catalogs and backups discoverable.
    public const string ApplicationFolderName = "ModelKitManager";
    public const string DatabaseFileName = "model-kits.db";

    public static string GetDefaultDatabasePath()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        if (string.IsNullOrWhiteSpace(localAppData))
        {
            throw new InvalidOperationException("The local application data folder could not be resolved.");
        }

        return Path.Combine(localAppData, ApplicationFolderName, DatabaseFileName);
    }

    public static string EnsureDatabaseDirectory(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        var resolvedDatabasePath = Path.GetFullPath(Environment.ExpandEnvironmentVariables(databasePath.Trim()));
        var directoryPath = Path.GetDirectoryName(resolvedDatabasePath);

        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            throw new InvalidOperationException("The configured database path must include a directory.");
        }

        Directory.CreateDirectory(directoryPath);

        return resolvedDatabasePath;
    }

    public static string CreateConnectionString(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath
        };

        return connectionString.ToString();
    }
}
