using StashAndBench.Application.Currencies;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.ModelKits;
using StashAndBench.Application.Persistence;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Enums;

namespace StashAndBench.Tests.Scales;

public sealed class ScaleOrderingIntegrationTests
{
    [Fact]
    public async Task KitLookupService_ResortsWhenScaleSourceChanges()
    {
        var scaleStore = new FakeLookupStore<Scale>(
        [
            Scale(1, "Custom"),
            Scale(2, "1/144"),
            Scale(3, "1:/35"),
            Scale(4, "1:24")
        ]);
        var service = CreateKitLookupService(scaleStore);

        var initial = await service.ListScalesAsync();
        scaleStore.Values.Add(Scale(5, "1/72"));
        var updated = await service.ListScalesAsync();

        Assert.Equal(["1:24", "1/144", "1:/35", "Custom"], initial.Select(value => value.Name));
        Assert.Equal(["1:24", "1/72", "1/144", "1:/35", "Custom"], updated.Select(value => value.Name));
        Assert.Equal("1:/35", scaleStore.Values.Single(value => value.Id == 3).Name);
    }

    [Fact]
    public async Task LookupManagementService_UsesScaleOrderingWithoutChangingOtherLookups()
    {
        var manufacturerStore = new FakeLookupStore<Manufacturer>(
        [
            Manufacturer(1, "Zeta"),
            Manufacturer(2, "Alpha")
        ]);
        var scaleStore = new FakeLookupStore<Scale>(
        [
            Scale(1, "1/100"),
            Scale(2, "1/12"),
            Scale(3, "Unknown")
        ]);
        using var scaleAssignments = new ScaleAssignmentGate();
        var service = new LookupManagementService(
            manufacturerStore,
            scaleStore,
            new FakeLookupStore<Seller>(),
            new FakeLookupStore<KitKind>(),
            new UnusedScaleMerges(),
            scaleAssignments);

        var scales = await service.ListAsync(LookupType.Scale);
        var manufacturers = await service.ListAsync(LookupType.Manufacturer);

        Assert.Equal(["1/12", "1/100", "Unknown"], scales.Select(value => value.Name));
        Assert.Equal(["Zeta", "Alpha"], manufacturers.Select(value => value.Name));
    }

