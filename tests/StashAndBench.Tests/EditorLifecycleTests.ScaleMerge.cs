using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Application.Export;
using StashAndBench.Application.Import;
using StashAndBench.Application.Lookups;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Enums;
using StashAndBench.Infrastructure.Persistence;

namespace StashAndBench.Tests;

public sealed partial class EditorLifecycleTests
{
    [Theory]
    [InlineData("1/24", "1:24", true)]
    [InlineData("1:24", "1/24", false)]
    public async Task ScaleMerge_MovesKitsIncludingTrashAndRefreshesFiltersSummaryAndDraft(
        string sourceName, string targetName, bool inactiveSource)
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        var factory = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>();
        int sourceId, targetId;
        DateTimeOffset created;
        await using (var db = factory.CreateDbContext())
        {
            db.Scales.Add(new Scale { Name = "1:24" });
            await db.SaveChangesAsync();
            var source = db.Scales.Single(scale => scale.Name == sourceName);
            source.IsActive = !inactiveSource;
            sourceId = source.Id;
            targetId = db.Scales.Single(scale => scale.Name == targetName).Id;
            var kit = db.ModelKits.Single();
            created = kit.CreatedAt;
            kit.ScaleId = sourceId;
            db.ModelKits.AddRange(
                new ModelKit { Name = "In trash", ScaleId = sourceId, Status = KitStatus.Trashed },
                new ModelKit { Name = "Already there", ScaleId = targetId },
                new ModelKit { Name = "Unassigned" });
            await db.SaveChangesAsync();
        }

        var editor = (KitEditViewModel)await fixture.LoadAsync("Kit");
        if (!inactiveSource)
        {
            await editor.SaveCommand.ExecuteAsync(null);
            Assert.Equal("Saved", editor.StatusText);
        }
        editor.Notes = "Unrelated draft";
        _ = services.GetRequiredService<NavigationViewModel>();
        var kits = services.GetRequiredService<KitsListViewModel>();
        await kits.InitializeAsync();
        kits.SelectedScaleFilter = kits.Scales.Single(scale => scale.Id == sourceId);
        kits.IncludeTrashed = true;
        await kits.ReloadAsync();
        var summary = services.GetRequiredService<SummaryViewModel>();
        await summary.InitializeAsync();
        var manager = services.GetRequiredService<LookupsViewModel>();
        manager.SelectedLookupType = manager.LookupTypes.Single(type => type.LookupType == LookupType.Scale);
        await manager.InitializeAsync();
        manager.ShowInactive = false;
        manager.SearchText = targetName;
        manager.SelectedLookupValue = manager.LookupValues.Single();
        Assert.Equal($"Merge {sourceName} into {targetName}", manager.MergeButtonText);
        Assert.True(manager.MergeScalesCommand.CanExecute(null));
        await manager.MergeScalesCommand.ExecuteAsync(null);
        Assert.Contains($"2 kits, including 1 in Trash, from {sourceName} to {targetName}", fixture.Dialogs.LastConfirmation);
        Assert.True(manager.HasEquivalentScale);
        Assert.Equal(sourceId, kits.SelectedScaleFilter.Id);

        fixture.Dialogs.Confirm = true;
        fixture.Clock.Advance(TimeSpan.FromSeconds(1));
        await manager.MergeScalesCommand.ExecuteAsync(null);
        Assert.Empty(fixture.Dialogs.Errors);
        Assert.False(manager.HasEquivalentScale);
        Assert.Equal(targetId, manager.SelectedLookupValue?.Id);
        Assert.Equal(targetId, kits.SelectedScaleFilter?.Id);
        Assert.True(kits.IncludeTrashed);
        Assert.Equal(3, kits.Kits.Count);
        Assert.DoesNotContain(kits.Scales, scale => scale.Id == sourceId);
        Assert.DoesNotContain(summary.ScaleBreakdown, row => row.Label == sourceName);
        Assert.Equal(2, summary.ScaleBreakdown.Single(row => row.Label == targetName).Count);
        Assert.Equal(targetId, editor.SelectedScale?.Id);
        Assert.DoesNotContain(editor.Scales, scale => scale.Id == sourceId);
        Assert.Equal("Unrelated draft", editor.Notes);
        Assert.True(editor.IsDirty);
        editor.Notes = "baseline";
        Assert.False(editor.IsDirty);
        if (!inactiveSource)
        {
            await editor.StartNewAsync();
            Assert.Equal(targetId, editor.SelectedScale?.Id);
        }

