namespace ModelKitManager.Infrastructure.Persistence;

public static class ModelKitManagerDatabase
{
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

        var directoryPath = Path.GetDirectoryName(databasePath);

        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            throw new InvalidOperationException("The configured database path must include a directory.");
        }

        Directory.CreateDirectory(directoryPath);

        return databasePath;
    }

    public static string CreateConnectionString(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        return $"Data Source={databasePath}";
    }
}
