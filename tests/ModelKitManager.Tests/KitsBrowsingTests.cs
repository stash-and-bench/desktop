using System.Data.Common;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Desktop.ViewModels;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.Extensions;
using ModelKitManager.Domain.Scales;
using ModelKitManager.Domain.ValueObjects;
using ModelKitManager.Infrastructure.Persistence;
using Xunit.Abstractions;

namespace ModelKitManager.Tests;

public sealed class KitsBrowsingTests
{
    private readonly ITestOutputHelper _output;

    public KitsBrowsingTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task SummaryRefreshDisplaysInjectedLocalTimeAndKeepsTotals()
    {
        using var fixture = new Catalog();
        await fixture.SeedAsync();
        var clock = new TestTimeProvider(3);
        var summary = new SummaryViewModel(fixture.SummaryService(), new StubWorkshopReportingService(), new ConfirmingDialogs(), clock);
        await summary.InitializeAsync();
        Assert.Equal($"Updated {clock.GetLocalNow().ToString("g", System.Globalization.CultureInfo.CurrentCulture)}", summary.RefreshedAtText);
        Assert.Equal(6, summary.TotalKits);
        clock.Advance(TimeSpan.FromMinutes(1));
        await summary.RefreshCommand.ExecuteAsync(null);
        Assert.Equal($"Updated {clock.GetLocalNow().ToString("g", System.Globalization.CultureInfo.CurrentCulture)}", summary.RefreshedAtText);
        Assert.Equal(6, summary.TotalKits);
        Assert.Equal("13.00", summary.TotalUsdText.Replace(",", "."));
    }

