using StashAndBench.Application.Lookups;
using StashAndBench.Application.Currencies;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.ViewModels;

namespace StashAndBench.Tests;

public sealed class LookupsViewModelTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ScaleMerge_ConfirmationIsScopedToSelectedScaleAndType(bool changeType)
    {
        var service = new Lookups();
        service.Values[LookupType.Scale].Add(Value(2, "1:72"));
        var confirmation = new TaskCompletionSource<bool>();
        var vm = new LookupsViewModel(service, new Dialogs { Confirmation = confirmation.Task });
        vm.SelectedLookupType = vm.LookupTypes[1];
        await vm.InitializeAsync();
        vm.SelectedLookupValue = vm.LookupValues[0];
        vm.EditName = "1/48";
        Assert.False(vm.MergeScalesCommand.CanExecute(null));
        vm.EditName = "1/72";
        var pending = vm.MergeScalesCommand.ExecuteAsync(null);
        Assert.True(vm.IsBusy);
        Assert.False(vm.SaveSelectedCommand.CanExecute(null));
        if (changeType) vm.SelectedLookupType = vm.LookupTypes[0];
        else vm.SelectedLookupValue = vm.LookupValues[1];
        confirmation.SetResult(true);
        await pending;
        Assert.Empty(service.Mutations);
        Assert.Equal(2, service.Values[LookupType.Scale].Count);
    }

    [Fact]
    public async Task ScaleMerge_RemovesCommittedSourceWithoutResettingLaterSelectionOrRename()
    {
        var service = new Lookups();
        service.Values[LookupType.Scale].AddRange([Value(2, "1:72"), Value(3, "1/24")]);
        var delayed = new TaskCompletionSource();
        service.BeforeMutation = () => delayed.Task;
        var vm = new LookupsViewModel(service, new Dialogs());
        vm.SelectedLookupType = vm.LookupTypes[1];
        await vm.InitializeAsync();
        vm.SelectedLookupValue = vm.LookupValues[0];
        var pending = vm.MergeScalesCommand.ExecuteAsync(null);
        vm.SelectedLookupValue = vm.LookupValues[2];
        vm.EditName = "1:24";
        delayed.SetResult();
        await pending;

        Assert.Equal(3, vm.SelectedLookupValue?.Id);
        Assert.Equal("1:24", vm.EditName);
        Assert.Equal(2, vm.LookupTypes[1].ActiveCount);
        Assert.DoesNotContain(vm.LookupValues, value => value.Id == 2);
        vm.SelectedLookupValue = vm.LookupValues[0];
        Assert.False(vm.HasEquivalentScale);
    }

    [Fact]
    public async Task ScaleMerge_ConsumerFailureDoesNotLeaveDeletedSourceAvailable()
    {
        var service = new Lookups();
        service.Values[LookupType.Scale].Add(Value(2, "1:72"));
        var vm = new LookupsViewModel(service, new Dialogs());
        vm.SelectedLookupType = vm.LookupTypes[1];
        await vm.InitializeAsync();
        vm.SelectedLookupValue = vm.LookupValues[0];
        vm.LookupChanged += (_, _) => Task.FromException(new IOException("Refresh failed"));

        await vm.MergeScalesCommand.ExecuteAsync(null);

        Assert.Contains("were merged", vm.ErrorMessage);
        Assert.Equal(1, Assert.Single(vm.LookupValues).Id);
        Assert.False(vm.MergeScalesCommand.CanExecute(null));
    }

    [Fact]
    public async Task ScaleMerge_RefreshesConsumersAfterTypeSwitchAndPreservesTheNewDraft()
    {
        var service = new Lookups();
        service.Values[LookupType.Scale].Add(Value(2, "1:72", false));
        var delayed = new TaskCompletionSource();
        service.BeforeMutation = () => delayed.Task;
        var vm = new LookupsViewModel(service, new Dialogs());
        vm.SelectedLookupType = vm.LookupTypes[1];
        await vm.InitializeAsync();
        vm.SelectedLookupValue = vm.LookupValues[1];
        Assert.False(vm.HasEquivalentScale);
        vm.SelectedLookupValue = vm.LookupValues[0];
        ScaleMergePreview? change = null;
        vm.LookupChanged += (_, merge) => { change = merge; return Task.CompletedTask; };
        var pending = vm.MergeScalesCommand.ExecuteAsync(null);
        vm.SelectedLookupType = vm.LookupTypes[0];
        vm.NewName = "New maker";
        delayed.SetResult();
        await pending;
        Assert.Equal(2, change?.Source.Id);
        Assert.Equal(1, change?.Target.Id);
        Assert.Equal("New maker", vm.NewName);
        Assert.Equal(0, vm.LookupTypes[1].InactiveCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ObsoleteLoad_CannotPublishRowsCountsErrorsOrBusyState(bool fail)
    {
        var service = new Lookups();
        var dialogs = new Dialogs();
        var vm = new LookupsViewModel(service, dialogs);
        await vm.InitializeAsync();
        var oldRow = vm.LookupValues.Single();
        var delayed = new TaskCompletionSource<IReadOnlyList<LookupValueDto>>();
        service.NextList = _ => delayed.Task; // Deliberately ignores cancellation.
        var oldLoad = vm.RefreshCommand.ExecuteAsync(null);

        vm.SelectedLookupType = vm.LookupTypes.Single(type => type.LookupType == LookupType.Scale);
        Assert.Equal(LookupType.Scale, vm.LookupValues.Single().LookupType);
        Assert.Equal("1/72", vm.LookupValues.Single().Name);
        vm.SelectedLookupValue = oldRow;
        Assert.Null(vm.SelectedLookupValue);
        Assert.False(vm.SaveSelectedCommand.CanExecute(null));

        // The obsolete request also cannot end a newer request's busy state.
        var newest = new TaskCompletionSource<IReadOnlyList<LookupValueDto>>();
        service.NextList = _ => newest.Task;
        var currentLoad = vm.RefreshCommand.ExecuteAsync(null);
        if (fail) delayed.SetException(new IOException("Obsolete failure"));
        else delayed.SetResult([Value(1, "Obsolete manufacturer", false)]);
        await oldLoad;
        Assert.True(vm.IsBusy);
        Assert.Empty(dialogs.Errors);
        Assert.Null(vm.ErrorMessage);
        Assert.Equal(1, vm.LookupTypes[0].ActiveCount);
        newest.SetResult([Value(1, "1/35")]);
        await currentLoad;
        Assert.False(vm.IsBusy);
        Assert.Equal("1/35", vm.LookupValues.Single().Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Confirmation_CannotApplyToAnotherTypeOrSelection(bool changeType)
    {
        var service = new Lookups();
        service.Values[LookupType.Manufacturer].Add(Value(2, "Other maker"));
        var confirmation = new TaskCompletionSource<bool>();
        var vm = new LookupsViewModel(service, new Dialogs { Confirmation = confirmation.Task });
        await vm.InitializeAsync();
        vm.SelectedLookupValue = vm.LookupValues[0];
        var pending = vm.DeactivateSelectedCommand.ExecuteAsync(null);
        Assert.True(vm.IsBusy);
        Assert.False(vm.AddCommand.CanExecute(null));
        if (changeType) vm.SelectedLookupType = vm.LookupTypes[1];
        else vm.SelectedLookupValue = vm.LookupValues[1];
        confirmation.SetResult(true);
        await pending;
        Assert.Empty(service.Mutations);
        Assert.All(service.Values[LookupType.Manufacturer], value => Assert.True(value.IsActive));
        Assert.True(service.Values[LookupType.Scale].Single().IsActive);
    }

    [Theory]
    [InlineData("Save")]
    [InlineData("Add")]
    [InlineData("Deactivate")]
    public async Task Mutation_CapturesTypeAndId_AndNotifiesAfterLeavingType(string action)
    {
        var service = new Lookups();
        var delayed = new TaskCompletionSource();
        service.BeforeMutation = () => delayed.Task;
        var vm = new LookupsViewModel(service, new Dialogs());
        await vm.InitializeAsync();
        vm.SelectedLookupValue = vm.LookupValues.Single();
        vm.EditName = "Renamed maker";
        vm.NewName = "New maker";
        var changed = new List<LookupType>();
        vm.LookupChanged += (type, _) => { changed.Add(type); return Task.CompletedTask; };
        var pending = action switch
        {
            "Save" => vm.SaveSelectedCommand.ExecuteAsync(null),
            "Add" => vm.AddCommand.ExecuteAsync(null),
            _ => vm.DeactivateSelectedCommand.ExecuteAsync(null)
        };
        vm.SelectedLookupType = vm.LookupTypes[1];
        Assert.Empty(vm.LookupValues);
        vm.NewName = "New scale draft";
        delayed.SetResult();
        await pending;

        Assert.Equal([LookupType.Manufacturer], changed);
        Assert.Equal(LookupType.Manufacturer, service.Mutations.Single().Type);
        Assert.Equal(action == "Add" ? 2 : 1, service.Mutations.Single().Id);
        Assert.Null(vm.SelectedLookupValue);
        Assert.Null(vm.EditName);
        Assert.Equal("1/72", vm.LookupValues.Single().Name);
        Assert.Equal("New scale draft", vm.NewName);
        Assert.Equal("Ready", vm.StatusText);
        Assert.False(vm.IsBusy);
        Assert.Equal(action == "Add" ? 2 : action == "Deactivate" ? 0 : 1, vm.LookupTypes[0].ActiveCount);
        Assert.Equal(action == "Deactivate" ? 1 : 0, vm.LookupTypes[0].InactiveCount);
        Assert.Equal("1/72", service.Values[LookupType.Scale].Single().Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RefreshDuringMutation_WaitsForCommit_AndReadsTheUpdatedValue(bool switchAwayAndBack)
    {
        var service = new Lookups();
        var delayed = new TaskCompletionSource();
        service.BeforeMutation = () => delayed.Task;
        var vm = new LookupsViewModel(service, new Dialogs());
        await vm.InitializeAsync();
        vm.SelectedLookupValue = vm.LookupValues.Single();
        var save = vm.DeactivateSelectedCommand.ExecuteAsync(null);
        if (switchAwayAndBack)
        {
            vm.SelectedLookupType = vm.LookupTypes[1];
            vm.SelectedLookupType = vm.LookupTypes[0];
        }
        var refresh = vm.RefreshCommand.ExecuteAsync(null);
        Assert.False(refresh.IsCompleted);
        delayed.SetResult();
        await Task.WhenAll(save, refresh);
        Assert.False(vm.LookupValues.Single().IsActive);
        if (switchAwayAndBack) Assert.Null(vm.SelectedLookupValue);
        else
        {
            Assert.False(vm.SelectedLookupValue!.IsActive);
            Assert.Equal("Inactive — existing assignments are preserved; unavailable for new selections.", vm.SelectionStatusText);
        }
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task SearchAndInactiveFilter_ApplyToLatestResponse_WithoutChangingScaleOrder()
    {
        var service = new Lookups();
        service.Values[LookupType.Scale] = [Value(1, "1/24"), Value(2, "1/35", false), Value(3, "1/72"), Value(4, "Custom")];
        var vm = new LookupsViewModel(service, new Dialogs());
        await vm.InitializeAsync();
        var delayed = new TaskCompletionSource<IReadOnlyList<LookupValueDto>>();
        service.NextList = _ => delayed.Task;
        vm.SelectedLookupType = vm.LookupTypes[1];
        vm.SearchText = " 1/ ";
        vm.ShowInactive = false;
        delayed.SetResult(service.Values[LookupType.Scale]);
        // Await an explicit refresh to observe completion deterministically.
        await vm.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(["1/24", "1/72"], vm.LookupValues.Select(value => value.Name));
        vm.ShowInactive = true;
        Assert.Equal(["1/24", "1/35", "1/72"], vm.LookupValues.Select(value => value.Name));
        vm.SelectedLookupValue = vm.LookupValues[1];
        var selected = vm.SelectedLookupValue;
        vm.EditName = "Unsaved scale name";
        vm.SearchText = "1/3";
        Assert.Same(selected, vm.SelectedLookupValue);
        Assert.Equal("Unsaved scale name", vm.EditName);
        vm.SearchText = "CUSTOM";
        Assert.Equal("Custom", vm.LookupValues.Single().Name);
        Assert.Equal("1 shown / 4 total", vm.ResultsText);
        Assert.Equal("3 active / 1 inactive", vm.SelectedLookupType.CountText);
    }

    [Fact]
    public async Task FailedMutation_PreservesDraft_AndDoesNotNotifyConsumers()
    {
        var service = new Lookups();
        var vm = new LookupsViewModel(service, new Dialogs());
        await vm.InitializeAsync();
        vm.SelectedLookupValue = vm.LookupValues.Single();
        vm.EditName = "Unsaved rename";
        service.BeforeMutation = () => throw new IOException("Storage failure");
        var notified = false;
        vm.LookupChanged += (_, _) => { notified = true; return Task.CompletedTask; };
        await vm.SaveSelectedCommand.ExecuteAsync(null);
        Assert.False(notified);
        Assert.Equal("Unsaved rename", vm.EditName);
        Assert.True(vm.HasErrorMessage);
        Assert.False(vm.IsBusy);
    }

    private static LookupValueDto Value(int id, string name, bool active = true) =>
        new(id, name, active, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);

    [Fact]
    public async Task KitFilter_RejectsOlderLookupResponse_AndPreservesCurrentSelection()
    {
        var source = new MutableKitLookupService { Manufacturers = [new(1, "Old name", true), new(2, "Other maker", true)] };
        var lookups = EditorLifecycleTests.ServiceProxy.Wrap<IKitLookupService>(source, out var proxy);
        var vm = new KitsListViewModel(new StubModelKitService(), lookups, new StubDialogService(),
            new StubExternalLinkService(), new CurrencyOptions(), new StubLocalCurrencySettingsService(), new TestTimeProvider());
        await vm.InitializeAsync();
        vm.SelectedManufacturerFilter = vm.Manufacturers[0];
        var delayed = new TaskCompletionSource<IReadOnlyList<LookupItemDto>>();
        proxy.Overrides["ListManufacturersAsync"] = (_, _) => delayed.Task;
        var oldLoad = vm.ReloadAsync();
        proxy.Overrides.Clear();
        source.Manufacturers = [new(1, "New name", false), new(2, "Other maker", true)];
        // A selection changed while loading must win over the request's old selection.
        vm.SelectedManufacturerFilter = vm.Manufacturers[1];
        var selected = vm.SelectedManufacturerFilter;
        await vm.ReloadAsync();
        delayed.SetResult([new(1, "Old name", true)]);
        await oldLoad;
        Assert.Same(selected, vm.SelectedManufacturerFilter);
        Assert.Equal(["New name", "Other maker"], vm.Manufacturers.Select(value => value.Name));
        Assert.False(vm.Manufacturers[0].IsActive);
    }

    [Fact]
    public async Task EditorLookupRefresh_CannotPublishIntoAnotherSession_EvenWhenCancellationIsIgnored()
    {
        var source = new MutableKitLookupService { Manufacturers = [new(1, "Initial", true)] };
        var lookups = EditorLifecycleTests.ServiceProxy.Wrap<IKitLookupService>(source, out var proxy);
        var vm = new KitEditViewModel(new StubModelKitService(), lookups, new StubDialogService(),
            new StubCurrencyConversionService(), new CurrencyOptions(), new StubLocalCurrencySettingsService());
        await vm.StartNewAsync();
        vm.SelectedManufacturer = vm.Manufacturers.Single();
        var delayed = new TaskCompletionSource<IReadOnlyList<LookupItemDto>>();
        proxy.Overrides["ListManufacturersAsync"] = (_, _) => delayed.Task;
        var oldRefresh = vm.RefreshLookupsAsync();
        vm.EndSession();
        proxy.Overrides.Clear();
        source.Manufacturers = [new(2, "Current session", true)];
        await vm.StartNewAsync();
        delayed.SetResult([new(1, "Obsolete session", false)]);
        await oldRefresh;
        Assert.Equal("Current session", vm.Manufacturers.Single().Name);
        Assert.False(vm.IsDirty);
        Assert.False(vm.IsBusy);
    }

    private sealed class Lookups : ILookupManagementService
    {
        public Dictionary<LookupType, List<LookupValueDto>> Values { get; } = new()
        {
            [LookupType.Manufacturer] = [Value(1, "Maker")],
            [LookupType.Scale] = [Value(1, "1/72")],
            [LookupType.Seller] = [Value(1, "Shop")],
            [LookupType.KitKind] = [Value(1, "Aircraft")]
        };
        public Func<LookupType, Task<IReadOnlyList<LookupValueDto>>>? NextList { get; set; }
        public Func<Task>? BeforeMutation { get; set; }
        public List<(LookupType Type, int Id)> Mutations { get; } = [];
        public Task<ScaleMergePreview?> PreviewScaleMergeAsync(LookupValueDto source, LookupValueDto target,
            CancellationToken cancellationToken = default) => Task.FromResult<ScaleMergePreview?>(new(source, target, 0, 0));
        public async Task<bool> TryMergeScalesAsync(ScaleMergePreview preview, CancellationToken cancellationToken = default)
        {
            if (BeforeMutation is { } before) await before();
            Mutations.Add((LookupType.Scale, preview.Source.Id));
            return Values[LookupType.Scale].Remove(preview.Source);
        }
        public Task<IReadOnlyList<LookupValueDto>> ListAsync(LookupType type, bool activeOnly = false, CancellationToken cancellationToken = default)
        {
            if (NextList is { } next) { NextList = null; return next(type); }
            return Task.FromResult<IReadOnlyList<LookupValueDto>>(Values[type].Where(value => !activeOnly || value.IsActive).ToArray());
        }
        public async Task<SaveLookupResult> CreateAsync(LookupType type, string name, CancellationToken cancellationToken = default)
        {
            if (BeforeMutation is { } before) await before();
            var value = Value(Values[type].Max(value => value.Id) + 1, name);
            Values[type].Add(value);
            Mutations.Add((type, value.Id));
            return SaveLookupResult.Success(value);
        }
        public async Task<SaveLookupResult> UpdateAsync(LookupType type, int id, string name, CancellationToken cancellationToken = default)
        {
            if (BeforeMutation is { } before) await before();
            var index = Values[type].FindIndex(value => value.Id == id);
            Values[type][index] = Values[type][index] with { Name = name };
            Mutations.Add((type, id));
            return SaveLookupResult.Success(Values[type][index]);
        }
        public async Task<SetLookupActiveResult> SetActiveAsync(LookupType type, int id, bool isActive, CancellationToken cancellationToken = default)
        {
            if (BeforeMutation is { } before) await before();
            var index = Values[type].FindIndex(value => value.Id == id);
            Values[type][index] = Values[type][index] with { IsActive = isActive };
            Mutations.Add((type, id));
            return SetLookupActiveResult.Success(Values[type][index]);
        }
    }

    private sealed class Dialogs : IUserDialogService
    {
        public Task<bool> Confirmation { get; init; } = Task.FromResult(true);
        public List<string> Errors { get; } = [];
        public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Cancel") => Confirmation;
        public Task ShowErrorAsync(string title, string message) { Errors.Add(title); return Task.CompletedTask; }
    }
}
