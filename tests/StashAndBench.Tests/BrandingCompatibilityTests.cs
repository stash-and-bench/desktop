using Microsoft.EntityFrameworkCore;
using StashAndBench.Desktop.Configuration;
using StashAndBench.Desktop.Services;
using StashAndBench.Infrastructure.Persistence;

namespace StashAndBench.Tests;

public sealed class BrandingCompatibilityTests
{
    [Fact]
    public void DefaultPaths_KeepExistingCatalogAndPreferences_WithoutOpeningThem()
    {
        var legacyRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ModelKitManager");
        Assert.Equal(Path.Combine(legacyRoot, "model-kits.db"), StashAndBenchDatabase.GetDefaultDatabasePath());
        Assert.Equal(Path.Combine(legacyRoot, "desktop-settings.json"), DesktopSettingsFile.GetSettingsPath());
        Assert.Equal(DesktopSettingsFile.GetSettingsPath(), DesktopStartupPaths.Default.SettingsPath);
        Assert.Equal(StashAndBenchDatabase.GetDefaultDatabasePath(), DesktopStartupPaths.Default.DatabasePath);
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