    private sealed class UnusedScaleMerges : IScaleMergeStore
    {
        public Task<ScaleMergePreview?> PreviewAsync(LookupValueDto source, LookupValueDto target, CancellationToken cancellationToken)
            => throw new NotSupportedException();
        public Task<bool> TryMergeAsync(ScaleMergePreview preview, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    [Fact]
    public async Task ModelKitService_SortsKitScaleNumericallyAndPutsMissingScaleLast()
    {
        var modelKitStore = new FakeModelKitStore(
        [
            Kit(1, "A", "1/100"),
            Kit(2, "B", "Custom"),
            Kit(3, "C", "1/12"),
            Kit(4, "D", null),
            Kit(5, "E", "1/72")
        ]);
        var emptyManufacturers = new FakeLookupStore<Manufacturer>();
        var emptyScales = new FakeLookupStore<Scale>();
        var emptySellers = new FakeLookupStore<Seller>();
        var emptyKinds = new FakeLookupStore<KitKind>();
        var service = new ModelKitService(
            modelKitStore,
            emptyManufacturers,
            emptyScales,
            emptySellers,
            emptyKinds);

        var result = await service.ListAsync(
            new ModelKitListQuery
            {
                SortBy = ModelKitSortField.Scale
            });

        Assert.Equal(["1/12", "1/72", "1/100", "Custom", ""], result.Select(value => value.Scale));
    }

    [Fact]
    public async Task KitEditor_PreservesSelectedScaleReferenceWhenLookupsReload()
    {
        var scale24 = new LookupItemDto(1, "1/24", true);
        var scale72 = new LookupItemDto(2, "1/72", true);
        var lookups = new MutableKitLookupService
        {
            Scales = [scale24, scale72]
        };
        var viewModel = CreateKitEditViewModel(new StubModelKitService(), lookups);

        await viewModel.StartNewAsync();
        viewModel.SelectedScale = scale72;
        lookups.Scales = [scale24, new LookupItemDto(3, "1/35", true), scale72];

        await viewModel.LoadLookupsCommand.ExecuteAsync(null);

        Assert.Same(scale72, viewModel.SelectedScale);
        Assert.Equal(["1/24", "1/35", "1/72"], viewModel.Scales.Select(value => value.Name));
    }

    [Fact]
    public async Task KitEditor_InsertsAssignedInactiveScaleAtItsNumericPosition()
    {
        var lookups = new MutableKitLookupService
        {
            Scales =
            [
                new LookupItemDto(1, "1/24", true),
                new LookupItemDto(2, "1/72", true),
                new LookupItemDto(3, "Custom", true)
            ]
        };
        var modelKits = new StubModelKitService
        {
            Details = new ModelKitDetailsDto
            {
                Id = 10,
                Name = "Assigned inactive scale",
                ScaleId = 4,
                Scale = "1/35",
                Status = KitStatus.Owned
            }
        };
        var viewModel = CreateKitEditViewModel(modelKits, lookups);

        await viewModel.LoadForEditAsync(10);

        Assert.Equal(["1/24", "1/35", "1/72", "Custom"], viewModel.Scales.Select(value => value.Name));
        Assert.Equal(4, viewModel.SelectedScale?.Id);
        Assert.False(viewModel.SelectedScale?.IsActive);

        var selectedInactiveScale = viewModel.SelectedScale;
        await viewModel.LoadLookupsCommand.ExecuteAsync(null);

        Assert.Same(selectedInactiveScale, viewModel.SelectedScale);
        Assert.Equal(["1/24", "1/35", "1/72", "Custom"], viewModel.Scales.Select(value => value.Name));
    }

    [Fact]
    public async Task KitsScaleFilter_PreservesSelectedReferenceWhenLookupsReload()
    {
        var scale24 = new LookupItemDto(1, "1/24", true);
        var scale72 = new LookupItemDto(2, "1/72", true);
        var lookups = new MutableKitLookupService
        {
            Scales = [scale24, scale72]
        };
        var viewModel = new KitsListViewModel(
            new StubModelKitService(),
            lookups,
            new StubDialogService(),
            new StubExternalLinkService(),
            new CurrencyOptions(),
            new StubLocalCurrencySettingsService(), new TestTimeProvider());

        await viewModel.InitializeAsync();
        viewModel.SelectedScaleFilter = scale72;
        lookups.Scales = [scale24, new LookupItemDto(3, "1/35", true), scale72];

        await viewModel.ReloadAsync();

        Assert.Same(scale72, viewModel.SelectedScaleFilter);
        Assert.Equal(["1/24", "1/35", "1/72"], viewModel.Scales.Where(value => value.Id > 0).Select(value => value.Name));
    }

    [Fact]
    public async Task SummaryScaleBreakdown_UsesNumericScaleOrderingInsteadOfKitCount()
    {
        var modelKits = new ModelKitSummaryService(new SummaryInputs());
        var viewModel = new SummaryViewModel(
            modelKits,
            new StubWorkshopReportingService(),
            new StubDialogService(), new TestTimeProvider());

        await viewModel.InitializeAsync();

        Assert.Equal(
            ["1/12", "1/72", "1/100", "Custom", "(empty name)", "Unspecified"],
            viewModel.ScaleBreakdown.Select(value => value.Label));
    }

    private sealed class SummaryInputs : StashAndBench.Application.Persistence.IModelKitSummaryStore
    {
        public async IAsyncEnumerable<ModelKitSummaryInput> ReadAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            string?[] names = ["1/100", "1/12", "1/72", "1/72", "Custom", "", null];
            foreach (var name in names)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return new(KitStatus.Owned, name is null ? null : Array.IndexOf(names, name) + 1,
                    name, null, null, null, null, null, null, null, null);
            }
        }
    }

    private static KitLookupService CreateKitLookupService(FakeLookupStore<Scale> scales)
    {
        return new KitLookupService(
            new FakeLookupStore<Manufacturer>(),
            scales,
            new FakeLookupStore<Seller>(),
            new FakeLookupStore<KitKind>());
    }

    private static KitEditViewModel CreateKitEditViewModel(
        IModelKitService modelKits,
        IKitLookupService lookups)
    {
        return new KitEditViewModel(
            modelKits,
            lookups,
            new StubDialogService(),
            new StubCurrencyConversionService(),
            new CurrencyOptions(),
            new StubLocalCurrencySettingsService());
    }

    private static Scale Scale(int id, string name)
    {
        return new Scale
        {
            Id = id,
            Name = name
        };
    }

    private static Manufacturer Manufacturer(int id, string name)
    {
        return new Manufacturer
        {
            Id = id,
            Name = name
        };
    }

    private static ModelKit Kit(int id, string name, string? scale)
    {
        return new ModelKit
        {
            Id = id,
            Name = name,
            Scale = scale is null
                ? null
                : new Scale
                {
                    Id = id,
                    Name = scale
                }
        };
    }
}
