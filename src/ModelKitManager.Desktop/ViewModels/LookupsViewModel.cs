using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class LookupsViewModel : PageViewModelBase
{
    private readonly IUserDialogService _dialogs;
    private readonly ILookupManagementService _lookups;
    private bool _isInitialized;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private bool showInactive = true;

    [ObservableProperty]
    private LookupTypeOptionViewModel? selectedLookupType;

    [ObservableProperty]
    private LookupValueRowViewModel? selectedLookupValue;

    [ObservableProperty]
    private string? newName;

    [ObservableProperty]
    private string? editName;

    [ObservableProperty]
    private string statusText = "Ready";

    [ObservableProperty]
    private string? errorMessage;

    public LookupsViewModel(
        ILookupManagementService lookups,
        IUserDialogService dialogs)
        : base("Lookups", "Reference data")
    {
        _lookups = lookups;
        _dialogs = dialogs;

        LookupTypes = new ObservableCollection<LookupTypeOptionViewModel>
        {
            new(LookupType.Manufacturer, "Manufacturers", "Manufacturer", "Brands and kit makers"),
            new(LookupType.Scale, "Scales", "Scale", "Common modeling scales"),
            new(LookupType.Seller, "Sellers", "Seller", "Shops, marketplaces, and private sellers"),
            new(LookupType.KitKind, "Kit Types / Kinds", "Kit type / kind", "Kit categories such as aircraft, armor, and figures")
        };

        SelectedLookupType = LookupTypes[0];
    }

    public ObservableCollection<LookupTypeOptionViewModel> LookupTypes { get; }

    public ObservableCollection<LookupValueRowViewModel> LookupValues { get; } = new();

    public bool HasLookupValues => LookupValues.Count > 0;

    public bool HasNoLookupValues => LookupValues.Count == 0 && !IsBusy;

    public bool HasSelectedLookupValue => SelectedLookupValue is not null;

    public bool CanDeactivateSelected => SelectedLookupValue?.IsActive == true;

    public bool CanReactivateSelected => SelectedLookupValue?.IsActive == false;

    public bool HasErrorMessage => !string.IsNullOrWhiteSpace(ErrorMessage);

    public string AddButtonText => SelectedLookupType is null
        ? "Add"
        : $"Add {SelectedLookupType.SingularName}";

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_isInitialized)
        {
            return;
        }

        _isInitialized = true;
        await LoadSelectedLookupTypeAsync(cancellationToken);
    }

    [RelayCommand]
    private Task RefreshAsync(CancellationToken cancellationToken)
    {
        return LoadSelectedLookupTypeAsync(cancellationToken);
    }

    [RelayCommand]
    private async Task AddAsync(CancellationToken cancellationToken)
    {
        if (SelectedLookupType is null)
        {
            return;
        }

        ClearMessages();
        IsBusy = true;
        StatusText = $"Adding {SelectedLookupType.SingularName.ToLower(CultureInfo.CurrentCulture)}";

        try
        {
            var result = await _lookups.CreateAsync(
                SelectedLookupType.LookupType,
                NewName ?? string.Empty,
                cancellationToken);

            if (!result.Succeeded)
            {
                HandleSaveFailure(result);
                StatusText = "Could not add value";
                return;
            }

            NewName = null;
            await LoadSelectedLookupTypeAsync(cancellationToken, result.Lookup?.Id);
            StatusText = $"Added {result.Lookup?.Name}";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = "Could not add lookup value.";
            StatusText = "Could not add value";
            await _dialogs.ShowErrorAsync("Could not add value", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SaveSelectedAsync(CancellationToken cancellationToken)
    {
        if (SelectedLookupType is null || SelectedLookupValue is null)
        {
            return;
        }

        var selectedId = SelectedLookupValue.Id;
        ClearMessages();
        IsBusy = true;
        StatusText = $"Saving {SelectedLookupType.SingularName.ToLower(CultureInfo.CurrentCulture)}";

        try
        {
            var result = await _lookups.UpdateAsync(
                SelectedLookupType.LookupType,
                selectedId,
                EditName ?? string.Empty,
                cancellationToken);

            if (!result.Succeeded)
            {
                HandleSaveFailure(result);
                StatusText = "Could not save value";
                return;
            }

            await LoadSelectedLookupTypeAsync(cancellationToken, selectedId);
            StatusText = $"Saved {result.Lookup?.Name}";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = "Could not save lookup value.";
            StatusText = "Could not save value";
            await _dialogs.ShowErrorAsync("Could not save value", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task DeactivateSelectedAsync(CancellationToken cancellationToken)
    {
        return SetSelectedActiveAsync(false, cancellationToken);
    }

    [RelayCommand]
    private Task ReactivateSelectedAsync(CancellationToken cancellationToken)
    {
        return SetSelectedActiveAsync(true, cancellationToken);
    }

    [RelayCommand]
    private void ClearSelection()
    {
        SelectedLookupValue = null;
    }

    private async Task SetSelectedActiveAsync(
        bool isActive,
        CancellationToken cancellationToken)
    {
        if (SelectedLookupType is null || SelectedLookupValue is null)
        {
            return;
        }

        var selected = SelectedLookupValue;
        var action = isActive ? "Reactivate" : "Deactivate";
        var message = isActive
            ? $"Reactivate \"{selected.Name}\"? It will appear in kit selections again."
            : $"Deactivate \"{selected.Name}\"? Existing kits will keep this value, but it will not appear for new kit selections while inactive.";

        var confirmed = await _dialogs.ConfirmAsync(
            $"{action} {SelectedLookupType.SingularName}",
            message,
            action);

        if (!confirmed)
        {
            return;
        }

        ClearMessages();
        IsBusy = true;
        StatusText = $"{action} {selected.Name}";

        try
        {
            var result = await _lookups.SetActiveAsync(
                SelectedLookupType.LookupType,
                selected.Id,
                isActive,
                cancellationToken);

            if (!result.Succeeded)
            {
                ErrorMessage = "The selected value no longer exists.";
                StatusText = "Could not update value";
                return;
            }

            await LoadSelectedLookupTypeAsync(cancellationToken, selected.Id);
            StatusText = isActive
                ? $"Reactivated {selected.Name}"
                : $"Deactivated {selected.Name}";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = "Could not update lookup value.";
            StatusText = "Could not update value";
            await _dialogs.ShowErrorAsync("Could not update value", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadSelectedLookupTypeAsync(
        CancellationToken cancellationToken,
        int? selectedId = null)
    {
        if (SelectedLookupType is null)
        {
            return;
        }

        var lookupType = SelectedLookupType;
        var idToSelect = selectedId ?? SelectedLookupValue?.Id;

        IsBusy = true;
        StatusText = $"Loading {lookupType.DisplayName.ToLower(CultureInfo.CurrentCulture)}";

        try
        {
            ClearMessages();

            var allValues = await _lookups.ListAsync(lookupType.LookupType, false, cancellationToken);

            await RefreshCountsAsync(lookupType, allValues, cancellationToken);
            ReplaceLookupValues(allValues, idToSelect);

            StatusText = "Ready";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = "Could not load lookup values.";
            StatusText = "Could not load values";
            await _dialogs.ShowErrorAsync("Could not load lookup values", ex.Message);
        }
        finally
        {
            IsBusy = false;
            OnLookupValuesChanged();
        }
    }

    private async Task RefreshCountsAsync(
        LookupTypeOptionViewModel loadedType,
        IReadOnlyList<LookupValueDto> loadedValues,
        CancellationToken cancellationToken)
    {
        foreach (var lookupType in LookupTypes)
        {
            var values = lookupType == loadedType
                ? loadedValues
                : await _lookups.ListAsync(lookupType.LookupType, false, cancellationToken);

            lookupType.ActiveCount = values.Count(value => value.IsActive);
            lookupType.InactiveCount = values.Count(value => !value.IsActive);
        }
    }

    private void ReplaceLookupValues(
        IReadOnlyList<LookupValueDto> values,
        int? selectedId)
    {
        LookupValues.Clear();

        foreach (var value in values.Where(value => ShowInactive || value.IsActive))
        {
            LookupValues.Add(new LookupValueRowViewModel(value));
        }

        SelectedLookupValue = selectedId.HasValue
            ? LookupValues.FirstOrDefault(value => value.Id == selectedId.Value)
            : null;

        OnLookupValuesChanged();
    }

    private void HandleSaveFailure(SaveLookupResult result)
    {
        ErrorMessage = result.NotFound
            ? "The selected value no longer exists."
            : string.Join(" ", result.Validation.Errors.Select(error => error.Message));
    }

    private void ClearMessages()
    {
        ErrorMessage = null;
    }

    private void OnLookupValuesChanged()
    {
        OnPropertyChanged(nameof(HasLookupValues));
        OnPropertyChanged(nameof(HasNoLookupValues));
    }

    private void OnSelectedLookupStateChanged()
    {
        OnPropertyChanged(nameof(HasSelectedLookupValue));
        OnPropertyChanged(nameof(CanDeactivateSelected));
        OnPropertyChanged(nameof(CanReactivateSelected));
    }

    partial void OnSelectedLookupTypeChanged(LookupTypeOptionViewModel? value)
    {
        SelectedLookupValue = null;
        NewName = null;
        ErrorMessage = null;
        OnPropertyChanged(nameof(AddButtonText));

        if (_isInitialized)
        {
            _ = LoadSelectedLookupTypeAsync(CancellationToken.None);
        }
    }

    partial void OnSelectedLookupValueChanged(LookupValueRowViewModel? value)
    {
        EditName = value?.Name;
        OnSelectedLookupStateChanged();
    }

    partial void OnShowInactiveChanged(bool value)
    {
        if (_isInitialized)
        {
            _ = LoadSelectedLookupTypeAsync(CancellationToken.None);
        }
    }

    partial void OnErrorMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasErrorMessage));
    }

    partial void OnIsBusyChanged(bool value)
    {
        OnLookupValuesChanged();
    }
}

public sealed partial class LookupTypeOptionViewModel : ViewModelBase
{
    [ObservableProperty]
    private int activeCount;

    [ObservableProperty]
    private int inactiveCount;

    public LookupTypeOptionViewModel(
        LookupType lookupType,
        string displayName,
        string singularName,
        string description)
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

    partial void OnActiveCountChanged(int value)
    {
        OnPropertyChanged(nameof(CountText));
    }

    partial void OnInactiveCountChanged(int value)
    {
        OnPropertyChanged(nameof(CountText));
    }
}

public sealed class LookupValueRowViewModel
{
    public LookupValueRowViewModel(LookupValueDto lookup)
    {
        Id = lookup.Id;
        Name = lookup.Name;
        IsActive = lookup.IsActive;
        CreatedAtText = lookup.CreatedAt.ToString("g", CultureInfo.CurrentCulture);
        UpdatedAtText = lookup.UpdatedAt.ToString("g", CultureInfo.CurrentCulture);
    }

    public int Id { get; }

    public string Name { get; }

    public bool IsActive { get; }

    public string StatusText => IsActive ? "Active" : "Inactive";

    public string CreatedAtText { get; }

    public string UpdatedAtText { get; }
}