        services.GetRequiredService<StashAndBenchDatabaseInitializer>().Initialize();
        using var csv = ScalematesImportTests.Stream(ScalematesImportTests.Csv(
            ScalematesImportTests.Row("Imported", scale: sourceName)));
        var result = await services.GetRequiredService<IScalematesCsvImporter>().ImportAsync(csv, KitStatus.Backlog);
        Assert.Equal(1, result.ImportedRows);
        await using var check = factory.CreateDbContext();
        Assert.False(await check.Scales.AnyAsync(scale => scale.Name == sourceName));
        Assert.Equal(4, await check.ModelKits.CountAsync(kit => kit.ScaleId == targetId));
        Assert.Null(check.ModelKits.Single(kit => kit.Name == "Unassigned").ScaleId);
        Assert.Equal(KitStatus.Trashed, check.ModelKits.Single(kit => kit.Name == "In trash").Status);
        var moved = check.ModelKits.Single(kit => kit.Id == 1);
        Assert.Equal(created, moved.CreatedAt);
        Assert.Equal(fixture.Clock.GetUtcNow(), moved.UpdatedAt);
        Assert.Equal("baseline", moved.Notes);
        Assert.True(check.ModelKits.Single(kit => kit.Name == "Already there").UpdatedAt < moved.UpdatedAt);
        var export = Encoding.UTF8.GetString(await services.GetRequiredService<IModelKitCsvExporter>().ExportAsync(default));
        Assert.Contains(targetName, export);
        Assert.DoesNotContain(sourceName, export);
    }

    [Fact]
    public async Task ScaleMerge_RejectsInvalidSavedPairsAtPreviewAndCommit()
    {
        using var fixture = new Fixture(seedInventory: false);
        var service = fixture.Services.GetRequiredService<ILookupManagementService>();
        var target = (await service.CreateAsync(LookupType.Scale, "1:24")).Lookup!;
        var scales = await service.ListAsync(LookupType.Scale);
        foreach (var name in new[] { "1/124", "1/14", "1/024", "1 / 24", "28mm", "1:24" })
        {
            var invalid = scales.SingleOrDefault(scale => scale.Name == name)
                ?? (await service.CreateAsync(LookupType.Scale, name)).Lookup!;
            await AssertRejectedAsync(invalid, target);
        }

        var source = scales.Single(scale => scale.Name == "1/24");
        await AssertRejectedAsync(source, target with { Id = source.Id });
        var inactive = (await service.SetActiveAsync(LookupType.Scale, target.Id, false)).Lookup!;
        await AssertRejectedAsync(source, inactive);

        async Task AssertRejectedAsync(LookupValueDto source, LookupValueDto keep)
        {
            Assert.False(ScaleMergePreview.CanMerge(source, keep));
            Assert.Null(await service.PreviewScaleMergeAsync(source, keep));
            Assert.False(await service.TryMergeScalesAsync(new ScaleMergePreview(source, keep, 0, 0)));
        }
    }

    [Fact]
    public async Task ScaleMerge_RejectsChangedNamesAndOutdatedCounts()
    {
        using var fixture = new Fixture(seedInventory: false);
        var service = fixture.Services.GetRequiredService<ILookupManagementService>();
        var target = (await service.CreateAsync(LookupType.Scale, "1:24")).Lookup!;
        var source = (await service.ListAsync(LookupType.Scale)).Single(value => value.Name == "1/24");
        var preview = Assert.IsType<ScaleMergePreview>(await service.PreviewScaleMergeAsync(source, target));
        Assert.Equal(0, preview.KitCount);
        await using var db = fixture.Services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        db.ModelKits.Add(new ModelKit { Name = "New kit", ScaleId = source.Id });
        await db.SaveChangesAsync();
        Assert.False(await service.TryMergeScalesAsync(preview));
        preview = Assert.IsType<ScaleMergePreview>(await service.PreviewScaleMergeAsync(source, target));
        await service.UpdateAsync(LookupType.Scale, target.Id, "1:25");
        Assert.False(await service.TryMergeScalesAsync(preview));
        Assert.Equal(source.Id, (await db.ModelKits.AsNoTracking().SingleAsync()).ScaleId);
    }

    [Fact]
    public async Task ScaleMerge_DeleteFailureRollsBackTheKitUpdate()
    {
        using var fixture = new Fixture();
        var service = fixture.Services.GetRequiredService<ILookupManagementService>();
        var target = (await service.CreateAsync(LookupType.Scale, "1:24")).Lookup!;
        var source = (await service.ListAsync(LookupType.Scale)).Single(value => value.Name == "1/24");
        await using var db = fixture.Services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        db.ModelKits.Single().ScaleId = source.Id;
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER FailScaleDelete BEFORE DELETE ON Scales
            BEGIN SELECT RAISE(ABORT, 'Simulated delete failure'); END;
            """);
        var preview = Assert.IsType<ScaleMergePreview>(await service.PreviewScaleMergeAsync(source, target));
        await Assert.ThrowsAsync<SqliteException>(() => service.TryMergeScalesAsync(preview));
        Assert.Equal(source.Id, (await db.ModelKits.AsNoTracking().SingleAsync()).ScaleId);
        Assert.Equal(2, await db.Scales.CountAsync(scale => scale.Id == source.Id || scale.Id == target.Id));
    }
}
