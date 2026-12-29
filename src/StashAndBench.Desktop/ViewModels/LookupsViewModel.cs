using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StashAndBench.Application.Lookups;
using StashAndBench.Desktop.Services;
using StashAndBench.Domain.Scales;

namespace StashAndBench.Desktop.ViewModels;

public sealed partial class LookupsViewModel : PageViewModelBase
{
    private readonly IUserDialogService _dialogs;
    private readonly ILookupManagementService _lookups;
    private bool _isInitialized;
    private bool _isLoading;
    private bool _isMutating;
    private TaskCompletionSource? _mutationCompletion;
    private long _loadVersion;
    private long _countVersion;
    private readonly Dictionary<LookupType, long> _countVersions = new();
    private CancellationTokenSource? _loadCancellation;
    private IReadOnlyList<LookupValueDto> _loadedValues = [];

    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private bool showInactive = true;
    [ObservableProperty] private string? searchText;
    [ObservableProperty] private LookupTypeOptionViewModel? selectedLookupType;
    [ObservableProperty] private LookupValueRowViewModel? selectedLookupValue;
    [ObservableProperty] private string? newName;
    [ObservableProperty] private string? editName;
    [ObservableProperty] private string statusText = "Ready";
    [ObservableProperty] private string? errorMessage;

    public LookupsViewModel(ILookupManagementService lookups, IUserDialogService dialogs)
        : base("Lookups", "Reference data")
    {
        _lookups = lookups;
        _dialogs = dialogs;
        LookupTypes = new ObservableCollection<LookupTypeOptionViewModel>
        {
            new(LookupType.Manufacturer, "Manufacturers", "Manufacturer", "Brands shared by kits, tools, and consumables"),
            new(LookupType.Scale, "Scales", "Scale", "Common modeling scales"),
            new(LookupType.Seller, "Sellers", "Seller", "Sellers shared by kits, tools, and consumables"),
            new(LookupType.KitKind, "Kit Types / Kinds", "Kit type / kind", "Kit categories such as aircraft, armor, and figures")
        };
        SelectedLookupType = LookupTypes[0];
    }

    // A completed mutation includes refreshes of its consumers, even if the user switches types.
    public event Func<LookupType, ScaleMergePreview?, Task>? LookupChanged;

