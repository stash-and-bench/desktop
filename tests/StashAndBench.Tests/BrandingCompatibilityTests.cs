using Microsoft.EntityFrameworkCore;
using StashAndBench.Desktop.Configuration;
using StashAndBench.Desktop.Services;
using StashAndBench.Infrastructure.Persistence;

namespace StashAndBench.Tests;

public sealed class BrandingCompatibilityTests
{
    [Fact]
    public void DefaultPaths_UseCurrentBranding_WithoutOpeningFiles()
    {
        var appRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StashAndBench");
        Assert.Equal(Path.Combine(appRoot, "stash-and-bench.db"), StashAndBenchDatabase.GetDefaultDatabasePath());
        Assert.Equal(Path.Combine(appRoot, "desktop-settings.json"), DesktopSettingsFile.GetSettingsPath());
        Assert.Equal(DesktopSettingsFile.GetSettingsPath(), DesktopStartupPaths.Default.SettingsPath);
        Assert.Equal(StashAndBenchDatabase.GetDefaultDatabasePath(), DesktopStartupPaths.Default.DatabasePath);

        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var exportsRoot = string.IsNullOrWhiteSpace(documents) ? AppContext.BaseDirectory : documents;
        Assert.Equal(Path.Combine(exportsRoot, "Stash & Bench Exports"), ExportFileSaveService.GetDefaultExportsDirectory());
    }

    [Fact]
    public void RenamedContext_DiscoversOriginalMigrations_AndHasNoSchemaChange()
    {
        var options = new DbContextOptionsBuilder<StashAndBenchDbContext>()
            .UseSqlite("Data Source=:memory:").Options;
        using var context = new StashAndBenchDbContext(options, new TestTimeProvider());
        Assert.Equal(new[]
        {
            "20260602175255_InitialCreate",
            "20260602202150_MakeKitLookupsOptional",
            "20260603070215_AlignLocalCurrencyColumns",
            "20260728223703_AddWorkshopFoundation",
            "20260729184447_AddConsumablePhotos"
        }, context.Database.GetMigrations());
        Assert.False(context.Database.HasPendingModelChanges());
    }
}