    [Fact]
    public async Task SummaryHonorsCancellationAndCanBeReadAgain()
    {
        using var fixture = new Catalog();
        await fixture.SeedAsync();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            fixture.SummaryService().GetSummaryAsync(cancellation.Token));
        Assert.Equal(6, (await fixture.SummaryService().GetSummaryAsync()).TotalKits);
    }

    [Fact]
    public async Task SummaryUsesOneNarrowQueryWithoutMaterializingKitsOrLookups()
    {
        using var fixture = new Catalog();
        await fixture.SeedAsync();
        await fixture.Store.GetByIdAsync(1);
        Assert.True(fixture.Sql.MaterializedEntities > 0); // Verify the instrumentation observes entity reads.
        fixture.Sql.Commands.Clear();
        fixture.Sql.MaterializedEntities = 0;
        var summary = await fixture.SummaryService().GetSummaryAsync();
        Assert.Equal(6, summary.TotalKits);
        Assert.Equal(3, summary.KitsWithRecordedCost);
        Assert.Equal(13m, summary.TotalUsd);
        Assert.Equal(11m, summary.TotalEur);
        Assert.Equal(530m, Assert.Single(summary.LocalCosts).Amount);
        Assert.Equal(0, fixture.Sql.MaterializedEntities);
        var sql = Assert.Single(fixture.Sql.Commands);
        foreach (var field in new[] { "Notes", "ManufacturerCode", "ManufacturerId", "SellerId", "BoughtDate",
                     "ExternalUrl", "CreatedAt", "UpdatedAt", "ExchangeRateUpdatedAt" })
            Assert.DoesNotContain($"\"{field}\"", sql);
        Assert.DoesNotContain("\"m\".\"Name\"", sql);
        Assert.DoesNotContain("JOIN \"Manufacturers\"", sql);
        Assert.DoesNotContain("JOIN \"Sellers\"", sql);
        Assert.Equal(new string?[] { "1:24", "1/72", "Custom", "", null }, summary.Scales.Select(item => item.Name));
    }

    [Fact]
    public async Task EverySummaryBreakdownOpensExactlyItsCountAndReplacesUnrelatedFilters()
    {
        using var fixture = new Catalog();
        await fixture.SeedAsync();
        var summary = new SummaryViewModel(fixture.SummaryService(), new StubWorkshopReportingService(), new ConfirmingDialogs(), new TestTimeProvider());
        await summary.InitializeAsync();
        var catalog = fixture.ViewModel();
        await catalog.InitializeAsync();
        ModelKitListQuery? destination = null;
        summary.OpenKitViewRequested += (_, query) => destination = query;
        foreach (var item in summary.StatusBreakdown.Concat(summary.ScaleBreakdown).Concat(summary.KitKindBreakdown))
        {
            catalog.SearchText = "no matches";
            catalog.IncludeTrashed = true;
            catalog.SelectedManufacturerFilter = catalog.Manufacturers.First();
            catalog.SelectedSellerFilter = catalog.Sellers.First();
            catalog.SelectedExternalLinkFilter = catalog.ExternalLinkFilters[1];
            item.OpenCommand.Execute(null);
            Assert.NotNull(destination);
            await catalog.ShowSummaryAsync(destination);
            Assert.Equal(item.Count, catalog.Kits.Count);
            Assert.Equal(item.Count, (await fixture.Service.ListAsync(destination)).Count);
            Assert.DoesNotContain(catalog.Kits, kit => kit.Status == KitStatus.Trashed.ToDisplayName());
            Assert.Null(catalog.SearchText);
            Assert.Null(catalog.SelectedManufacturerFilter);
            Assert.Null(catalog.SelectedSellerFilter);
            Assert.Null(catalog.SelectedExternalLinkFilter!.HasExternalUrl);
            Assert.False(catalog.IncludeTrashed);
            Assert.Single(catalog.ActiveFilters);
            // Reload must retain an unassigned filter, too.
            await catalog.ReloadAsync();
            Assert.Equal(item.Count, catalog.Kits.Count);
            catalog.ActiveFilters.Single().RemoveCommand.Execute(null);
            await catalog.RefreshCommand.ExecuteAsync(null);
            Assert.Equal(summary.TotalKits, catalog.Kits.Count);
        }
    }

    [Fact]
    public async Task SummaryKeepsExactSavedCurrencyTotalsAndDistinguishesMissingFromZero()
    {
        using var fixture = new Catalog();
        var service = fixture.SummaryService();
        var viewModel = new SummaryViewModel(service, new StubWorkshopReportingService(), new ConfirmingDialogs(), new TestTimeProvider());
        await viewModel.InitializeAsync();
        Assert.Equal("Not recorded", viewModel.TotalUsdText);
        Assert.Equal("Not recorded", viewModel.TotalEurText);
        Assert.True(viewModel.HasNoOriginalCostTotals);
        Assert.True(viewModel.HasNoLocalCostTotals);
        await using (var db = fixture.Factory.CreateDbContext())
        {
            db.ModelKits.AddRange(
                new ModelKit { Name = "Zero", CostUsd = 0, CostLocal = 0, LocalCurrencyCode = "UAH", OriginalCostAmount = 0, OriginalCostCurrency = CurrencyCode.Usd },
                new ModelKit { Name = "PLN", CostEur = 0, CostLocal = 2.345m, LocalCurrencyCode = "PLN", OriginalCostAmount = 1.2345m, OriginalCostCurrency = new("PLN") },
                new ModelKit { Name = "Decimal A", CostUsd = .1m, CostEur = .2m },
                new ModelKit { Name = "Decimal B", CostUsd = .2m, CostEur = .1m, CostLocal = 3.00001m, LocalCurrencyCode = "UAH", OriginalCostAmount = 2.00001m, OriginalCostCurrency = CurrencyCode.Usd },
                new ModelKit { Name = "Missing" },
                new ModelKit { Name = "Legacy missing code", CostLocal = 4.5m },
                new ModelKit { Name = "Legacy invalid code", CostLocal = 5m, LocalCurrencyCode = "X" },
                new ModelKit { Name = "Trash", CostUsd = 999, CostEur = 999, CostLocal = 999, LocalCurrencyCode = "UAH", Status = KitStatus.Trashed });
            await db.SaveChangesAsync();
        }
        var summary = await service.GetSummaryAsync();
        Assert.Equal(7, summary.TotalKits);
        Assert.Equal(6, summary.KitsWithRecordedCost);
        Assert.Equal(.3m, summary.TotalUsd);
        Assert.Equal(.3m, summary.TotalEur);
        Assert.Equal(3, summary.UsdValuedKits);
        Assert.Equal(3, summary.EurValuedKits);
        Assert.Equal(new ModelKitCostTotal("UAH", 3.00001m, 2), summary.LocalCosts.Single(item => item.CurrencyCode == "UAH"));
        Assert.Equal(new ModelKitCostTotal("PLN", 2.345m, 1), summary.LocalCosts.Single(item => item.CurrencyCode == "PLN"));
        Assert.Equal(new ModelKitCostTotal("Currency unspecified", 9.5m, 2), summary.LocalCosts.Single(item => item.CurrencyCode == "Currency unspecified"));
        Assert.Equal(new ModelKitCostTotal("USD", 2.00001m, 2), summary.OriginalCosts.Single(item => item.CurrencyCode == "USD"));
        await viewModel.InitializeAsync();
        Assert.Equal(1, viewModel.KitsMissingCost);
        Assert.Contains("3 of 7 kits valued; 4 missing", viewModel.UsdCoverageText);
        await using (var db = fixture.Factory.CreateDbContext())
        {
            await db.ModelKits.Where(kit => kit.Name != "Zero" && kit.Name != "Missing").ExecuteDeleteAsync();
        }
        await viewModel.InitializeAsync();
        Assert.Equal(0m.ToString("N2", System.Globalization.CultureInfo.CurrentCulture), viewModel.TotalUsdText);
        Assert.Equal("Not recorded", viewModel.TotalEurText);
        Assert.Equal(1, viewModel.KitsWithRecordedCost);
        Assert.Equal(1, viewModel.KitsMissingCost);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SummaryRejectsObsoleteResultsAndErrorsWhenReturning(bool failOldRequest)
    {
        var old = new TaskCompletionSource<ModelKitSummaryDto>();
        var service = new DelayedSummaryService(old.Task);
        var viewModel = new SummaryViewModel(service, new StubWorkshopReportingService(), new ConfirmingDialogs(), new TestTimeProvider());
        var first = viewModel.InitializeAsync();
        await viewModel.InitializeAsync();
        if (failOldRequest) old.SetException(new IOException("obsolete failure"));
        else old.SetResult(new() { TotalKits = 99 });
        await first;
        Assert.Equal(2, viewModel.TotalKits);
        Assert.Equal("Ready", viewModel.StatusText);
        Assert.False(viewModel.IsBusy);
    }

    private sealed class DelayedSummaryService : IModelKitSummaryService
    {
        private readonly Task<ModelKitSummaryDto> _old;

        public DelayedSummaryService(Task<ModelKitSummaryDto> old)
        {
            _old = old;
        }

        private int _calls;
        public Task<ModelKitSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default) =>
            ++_calls == 1 ? _old : Task.FromResult(new ModelKitSummaryDto { TotalKits = 2 });
    }

    [Theory]
    [InlineData("falcon", 1)]
    [InlineData(" zx-42 ", 2)]
    [InlineData("tamiya", 3)]
    [InlineData("%_\\", 4)]
    [InlineData("memo-only", 0)]
    public async Task SearchCoversNameCodeAndManufacturerAndEscapesWildcards(string search, int expectedId)
    {
        using var fixture = new Catalog();
        await fixture.SeedAsync();
        var result = await fixture.Service.ListAsync(new() { SearchText = search });
        Assert.Equal(expectedId == 0 ? [] : new[] { expectedId }, result.Select(kit => kit.Id));
    }

    [Fact]
    public async Task ProjectionExcludesNotesAndPreservesListValuesAndFocusedDetails()
    {
        using var fixture = new Catalog();
        await fixture.SeedAsync();
        fixture.Sql.Commands.Clear();
        var rows = await fixture.Service.ListAsync();
        var sql = Assert.Single(fixture.Sql.Commands);
        Assert.DoesNotContain("\"Notes\"", sql);
        Assert.DoesNotContain("\"ExchangeRateUpdatedAt\"", sql);
        var kit = rows.Single(row => row.Id == 1);
        Assert.Equal("Maker", kit.Manufacturer);
        Assert.Equal("F-1", kit.ManufacturerCode);
        Assert.Equal("1/72", kit.Scale);
        Assert.Equal("Aircraft", kit.KitKind);
        Assert.Equal("Shop", kit.Seller);
        Assert.Equal(new DateOnly(2026, 1, 2), kit.BoughtDate);
        Assert.Equal(12.345m, kit.OriginalCostAmount);
        Assert.Equal(CurrencyCode.Usd, kit.OriginalCostCurrency);
        Assert.Equal(13m, kit.CostUsd);
        Assert.Equal(11m, kit.CostEur);
        Assert.Equal(530m, kit.CostLocal);
        Assert.Equal("UAH", kit.LocalCurrencyCode);
        Assert.Equal("https://example.com/kit", kit.ExternalUrl);
        Assert.Equal(KitStatus.Started, kit.Status);
        Assert.Equal("Started", kit.StatusDisplayName);
        Assert.Equal("memo-only **bold**", (await fixture.Service.GetDetailsAsync(kit.Id))!.Notes);
    }

    [Fact]
    public async Task EverySortAndDirectionMatchesFullEntityOrderingIncludingMissingAndEmptyScales()
    {
        using var fixture = new Catalog();
        await fixture.SeedAsync();
        var entities = await fixture.Store.ListAsync(new ModelKitListQuery { IncludeTrashed = true });
        foreach (var field in Enum.GetValues<ModelKitSortField>())
        foreach (var direction in Enum.GetValues<SortDirection>())
        {
            var descending = direction == SortDirection.Descending;
            Func<ModelKit, IComparable?> selector = field switch
            {
                ModelKitSortField.Manufacturer => kit => kit.Manufacturer?.Name,
                ModelKitSortField.KitKind => kit => kit.KitKind?.Name,
                ModelKitSortField.Status => kit => kit.Status.ToDisplayName(),
                ModelKitSortField.Seller => kit => kit.Seller?.Name,
                ModelKitSortField.BoughtDate => kit => kit.BoughtDate,
                ModelKitSortField.Cost => kit => kit.OriginalCostAmount,
                ModelKitSortField.UpdatedAt => kit => kit.UpdatedAt,
                _ => kit => kit.Name
            };
            var expected = field == ModelKitSortField.Scale
                ? descending
                    ? entities.OrderByDescending(kit => kit.Scale?.Name, ModelScaleComparer.Instance)
                    : entities.OrderBy(kit => kit.Scale?.Name, ModelScaleComparer.Instance)
                : descending ? entities.OrderByDescending(selector) : entities.OrderBy(selector);
            var actual = await fixture.Service.ListAsync(new() { IncludeTrashed = true, SortBy = field, SortDirection = direction });
            Assert.Equal(expected.ThenBy(kit => kit.Name).ThenBy(kit => kit.Id).Select(kit => kit.Id), actual.Select(kit => kit.Id));
        }
    }

    [Fact]
    public async Task FiltersCombineAndTrashedStatusOverridesDefaultExclusion()
    {
        using var fixture = new Catalog();
        await fixture.SeedAsync();
        var query = new ModelKitListQuery
        {
            SearchText = "maker", ManufacturerId = 1, ScaleId = 1, KitKindId = 1,
            SellerId = 1, HasExternalUrl = true, Status = KitStatus.Started
        };
        Assert.Equal(1, Assert.Single(await fixture.Service.ListAsync(query)).Id);
        Assert.Empty(await fixture.Service.ListAsync(query with { HasExternalUrl = false }));
        Assert.Empty(await fixture.Service.ListAsync(query with { ManufacturerId = 2 }));
        Assert.Empty(await fixture.Service.ListAsync(query with { ScaleId = 2 }));
        Assert.Empty(await fixture.Service.ListAsync(query with { KitKindId = 2 }));
        Assert.Empty(await fixture.Service.ListAsync(query with { SellerId = 2 }));
        Assert.Equal(5, Assert.Single(await fixture.Service.ListAsync(new() { Status = KitStatus.Trashed })).Id);
        Assert.DoesNotContain(await fixture.Service.ListAsync(), kit => kit.Status == KitStatus.Trashed);
        Assert.Equal(7, (await fixture.Service.ListAsync(new() { IncludeTrashed = true })).Count);
    }

    [Fact]
    public async Task EmptyCollectionNoMatchesAndTrashOnlyCollectionAreDistinct()
    {
        using var fixture = new Catalog();
        var vm = fixture.ViewModel();
        await vm.InitializeAsync();
        Assert.True(vm.IsEmptyCollection);
        Assert.False(vm.HasNoMatches);
        await fixture.Store.AddAsync(new() { Name = "Hidden", Status = KitStatus.Trashed });
        await vm.ReloadAsync();
        Assert.False(vm.IsEmptyCollection);
        Assert.True(vm.HasNoMatches);
        vm.IncludeTrashed = true;
        await vm.RefreshCommand.ExecuteAsync(null);
        Assert.Single(vm.Kits);
        vm.SearchText = "missing";
        await vm.RefreshCommand.ExecuteAsync(null);
        Assert.True(vm.HasNoMatches);
        Assert.False(vm.IsEmptyCollection);
    }

    [Fact]
    public async Task FilterIndicatorsRemoveIndividuallyAndClearingFiltersKeepsSort()
    {
        using var fixture = new Catalog();
        await fixture.SeedAsync();
        var vm = fixture.ViewModel();
        await vm.InitializeAsync();
        vm.SearchText = "Falcon";
        vm.SelectedManufacturerFilter = vm.Manufacturers.First();
        vm.SelectedScaleFilter = vm.Scales.First();
        vm.SelectedKitKindFilter = vm.KitKinds.First();
        vm.SelectedSellerFilter = vm.Sellers.First();
        vm.SelectedStatusFilter = vm.Statuses.First();
        vm.SelectedExternalLinkFilter = vm.ExternalLinkFilters[1];
        vm.IncludeTrashed = true;
        Assert.Equal(8, vm.ActiveFilters.Count);
        vm.ActiveFilters.Single(filter => filter.Label.StartsWith("Search:")).RemoveCommand.Execute(null);
        Assert.Null(vm.SearchText);
        Assert.NotNull(vm.SelectedManufacturerFilter);
        foreach (var filter in vm.ActiveFilters.ToArray()) filter.RemoveCommand.Execute(null);
        Assert.False(vm.HasActiveFilters);
        Assert.Empty(vm.ActiveFilters);
        vm.SortByCommand.Execute(ModelKitSortField.Scale);
        Assert.False(vm.SortDescending);
        vm.SortByCommand.Execute(ModelKitSortField.Scale);
        Assert.True(vm.SortDescending);
        vm.SearchText = "none";
        vm.ClearFiltersCommand.Execute(null);
        await vm.RefreshCommand.ExecuteAsync(null);
        Assert.True(vm.SortDescending);
        Assert.Equal(ModelKitSortField.Scale, vm.SelectedSortOption!.Field);
        Assert.Equal(Enum.GetValues<ModelKitSortField>().Length, vm.SortOptions.Count);
    }

    [Fact]
    public async Task RefreshEditAndSortRetainSelectionAndReloadMemoButFilteringItOutClearsBoth()
    {
        using var fixture = new Catalog();
        await fixture.SeedAsync();
        var vm = fixture.ViewModel();
        await vm.InitializeAsync();
        await vm.ViewDetailsCommand.ExecuteAsync(vm.Kits.Single(kit => kit.Id == 1));
        var previousRow = vm.SelectedKit;
        await using (var db = fixture.Factory.CreateDbContext())
        {
            var entity = await db.ModelKits.FindAsync(1);
            entity!.Name = "Edited Falcon";
            entity.Notes = "updated **memo**";
            await db.SaveChangesAsync();
        }
        await vm.ReloadAsync();
        Assert.Equal(1, vm.SelectedKit!.Id);
        Assert.NotSame(previousRow, vm.SelectedKit);
        Assert.Contains(vm.SelectedKit, vm.Kits);
        Assert.Equal("Edited Falcon", vm.SelectedKit.Name);
        Assert.Equal("updated **memo**", vm.SelectedKitDetails!.Notes);
        vm.SortDescending = true;
        vm.SelectedSortOption = vm.SortOptions.Single(sort => sort.Field == ModelKitSortField.Scale);
        await vm.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(vm.SelectedKit.Id, vm.SelectedKitDetails.Id);
        vm.SearchText = "Tamiya";
        await vm.RefreshCommand.ExecuteAsync(null);
        Assert.Null(vm.SelectedKit);
        Assert.Null(vm.SelectedKitDetails);
    }

    [Fact]
    public async Task TrashAndRestoreKeepDetailsCoherentAndOnlyChangeStatus()
    {
        using var fixture = new Catalog();
        await fixture.SeedAsync();
        var vm = fixture.ViewModel();
        await vm.InitializeAsync();
        await vm.ViewDetailsCommand.ExecuteAsync(vm.Kits.Single(kit => kit.Id == 1));
        var original = await fixture.Service.GetDetailsAsync(1);
        await vm.DeleteCommand.ExecuteAsync(vm.SelectedKit);
        Assert.Null(vm.SelectedKit);
        Assert.Null(vm.SelectedKitDetails);
        vm.SelectedStatusFilter = vm.Statuses.Single(status => status.Status == KitStatus.Trashed);
        Assert.True(vm.IncludeTrashed);
        await vm.RefreshCommand.ExecuteAsync(null);
        await vm.ViewDetailsCommand.ExecuteAsync(vm.Kits.Single(kit => kit.Id == 1));
        Assert.True(vm.SelectedKit!.IsTrashed);
        Assert.False(vm.SelectedKit.CanMoveToTrash);
        await vm.RestoreCommand.ExecuteAsync(vm.SelectedKit);
        Assert.DoesNotContain(vm.Kits, kit => kit.Id == 1);
        Assert.Null(vm.SelectedKit);
        Assert.Null(vm.SelectedKitDetails);
        vm.IncludeTrashed = false;
        Assert.Null(vm.SelectedStatusFilter);
        await vm.RefreshCommand.ExecuteAsync(null);
        await vm.ViewDetailsCommand.ExecuteAsync(vm.Kits.Single(kit => kit.Id == 1));
        var details = await fixture.Service.GetDetailsAsync(1);
        Assert.Equal(KitStatus.Owned, details!.Status);
        Assert.Equal(original! with { Status = KitStatus.Owned, StatusDisplayName = "Stash", UpdatedAt = details.UpdatedAt }, details);
        Assert.Equal("memo-only **bold**", vm.SelectedKitDetails!.Notes);
        Assert.Equal(12.345m, details.OriginalCostAmount);
        Assert.False(await fixture.Service.RestoreAsync(1));
        Assert.False(await fixture.Service.RestoreAsync(999));

        // With trash included, both transitions retain the selected row and refresh its details.
        vm.IncludeTrashed = true;
        await vm.RefreshCommand.ExecuteAsync(null);
        await vm.DeleteCommand.ExecuteAsync(vm.SelectedKit);
        Assert.Equal("Trashed", vm.SelectedKitDetails.Status);
        await vm.RestoreCommand.ExecuteAsync(vm.SelectedKit);
        Assert.Equal(1, vm.SelectedKit!.Id);
        Assert.Equal("Stash", vm.SelectedKitDetails.Status);
        Assert.Equal("memo-only **bold**", vm.SelectedKitDetails.Notes);
    }

    [Fact]
    public async Task ObsoleteRefreshAndDetailsCannotReplaceCurrentSelectionOrResults()
    {
        using var fixture = new Catalog();
        await fixture.SeedAsync();
        var delayed = new DelayedService(fixture.Service);
        var vm = fixture.ViewModel(delayed);
        await vm.InitializeAsync();
        var oldList = new TaskCompletionSource<IReadOnlyList<ModelKitListItemDto>>();
        delayed.ListOverride = _ => oldList.Task;
        var pending = vm.ReloadAsync();
        await vm.ViewDetailsCommand.ExecuteAsync(vm.Kits.Single(kit => kit.Id == 2));
        delayed.ListOverride = null;
        await vm.RefreshCommand.ExecuteAsync(null);
        oldList.SetResult([]);
        await pending;
        Assert.Equal(2, vm.SelectedKit!.Id);
        Assert.Equal(2, vm.SelectedKitDetails!.Id);
        Assert.Equal(6, vm.Kits.Count);

        var oldDetails = new TaskCompletionSource<ModelKitDetailsDto?>();
        delayed.DetailsOverride = _ => oldDetails.Task;
        var detailsPending = vm.ViewDetailsCommand.ExecuteAsync(vm.Kits.Single(kit => kit.Id == 1));
        Assert.Null(vm.SelectedKitDetails);
        delayed.DetailsOverride = null;
        var detailsLoaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnDetailsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(vm.SelectedKitDetails) && vm.SelectedKitDetails?.Id == 3)
                detailsLoaded.TrySetResult();
        }
        vm.PropertyChanged += OnDetailsChanged;
        vm.SelectedKit = vm.Kits.Single(kit => kit.Id == 3);
        try { await detailsLoaded.Task.WaitAsync(TimeSpan.FromSeconds(10)); }
        finally { vm.PropertyChanged -= OnDetailsChanged; }
        oldDetails.SetResult(await fixture.Service.GetDetailsAsync(1));
        await detailsPending;
        Assert.Equal(3, vm.SelectedKitDetails!.Id);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task SelectionChangedDuringRefreshIsPreservedAtPublicationTime()
    {
        using var fixture = new Catalog();
        await fixture.SeedAsync();
        var delayed = new DelayedService(fixture.Service);
        var vm = fixture.ViewModel(delayed);
        await vm.InitializeAsync();
        await vm.ViewDetailsCommand.ExecuteAsync(vm.Kits.Single(kit => kit.Id == 1));
        var gate = new TaskCompletionSource<IReadOnlyList<ModelKitListItemDto>>();
        delayed.ListOverride = _ => gate.Task;
        var refresh = vm.ReloadAsync();
        await vm.ViewDetailsCommand.ExecuteAsync(vm.Kits.Single(kit => kit.Id == 2));
        Assert.True(vm.IsBusy); // Details finished, but the list is still loading.
        gate.SetResult(await fixture.Service.ListAsync());
        await refresh;
        Assert.Equal(2, vm.SelectedKit!.Id);
        Assert.Equal(2, vm.SelectedKitDetails!.Id);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    [Trait("Category", "Performance")]
    public async Task LargeCollectionMeasuresProjectedAndEntityReadsAndKeepsBrowsingConsistent()
    {
        using var fixture = new Catalog();
        const int size = 20_000;
        await using (var db = fixture.Factory.CreateDbContext())
        {
            db.ModelKits.AddRange(Enumerable.Range(1, size).Select(index => new ModelKit
            {
                Name = $"Kit {index:D6}", ManufacturerCode = $"CODE-{index:D6}",
                Notes = new string('m', 4000), Status = index % 10 == 0 ? KitStatus.Trashed : KitStatus.Owned,
                OriginalCostAmount = index % 83
            }));
            await db.SaveChangesAsync();
        }
        var query = new ModelKitListQuery { IncludeTrashed = true };
        await fixture.Store.ListAsync(query);
        await fixture.Service.ListAsync(query);
        async Task Measure(string label, Func<Task<int>> action, int expectedCount)
        {
            var elapsed = new List<double>();
            var allocations = new List<long>();
            for (var i = 0; i < 5; i++)
            {
                var before = GC.GetTotalAllocatedBytes(true);
                var watch = Stopwatch.StartNew();
                Assert.Equal(expectedCount, await action());
                elapsed.Add(watch.Elapsed.TotalMilliseconds);
                allocations.Add(GC.GetTotalAllocatedBytes(true) - before);
            }
            _output.WriteLine($"{label}: median {elapsed.Order().ElementAt(2):F1} ms; allocated {allocations.Order().ElementAt(2) / 1024d / 1024:F1} MiB");
        }
        await Measure("Full entity list with Notes", async () => (await fixture.Store.ListAsync(query)).Count, size);
        await Measure("Projected list + C# sort + DTO mapping", async () => (await fixture.Service.ListAsync(query)).Count, size);
        fixture.Sql.Commands.Clear();
        fixture.Sql.MaterializedEntities = 0;
        var summaryService = fixture.SummaryService();
        await Measure("Streaming kit summary (18,000 non-trashed kits)", async () =>
            (await summaryService.GetSummaryAsync()).TotalKits, size * 9 / 10);
        Assert.Equal(0, fixture.Sql.MaterializedEntities);
        Assert.All(fixture.Sql.Commands, sql => Assert.DoesNotContain("\"Notes\"", sql));
        var summary = await summaryService.GetSummaryAsync();
        Assert.Equal(size * 9 / 10, Assert.Single(summary.Statuses).Count);
        Assert.Equal(summary.TotalKits, Assert.Single(summary.Scales).Count);
        Assert.Equal(summary.TotalKits, Assert.Single(summary.KitKinds).Count);
        var vm = fixture.ViewModel();
        var timer = Stopwatch.StartNew();
        await vm.InitializeAsync();
        _output.WriteLine($"Initial view-model load (18,000 visible rows): {timer.Elapsed.TotalMilliseconds:F1} ms");
        await vm.ViewDetailsCommand.ExecuteAsync(vm.Kits.Single(kit => kit.Id == 123));
        vm.SortDescending = true;
        timer.Restart();
        await vm.RefreshCommand.ExecuteAsync(null);
        _output.WriteLine($"Sorted refresh with selected details: {timer.Elapsed.TotalMilliseconds:F1} ms");
        Assert.Equal(123, vm.SelectedKit!.Id);
        Assert.Equal(4000, vm.SelectedKitDetails!.Notes!.Length);
        vm.SearchText = "CODE-000123";
        await vm.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(123, Assert.Single(vm.Kits).Id);
        Assert.Equal(123, vm.SelectedKitDetails.Id);
        await vm.DeleteCommand.ExecuteAsync(vm.SelectedKit);
        Assert.True(vm.HasNoMatches);
        vm.IncludeTrashed = true;
        await vm.RefreshCommand.ExecuteAsync(null);
        await vm.ViewDetailsCommand.ExecuteAsync(Assert.Single(vm.Kits));
        await vm.RestoreCommand.ExecuteAsync(vm.SelectedKit);
        Assert.Equal(123, vm.SelectedKit!.Id);
        Assert.Equal("Stash", vm.SelectedKitDetails!.Status);
        Assert.Equal(4000, vm.SelectedKitDetails.Notes!.Length);
    }

    private sealed class Catalog : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "ModelKitManager.KitsTests", Guid.NewGuid().ToString("N"));
        public SqlCapture Sql { get; } = new();
        public ScalematesImportTests.TestFactory Factory { get; }
        public EfModelKitStore Store { get; }
        public ModelKitService Service { get; }
        private KitLookupService Lookups { get; }

        public Catalog()
        {
            Directory.CreateDirectory(_directory);
            MaterializationCapture.Instance.Current.Value = Sql;
            Factory = new(new DbContextOptionsBuilder<ModelKitManagerDbContext>()
                .UseSqlite($"Data Source={Path.Combine(_directory, "kits.db")};Pooling=False")
                .AddInterceptors(Sql, MaterializationCapture.Instance).Options);
            using (var db = Factory.CreateDbContext()) db.Database.EnsureCreated();
            Store = new(Factory);
            var manufacturers = new EfLookupStore<Manufacturer>(Factory);
            var scales = new EfLookupStore<Scale>(Factory);
            var sellers = new EfLookupStore<Seller>(Factory);
            var kinds = new EfLookupStore<KitKind>(Factory);
            Service = new(Store, manufacturers, scales, sellers, kinds);
            Lookups = new(manufacturers, scales, sellers, kinds);
        }

        public KitsListViewModel ViewModel(IModelKitService? service = null) =>
            new(service ?? Service, Lookups, new ConfirmingDialogs(), new StubExternalLinkService(),
                new CurrencyOptions(), new StubLocalCurrencySettingsService(), new TestTimeProvider());

        public ModelKitSummaryService SummaryService() => new(new EfModelKitSummaryStore(Factory));

        public async Task SeedAsync()
        {
            await using var db = Factory.CreateDbContext();
            db.Manufacturers.AddRange(new Manufacturer { Id = 1, Name = "Maker", IsActive = false }, new Manufacturer { Id = 2, Name = "Tamiya" });
            db.Scales.AddRange(new Scale { Id = 1, Name = "1/72" }, new Scale { Id = 2, Name = "1:24" },
                new Scale { Id = 3, Name = "Custom" }, new Scale { Id = 4, Name = "" });
            db.Sellers.Add(new Seller { Id = 1, Name = "Shop" });
            db.KitKinds.Add(new KitKind { Id = 1, Name = "Aircraft" });
            db.ModelKits.AddRange(
                new ModelKit { Id = 1, Name = "Falcon", ManufacturerId = 1, ManufacturerCode = "F-1", ScaleId = 1, KitKindId = 1,
                    SellerId = 1, Status = KitStatus.Started, Notes = "memo-only **bold**", BoughtDate = new(2026, 1, 2),
                    OriginalCostAmount = 12.345m, OriginalCostCurrency = CurrencyCode.Usd, CostUsd = 13m, CostEur = 11m,
                    CostLocal = 530m, LocalCurrencyCode = "UAH", ExternalUrl = "https://example.com/kit" },
                new ModelKit { Id = 2, Name = "Bravo", ManufacturerId = 1, ManufacturerCode = "ZX-42", ScaleId = 2,
                    UpdatedAt = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero), BoughtDate = new(2024, 6, 12), OriginalCostAmount = 5m },
                new ModelKit { Id = 3, Name = "Charlie", ManufacturerId = 2, ScaleId = 3, Status = KitStatus.Completed,
                    UpdatedAt = new DateTimeOffset(2025, 6, 1, 0, 0, 0, TimeSpan.Zero), BoughtDate = new(2024, 6, 11), OriginalCostAmount = 100m },
                new ModelKit { Id = 4, Name = "Literal %_\\", ScaleId = 4 },
                new ModelKit { Id = 5, Name = "Trash", Status = KitStatus.Trashed, Notes = "kept" },
                new ModelKit { Id = 6, Name = "Bravo", ScaleId = 1 },
                new ModelKit { Id = 7, Name = "Absent scale" });
            await db.SaveChangesAsync();
        }

        public void Dispose() => Directory.Delete(_directory, true);
    }

    // EF treats materialization interceptors as singleton services. Reuse one
    // instance while routing observations to each isolated test's async context.
    private sealed class MaterializationCapture : IMaterializationInterceptor
    {
        public static MaterializationCapture Instance { get; } = new();
        public AsyncLocal<SqlCapture?> Current { get; } = new();
        public object InitializedInstance(MaterializationInterceptionData materializationData, object entity)
        {
            if (Current.Value is { } capture) capture.MaterializedEntities++;
            return entity;
        }
    }

    private sealed class SqlCapture : DbCommandInterceptor
    {
        public int MaterializedEntities { get; set; }
        public List<string> Commands { get; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }

    private sealed class ConfirmingDialogs : IUserDialogService
    {
        public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Cancel") => Task.FromResult(true);
        public Task ShowErrorAsync(string title, string message) => throw new Xunit.Sdk.XunitException($"Unexpected dialog: {title}: {message}");
    }

    private sealed class DelayedService : IModelKitService
    {
        private readonly IModelKitService _inner;

        public DelayedService(IModelKitService inner)
        {
            _inner = inner;
        }

        public Func<ModelKitListQuery?, Task<IReadOnlyList<ModelKitListItemDto>>>? ListOverride { get; set; }
        public Func<int, Task<ModelKitDetailsDto?>>? DetailsOverride { get; set; }
        public Task<IReadOnlyList<ModelKitListItemDto>> ListAsync(ModelKitListQuery? query = null, CancellationToken cancellationToken = default) =>
            ListOverride?.Invoke(query) ?? _inner.ListAsync(query, cancellationToken);
        public Task<ModelKitDetailsDto?> GetDetailsAsync(int id, CancellationToken cancellationToken = default) =>
            DetailsOverride?.Invoke(id) ?? _inner.GetDetailsAsync(id, cancellationToken);
        public Task<bool> HasAnyAsync(CancellationToken cancellationToken = default) => _inner.HasAnyAsync(cancellationToken);
        public Task<bool> RestoreAsync(int id, CancellationToken cancellationToken = default) => _inner.RestoreAsync(id, cancellationToken);
        public Task<SaveModelKitResult> CreateAsync(ModelKitSaveDto modelKit, CancellationToken cancellationToken = default) => _inner.CreateAsync(modelKit, cancellationToken);
        public Task<SaveModelKitResult> UpdateAsync(int id, ModelKitSaveDto modelKit, CancellationToken cancellationToken = default) => _inner.UpdateAsync(id, modelKit, cancellationToken);
        public Task<DeleteModelKitResult> DeleteAsync(int id, CancellationToken cancellationToken = default) => _inner.DeleteAsync(id, cancellationToken);
    }
}