    public ObservableCollection<LookupTypeOptionViewModel> LookupTypes { get; }
    public ObservableCollection<LookupValueRowViewModel> LookupValues { get; } = new();
    public bool HasLookupValues => LookupValues.Count > 0;
    public bool HasNoLookupValues => LookupValues.Count == 0 && !IsBusy;
    public bool HasSelectedLookupValue => IsOwnedRow(SelectedLookupValue);
    public bool CanAdd => !IsBusy && SelectedLookupType is not null;
    public bool CanEditSelected => !IsBusy && HasSelectedLookupValue;
    public bool CanDeactivateSelected => HasSelectedLookupValue && SelectedLookupValue!.IsActive;
    public bool CanReactivateSelected => HasSelectedLookupValue && !SelectedLookupValue!.IsActive;
    private LookupValueDto? MergeSource =>
        SelectedLookupValue is { LookupType: LookupType.Scale, IsActive: true } row && IsOwnedRow(row)
            && ModelScaleParser.AlternateName(row.Name) is { } alternate
            ? _loadedValues.FirstOrDefault(value => value.Name == alternate) : null;
    public bool HasEquivalentScale => MergeSource is not null;
    public bool CanMergeScales => !IsBusy && HasEquivalentScale && EditName == SelectedLookupValue?.Name;
    public string MergeButtonText => MergeSource is { } source ? $"Merge {source.Name} into {SelectedLookupValue!.Name}" : string.Empty;
    public bool HasErrorMessage => !string.IsNullOrWhiteSpace(ErrorMessage);
    public string AddButtonText => SelectedLookupType is null ? "Add" : $"Add {SelectedLookupType.SingularName}";
    public string SelectionStatusText => SelectedLookupValue is null ? "Select a value to edit."
        : SelectedLookupValue.IsActive ? "Active — available for new selections."
        : "Inactive — existing assignments are preserved; unavailable for new selections.";
    public string ResultsText => $"{LookupValues.Count} shown / {_loadedValues.Count} total";

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_isInitialized) return;
        _isInitialized = true;
        await LoadSelectedLookupTypeAsync(cancellationToken);
    }

    [RelayCommand]
    private Task RefreshAsync(CancellationToken cancellationToken) => LoadSelectedLookupTypeAsync(cancellationToken);

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private async Task AddAsync(CancellationToken cancellationToken)
    {
        if (!CanAdd || SelectedLookupType is not { } type) return;
        var name = NewName ?? string.Empty;
        await SaveValueAsync(type, null, () => _lookups.CreateAsync(type.LookupType, name, cancellationToken),
            "Added", cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanEditSelected))]
    private async Task SaveSelectedAsync(CancellationToken cancellationToken)
    {
        if (!CanEditSelected || SelectedLookupType is not { } type || SelectedLookupValue is not { } row) return;
        var name = EditName ?? string.Empty;
        await SaveValueAsync(type, row, () => _lookups.UpdateAsync(type.LookupType, row.Id, name, cancellationToken),
            "Saved", cancellationToken);
    }

    private async Task SaveValueAsync(LookupTypeOptionViewModel type, LookupValueRowViewModel? row,
        Func<Task<SaveLookupResult>> save, string action, CancellationToken cancellationToken)
    {
        var version = _loadVersion;
        SetMutating(true);
        ErrorMessage = null;
        StatusText = row is null ? "Adding value" : "Saving value";
        try
        {
            var result = await save();
            if (!result.Succeeded)
            {
                if (!IsCurrent(version, type, cancellationToken)) return;
                ErrorMessage = result.NotFound ? "The selected value no longer exists."
                    : string.Join(" ", result.Validation.Errors.Select(error => error.Message));
                StatusText = "Could not save value";
                return;
            }

            await Task.WhenAll(NotifyLookupChangedAsync(type.LookupType), RefreshChangedCountAsync(type.LookupType));
            if (!IsCurrent(version, type, cancellationToken) || (row is not null && !ReferenceEquals(row, SelectedLookupValue))) return;
            if (row is null) NewName = null;
            if (await LoadSelectedLookupTypeAsync(cancellationToken, result.Lookup?.Id, mutationReload: true))
                StatusText = $"{action} {result.Lookup?.Name}";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!IsCurrent(version, type, cancellationToken)) return;
            ErrorMessage = "Could not save lookup value.";
            StatusText = "Could not save value";
            await _dialogs.ShowErrorAsync("Could not save value", "The lookup value could not be saved or refreshed. Try again.", ex);
        }
        finally { SetMutating(false); }
    }

    [RelayCommand(CanExecute = nameof(CanEditSelected))]
    private Task DeactivateSelectedAsync(CancellationToken cancellationToken) => SetSelectedActiveAsync(false, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanEditSelected))]
    private Task ReactivateSelectedAsync(CancellationToken cancellationToken) => SetSelectedActiveAsync(true, cancellationToken);

    [RelayCommand]
    private void ClearSelection() => SelectedLookupValue = null;

    private async Task SetSelectedActiveAsync(bool isActive, CancellationToken cancellationToken)
    {
        if (!CanEditSelected || SelectedLookupType is not { } type || SelectedLookupValue is not { } row || row.IsActive == isActive) return;
        var version = _loadVersion;
        var action = isActive ? "Reactivate" : "Deactivate";
        SetMutating(true);
        try
        {
            var message = isActive
                ? $"Reactivate \"{row.Name}\"? It will appear in new selections again."
                : $"Deactivate \"{row.Name}\"? Existing assignments and filters will keep this value, but it will not be offered for new selections while inactive.";
            var confirmed = await _dialogs.ConfirmAsync($"{action} {type.SingularName}", message, action);
            if (!confirmed || !IsCurrent(version, type, cancellationToken) || !ReferenceEquals(row, SelectedLookupValue)) return;

            ErrorMessage = null;
            StatusText = $"{action} {row.Name}";
            var result = await _lookups.SetActiveAsync(type.LookupType, row.Id, isActive, cancellationToken);
            if (!result.Succeeded)
            {
                if (!IsCurrent(version, type, cancellationToken)) return;
                ErrorMessage = "The selected value no longer exists.";
                StatusText = "Could not update value";
                return;
            }

            await Task.WhenAll(NotifyLookupChangedAsync(type.LookupType), RefreshChangedCountAsync(type.LookupType));
            if (!IsCurrent(version, type, cancellationToken) || !ReferenceEquals(row, SelectedLookupValue)) return;
            if (await LoadSelectedLookupTypeAsync(cancellationToken, row.Id, mutationReload: true))
                StatusText = $"{(isActive ? "Reactivated" : "Deactivated")} {row.Name}";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!IsCurrent(version, type, cancellationToken)) return;
            ErrorMessage = "Could not update lookup value.";
            StatusText = "Could not update value";
            await _dialogs.ShowErrorAsync("Could not update value", "The lookup value could not be updated or refreshed. Try again.", ex);
        }
        finally { SetMutating(false); }
    }

    [RelayCommand(CanExecute = nameof(CanMergeScales))]
    private async Task MergeScalesAsync(CancellationToken cancellationToken)
    {
        if (!CanMergeScales || SelectedLookupType is not { } type || SelectedLookupValue is not { } row
            || MergeSource is not { } source) return;
        var version = _loadVersion;
        bool StillSelected() => IsCurrent(version, type, cancellationToken)
            && ReferenceEquals(row, SelectedLookupValue) && EditName == row.Name;
        var committed = false;
        SetMutating(true);
        ErrorMessage = null;
        try
        {
            var preview = await _lookups.PreviewScaleMergeAsync(source, row.Value, cancellationToken);
            if (!StillSelected()) return;
            if (preview is not null)
            {
                var kits = preview.KitCount == 1 ? "1 kit" : $"{preview.KitCount} kits";
                var trash = preview.TrashedCount == 0 ? "" : $", including {preview.TrashedCount} in Trash,";
                var message = preview.KitCount == 0
                    ? $"No kits use {source.Name}. Permanently delete {source.Name} and keep {row.Name}?"
                    : $"Move {kits}{trash} from {source.Name} to {row.Name} and permanently delete {source.Name}?";
                if (!await _dialogs.ConfirmAsync("Merge scales", message, "Merge") || !StillSelected()) return;
                committed = await _lookups.TryMergeScalesAsync(preview, cancellationToken);
            }
            if (!committed)
            {
                if (StillSelected())
                    ErrorMessage = "Could not merge scales. Wait for any import to finish, then refresh and check the scales and kit counts.";
                return;
            }

            // A committed deletion must survive selection changes and failed consumer refreshes.
            if (ReferenceEquals(type, SelectedLookupType))
            {
                _loadedValues = _loadedValues.Where(value => value.Id != source.Id).ToArray();
                ApplyFilter(SelectedLookupValue?.Id == source.Id ? row.Id : SelectedLookupValue?.Id);
            }
            await Task.WhenAll(NotifyLookupChangedAsync(LookupType.Scale, preview), RefreshChangedCountAsync(LookupType.Scale));
            if (StillSelected()) StatusText = $"Merged {source.Name} into {row.Name}";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!committed && !StillSelected()) return;
            var message = committed ? "The scales were merged. Refresh to see the changes."
                : "The scale merge could not be confirmed. Refresh before trying again.";
            if (StillSelected()) ErrorMessage = message;
            await _dialogs.ShowErrorAsync("Merge scales", message, ex);
        }
        finally { SetMutating(false); }
    }

    private async Task NotifyLookupChangedAsync(LookupType type, ScaleMergePreview? merge = null)
    {
        if (LookupChanged is { } handlers)
            await Task.WhenAll(handlers.GetInvocationList().Cast<Func<LookupType, ScaleMergePreview?, Task>>()
                .Select(handler => handler(type, merge)));
    }

    private async Task RefreshChangedCountAsync(LookupType type)
    {
        var version = ++_countVersion;
        _countVersions[type] = version;
        var values = await _lookups.ListAsync(type);
        if (_countVersions[type] != version) return;
        var option = LookupTypes.Single(option => option.LookupType == type);
        option.ActiveCount = values.Count(value => value.IsActive);
        option.InactiveCount = values.Count(value => !value.IsActive);
    }

    private bool IsCurrent(long version, LookupTypeOptionViewModel type, CancellationToken token) =>
        version == _loadVersion && ReferenceEquals(type, SelectedLookupType) && !token.IsCancellationRequested;

    private bool IsOwnedRow(LookupValueRowViewModel? row) => row is not null
        && row.LookupType == SelectedLookupType?.LookupType && LookupValues.Contains(row);

    private async Task<bool> LoadSelectedLookupTypeAsync(CancellationToken cancellationToken, int? selectedId = null,
        bool mutationReload = false)
    {
        _loadCancellation?.Cancel();
        var version = ++_loadVersion;
        if (SelectedLookupType is not { } type) return false;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _loadCancellation = cancellation;
        var token = cancellation.Token;
        var idToSelect = selectedId ?? (IsOwnedRow(SelectedLookupValue) ? SelectedLookupValue!.Id : (int?)null);
        _isLoading = true;
        UpdateBusy();
        ErrorMessage = null;
        StatusText = $"Loading {type.DisplayName.ToLower(CultureInfo.CurrentCulture)}";
        try
        {
            if (!mutationReload && _mutationCompletion is { } mutation)
                await mutation.Task.WaitAsync(token);
            if (!IsCurrent(version, type, token)) return false;
            var loaded = new Dictionary<LookupType, IReadOnlyList<LookupValueDto>>();
            var countVersions = new Dictionary<LookupType, long>();
            foreach (var option in LookupTypes.OrderByDescending(option => option == type))
            {
                countVersions[option.LookupType] = ++_countVersion;
                _countVersions[option.LookupType] = _countVersion;
                loaded[option.LookupType] = await _lookups.ListAsync(option.LookupType, false, token);
                if (!IsCurrent(version, type, token)) return false;
            }
            foreach (var option in LookupTypes)
            {
                if (_countVersions[option.LookupType] != countVersions[option.LookupType]) continue;
                option.ActiveCount = loaded[option.LookupType].Count(value => value.IsActive);
                option.InactiveCount = loaded[option.LookupType].Count(value => !value.IsActive);
            }
            _loadedValues = loaded[type.LookupType];
            ApplyFilter(idToSelect);
            StatusText = "Ready";
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            if (!IsCurrent(version, type, token)) return false;
            ErrorMessage = "Could not load lookup values.";
            StatusText = "Could not load values";
            await _dialogs.ShowErrorAsync("Could not load lookup values", "Lookup values could not be loaded. Try again.", ex);
            return false;
        }
        finally
        {
            if (version == _loadVersion)
            {
                _loadCancellation = null;
                _isLoading = false;
                UpdateBusy();
            }
        }
    }

    private void ApplyFilter(int? selectedId)
    {
        var search = SearchText?.Trim();
        var previous = LookupValues.ToDictionary(value => value.Id);
        var selection = SelectedLookupValue;
        var draftName = EditName;
        LookupValues.Clear();
        if (SelectedLookupType is { } type)
            foreach (var value in _loadedValues.Where(value => (ShowInactive || value.IsActive)
                && (string.IsNullOrEmpty(search) || value.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase))))
                LookupValues.Add(previous.TryGetValue(value.Id, out var row) && row.Value == value
                    ? row : new LookupValueRowViewModel(type.LookupType, value));
        SelectedLookupValue = LookupValues.FirstOrDefault(value => value.Id == selectedId);
        if (selection is not null && ReferenceEquals(selection, SelectedLookupValue)) EditName = draftName;
        OnLookupValuesChanged();
    }

    private void SetMutating(bool value)
    {
        _isMutating = value;
        if (value) _mutationCompletion = new TaskCompletionSource();
        else
        {
            var completion = _mutationCompletion;
            _mutationCompletion = null;
            completion?.TrySetResult();
        }
        UpdateBusy();
    }
    private void UpdateBusy() => IsBusy = _isLoading || _isMutating;

    private void OnLookupValuesChanged()
    {
        OnPropertyChanged(nameof(HasLookupValues));
        OnPropertyChanged(nameof(HasNoLookupValues));
        OnPropertyChanged(nameof(ResultsText));
    }

    private void NotifyActions()
    {
        OnPropertyChanged(nameof(HasSelectedLookupValue));
        OnPropertyChanged(nameof(CanAdd));
        OnPropertyChanged(nameof(CanEditSelected));
        OnPropertyChanged(nameof(CanDeactivateSelected));
        OnPropertyChanged(nameof(CanReactivateSelected));
        OnPropertyChanged(nameof(HasEquivalentScale));
        OnPropertyChanged(nameof(MergeButtonText));
        MergeScalesCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(SelectionStatusText));
        AddCommand.NotifyCanExecuteChanged();
        SaveSelectedCommand.NotifyCanExecuteChanged();
        DeactivateSelectedCommand.NotifyCanExecuteChanged();
        ReactivateSelectedCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedLookupTypeChanged(LookupTypeOptionViewModel? value)
    {
        ++_loadVersion;
        _loadCancellation?.Cancel();
        _loadCancellation = null;
        _isLoading = false;
        UpdateBusy();
        _loadedValues = [];
        LookupValues.Clear();
        SelectedLookupValue = null;
        NewName = null;
        ErrorMessage = null;
        OnPropertyChanged(nameof(AddButtonText));
        OnLookupValuesChanged();
        NotifyActions();
        if (_isInitialized) _ = LoadSelectedLookupTypeAsync(CancellationToken.None);
    }

    partial void OnSelectedLookupValueChanged(LookupValueRowViewModel? value)
    {
        if (value is not null && !IsOwnedRow(value)) { SelectedLookupValue = null; return; }
        EditName = value?.Name;
        NotifyActions();
    }

    partial void OnShowInactiveChanged(bool value) => ApplyFilter(SelectedLookupValue?.Id);
    partial void OnEditNameChanged(string? value) => MergeScalesCommand.NotifyCanExecuteChanged();
    partial void OnSearchTextChanged(string? value) => ApplyFilter(SelectedLookupValue?.Id);
    partial void OnErrorMessageChanged(string? value) => OnPropertyChanged(nameof(HasErrorMessage));
    partial void OnIsBusyChanged(bool value) { OnLookupValuesChanged(); NotifyActions(); }
}

