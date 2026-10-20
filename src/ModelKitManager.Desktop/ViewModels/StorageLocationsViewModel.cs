using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class StorageLocationsViewModel : PageViewModelBase
{
    private readonly IWorkshopLookupService _lookups;
    private readonly IUserDialogService _dialogs;
    private IReadOnlyList<WorkshopLookupValueDto> _snapshot = [];
    private bool _publishing;

    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private bool returnsToEditor;
    [ObservableProperty] private string? searchText;
    [ObservableProperty] private WorkshopLookupValueDto? selectedLocation;
    [ObservableProperty] private string name = string.Empty;
    [ObservableProperty] private string? description;
    [ObservableProperty] private string sortOrderText = "0";
    [ObservableProperty] private bool isActive = true;
    [ObservableProperty] private string statusText = "Ready";
    [ObservableProperty] private string? nameValidationMessage;
    [ObservableProperty] private string? descriptionValidationMessage;
    [ObservableProperty] private string? sortOrderValidationMessage;
    [ObservableProperty] private string? formValidationMessage;

    public StorageLocationsViewModel(IWorkshopLookupService lookups, IUserDialogService dialogs)
        : base("Storage Locations", "Shared Workshop reference data")
    {
        _lookups = lookups;
        _dialogs = dialogs;
    }

    public event EventHandler? CloseRequested;
    public event Func<Task>? LocationsChanged;
    public ObservableCollection<WorkshopLookupValueDto> Locations { get; } = new();
    public bool IsEditingEnabled => !IsBusy;
    public bool IsEditMode => SelectedLocation is not null;
    public bool HasLocations => Locations.Count > 0;
    public bool HasNoLocations => !HasLocations && !IsBusy;
    public string SaveButtonText => IsEditMode ? "Save location" : "Add location";
    public string CloseButtonText => ReturnsToEditor ? "Return to editor" : "Back to tools";
    public bool HasNameValidationMessage => !string.IsNullOrWhiteSpace(NameValidationMessage);
    public bool HasDescriptionValidationMessage => !string.IsNullOrWhiteSpace(DescriptionValidationMessage);
    public bool HasSortOrderValidationMessage => !string.IsNullOrWhiteSpace(SortOrderValidationMessage);
    public bool HasFormValidationMessage => !string.IsNullOrWhiteSpace(FormValidationMessage);

    public async Task<bool> InitializeAsync(bool returnToEditor = false, int? selectedId = null,
        CancellationToken cancellationToken = default)
    {
        if (IsBusy) return false;
        IsBusy = true;
        try
        {
            var values = await _lookups.ListAsync(WorkshopLookupType.StorageLocation, false, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            ReturnsToEditor = returnToEditor;
            SearchText = null;
            _snapshot = values;
            Publish(selectedId);
            StatusText = "Ready";
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            await _dialogs.ShowErrorAsync("Could not load locations", "Storage locations could not be loaded.", ex);
            return false;
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanWork))]
    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        if (IsBusy) return;
        IsBusy = true;
        try { await ReloadAsync(SelectedLocation?.Id, cancellationToken); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            await _dialogs.ShowErrorAsync("Could not load locations", "Storage locations could not be loaded.", ex);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanWork))]
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        if (IsBusy || !TryCreateSaveValue(out var value)) return;
        var id = SelectedLocation?.Id;
        IsBusy = true;
        StatusText = "Saving location";
        try
        {
            var result = id.HasValue
                ? await _lookups.UpdateAsync(WorkshopLookupType.StorageLocation, id.Value, value, cancellationToken)
                : await _lookups.CreateAsync(WorkshopLookupType.StorageLocation, value, cancellationToken);
            if (!result.IsSuccess)
            {
                if (result.IsMissing) FormValidationMessage = "The selected location no longer exists.";
                foreach (var error in result.Validation.Errors)
                {
                    if (error.Field == nameof(WorkshopLookupSaveDto.Name)) NameValidationMessage = error.Message;
                    else if (error.Field == nameof(WorkshopLookupSaveDto.Description)) DescriptionValidationMessage = error.Message;
                    else FormValidationMessage = error.Message;
                }
                StatusText = "Could not save location";
                return;
            }

            // A committed mutation must refresh consumers even if cancellation arrives afterward.
            await NotifyLocationsChangedAsync();
            SearchText = null;
            await ReloadAsync(result.Value!.Id, CancellationToken.None);
            StatusText = $"Saved {result.Value.Name}";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            StatusText = "Could not finish saving location";
            await _dialogs.ShowErrorAsync("Could not finish saving location",
                "The operation could not be completed. Refresh locations to check the saved values.", ex);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private async Task DeleteAsync(CancellationToken cancellationToken)
    {
        if (IsBusy || SelectedLocation is not { } location) return;
        IsBusy = true;
        try
        {
            if (!await _dialogs.ConfirmAsync("Delete storage location",
                    $"Delete \"{location.Name}\"? This clears its assignments on tools and consumables. " +
                    "Inventory records will not be deleted. This cannot be undone.", "Delete")) return;
            cancellationToken.ThrowIfCancellationRequested();
            if (SelectedLocation?.Id != location.Id) return;
            var result = await _lookups.DeleteAsync(WorkshopLookupType.StorageLocation, location.Id, cancellationToken);
            if (result != DeleteWorkshopLookupResult.Deleted)
            {
                FormValidationMessage = result == DeleteWorkshopLookupResult.Missing
                    ? "The selected location no longer exists." : "The location could not be deleted.";
                return;
            }
            await NotifyLocationsChangedAsync();
            await ReloadAsync(null, CancellationToken.None);
            ClearEditor();
            StatusText = $"Deleted {location.Name}; inventory assignments cleared";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            await _dialogs.ShowErrorAsync("Could not finish deleting location",
                "The operation could not be completed. Refresh locations to check the saved values.", ex);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanWork))]
    private void NewLocation()
    {
        if (IsBusy) return;
        SelectedLocation = null;
        ClearEditor();
    }

    [RelayCommand(CanExecute = nameof(CanWork))]
    private void Close()
    {
        if (!IsBusy) CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private bool CanWork() => !IsBusy;
    private bool CanDelete() => !IsBusy && SelectedLocation is not null;

    private async Task NotifyLocationsChangedAsync()
    {
        if (LocationsChanged is { } changed)
            await Task.WhenAll(changed.GetInvocationList().Cast<Func<Task>>().Select(handler => handler()));
    }

    private async Task ReloadAsync(int? selectedId, CancellationToken token)
    {
        var values = await _lookups.ListAsync(WorkshopLookupType.StorageLocation, false, token);
        token.ThrowIfCancellationRequested();
        _snapshot = values;
        Publish(selectedId);
    }

    private void Publish(int? selectedId)
    {
        var search = SearchText?.Trim();
        var values = _snapshot.Where(value => string.IsNullOrEmpty(search)
            || value.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
            || value.Description?.Contains(search, StringComparison.CurrentCultureIgnoreCase) == true).ToArray();
        _publishing = true;
        try
        {
            Locations.Clear();
            foreach (var value in values) Locations.Add(value);
            SelectedLocation = Locations.FirstOrDefault(value => value.Id == selectedId);
        }
        finally { _publishing = false; }
        ApplySelection(SelectedLocation);
    }

    private bool TryCreateSaveValue(out WorkshopLookupSaveDto value)
    {
        ClearValidation();
        var trimmedName = Name.Trim();
        if (trimmedName.Length == 0) NameValidationMessage = "Name is required.";
        else if (trimmedName.Length > 100) NameValidationMessage = "Name must be 100 characters or fewer.";
        if (Description?.Trim().Length > 1000) DescriptionValidationMessage = "Description must be 1000 characters or fewer.";
        if (!int.TryParse(SortOrderText, NumberStyles.Integer, CultureInfo.CurrentCulture, out var order))
            SortOrderValidationMessage = "Sort order must be a whole number.";
        value = new WorkshopLookupSaveDto
        {
            Name = trimmedName, Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
            SortOrder = order, IsActive = IsActive
        };
        return !HasNameValidationMessage && !HasDescriptionValidationMessage && !HasSortOrderValidationMessage;
    }

    private void ClearEditor()
    {
        Name = string.Empty;
        Description = null;
        SortOrderText = "0";
        IsActive = true;
        ClearValidation();
    }

    private void ClearValidation()
    {
        NameValidationMessage = DescriptionValidationMessage = SortOrderValidationMessage = FormValidationMessage = null;
    }

    private void NotifyStateChanged()
    {
        OnPropertyChanged(nameof(IsEditMode));
        OnPropertyChanged(nameof(SaveButtonText));
        OnPropertyChanged(nameof(HasLocations));
        OnPropertyChanged(nameof(HasNoLocations));
        DeleteCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedLocationChanged(WorkshopLookupValueDto? value)
    {
        if (!_publishing) ApplySelection(value);
    }

    private void ApplySelection(WorkshopLookupValueDto? value)
    {
        if (value is null) ClearEditor();
        else
        {
            Name = value.Name;
            Description = value.Description;
            SortOrderText = value.SortOrder.ToString(CultureInfo.CurrentCulture);
            IsActive = value.IsActive;
            ClearValidation();
        }
        NotifyStateChanged();
    }

    partial void OnSearchTextChanged(string? value) => Publish(SelectedLocation?.Id);
    partial void OnReturnsToEditorChanged(bool value) => OnPropertyChanged(nameof(CloseButtonText));
    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(IsEditingEnabled));
        RefreshCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
        NewLocationCommand.NotifyCanExecuteChanged();
        CloseCommand.NotifyCanExecuteChanged();
        NotifyStateChanged();
    }
    partial void OnNameValidationMessageChanged(string? value) => OnPropertyChanged(nameof(HasNameValidationMessage));
    partial void OnDescriptionValidationMessageChanged(string? value) => OnPropertyChanged(nameof(HasDescriptionValidationMessage));
    partial void OnSortOrderValidationMessageChanged(string? value) => OnPropertyChanged(nameof(HasSortOrderValidationMessage));
    partial void OnFormValidationMessageChanged(string? value) => OnPropertyChanged(nameof(HasFormValidationMessage));
}
