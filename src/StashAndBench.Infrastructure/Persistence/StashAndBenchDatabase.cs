using Microsoft.Data.Sqlite;
using StashAndBench.Application.Configuration;

namespace StashAndBench.Infrastructure.Persistence;

public static class StashAndBenchDatabase
{
    public const string DatabaseFileName = ApplicationPaths.FileNameStem + ".db";

    public static string GetDefaultDatabasePath()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        if (string.IsNullOrWhiteSpace(localAppData))
        {
            throw new InvalidOperationException("The local application data folder could not be resolved.");
        }

        return Path.Combine(localAppData, ApplicationPaths.ApplicationFolderName, DatabaseFileName);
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