public sealed partial class LookupTypeOptionViewModel : ViewModelBase
{
    [ObservableProperty] private int activeCount;
    [ObservableProperty] private int inactiveCount;
    public LookupTypeOptionViewModel(LookupType lookupType, string displayName, string singularName, string description)
    {
        LookupType = lookupType;
        DisplayName = displayName;
        SingularName = singularName;
        Description = description;
    }
    public LookupType LookupType { get; }
    public string DisplayName { get; }
    public string SingularName { get; }
    public string Description { get; }
    public string CountText => $"{ActiveCount} active / {InactiveCount} inactive";
    partial void OnActiveCountChanged(int value) => OnPropertyChanged(nameof(CountText));
    partial void OnInactiveCountChanged(int value) => OnPropertyChanged(nameof(CountText));
}

public sealed class LookupValueRowViewModel
{
    public LookupValueRowViewModel(LookupType lookupType, LookupValueDto lookup)
    {
        Value = lookup;
        LookupType = lookupType;
        Id = lookup.Id;
        Name = lookup.Name;
        IsActive = lookup.IsActive;
        CreatedAtText = lookup.CreatedAt.ToString("g", CultureInfo.CurrentCulture);
        UpdatedAtText = lookup.UpdatedAt.ToString("g", CultureInfo.CurrentCulture);
    }
    internal LookupValueDto Value { get; }
    public LookupType LookupType { get; }
    public int Id { get; }
    public string Name { get; }
    public bool IsActive { get; }
    public string StatusText => IsActive ? "Active" : "Inactive";
    public string CreatedAtText { get; }
    public string UpdatedAtText { get; }
}
