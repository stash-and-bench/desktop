using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.Services;

namespace StashAndBench.Desktop.ViewModels;

public sealed partial class WorkshopLookupsViewModel : PageViewModelBase
{
    private readonly IWorkshopLookupService _lookups;
    private readonly IUserDialogService _dialogs;
    private readonly Dictionary<WorkshopLookupType, IReadOnlyList<WorkshopLookupValueDto>> _snapshots = new();
    private bool _publishing;
    private long _typeVersion;

    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private bool returnsToEditor;
    [ObservableProperty] private bool showInactive = true;
    [ObservableProperty] private string? searchText;
    [ObservableProperty] private WorkshopLookupTypeOptionViewModel selectedLookupType;
    [ObservableProperty] private WorkshopLookupValueDto? selectedValue;
    [ObservableProperty] private string? newName;
    [ObservableProperty] private string name = string.Empty;
    [ObservableProperty] private string? description;
    [ObservableProperty] private string sortOrderText = "0";
    [ObservableProperty] private bool isActive = true;
    [ObservableProperty] private string statusText = "Ready";
    [ObservableProperty] private string? nameValidationMessage;
    [ObservableProperty] private string? descriptionValidationMessage;
    [ObservableProperty] private string? sortOrderValidationMessage;
    [ObservableProperty] private string? formValidationMessage;

    public WorkshopLookupsViewModel(IWorkshopLookupService lookups, IUserDialogService dialogs)
        : base("Workshop Lookups", "Reference data for tools and consumables")
    {
        _lookups = lookups;
        _dialogs = dialogs;
        LookupTypes = new ObservableCollection<WorkshopLookupTypeOptionViewModel>
        {
            new(WorkshopLookupType.StorageLocation, "Storage Locations", "location",
                "Locations shared by tools and consumables. Deleting a location clears assignments and keeps inventory records."),
            new(WorkshopLookupType.ToolCategory, "Tool Categories", "tool category",
                "Categories for durable tools. Categories in use cannot be deleted."),
            new(WorkshopLookupType.ConsumableCategory, "Consumable Categories", "consumable category",
                "Categories for supplies and consumables. Categories in use cannot be deleted.")
        };
        selectedLookupType = LookupTypes[0];
    }

    public event EventHandler? CloseRequested;
    public event Func<WorkshopLookupType, Task>? LookupChanged;
    public ObservableCollection<WorkshopLookupTypeOptionViewModel> LookupTypes { get; }
    public ObservableCollection<WorkshopLookupValueDto> Values { get; } = new();
    public bool IsEditingEnabled => !IsBusy;
    public bool IsEditMode => SelectedValue is not null;
    public bool IsNewMode => !IsEditMode;
    public bool HasValues => Values.Count > 0;
    public bool HasNoValues => !HasValues && !IsBusy;
    public bool CanDeactivateSelected => SelectedValue is { IsActive: true };
    public bool CanReactivateSelected => SelectedValue is { IsActive: false };
    public string SaveButtonText => IsEditMode ? "Save" : AddButtonText;
    public string AddButtonText => $"Add {SelectedLookupType.SingularName}";
    public string EditorTitle => IsEditMode ? "Selected value" : "New value";
    public string CloseButtonText => ReturnsToEditor ? "Return to editor" : "Back to inventory";
    public string SelectionStatusText => SelectedValue is null ? "Enter a new value or select an existing row to edit."
        : SelectedValue.IsActive ? "Active — available for new selections."
        : "Inactive — existing assignments are preserved; unavailable for new selections.";
    public string ResultsText => $"{Values.Count} shown / {Snapshot.Count} total";
    public bool HasNameValidationMessage => !string.IsNullOrWhiteSpace(NameValidationMessage);
    public bool HasDescriptionValidationMessage => !string.IsNullOrWhiteSpace(DescriptionValidationMessage);
    public bool HasSortOrderValidationMessage => !string.IsNullOrWhiteSpace(SortOrderValidationMessage);
    public bool HasFormValidationMessage => !string.IsNullOrWhiteSpace(FormValidationMessage);
    private IReadOnlyList<WorkshopLookupValueDto> Snapshot => _snapshots.GetValueOrDefault(SelectedLookupType.LookupType) ?? [];

    public async Task<bool> InitializeAsync(bool returnToEditor = false, int? selectedId = null,
        CancellationToken cancellationToken = default, WorkshopLookupType? lookupType = null)
    {
        if (IsBusy) return false;
        IsBusy = true;
        try
        {
            await LoadSnapshotsAsync(cancellationToken);
            ReturnsToEditor = returnToEditor;
            if (lookupType.HasValue)
                SelectedLookupType = LookupTypes.Single(option => option.LookupType == lookupType);
            SearchText = null;
            // Editor excursions must show an assigned inactive location too.
            if (returnToEditor) ShowInactive = true;
            Publish(selectedId);
            StatusText = "Ready";
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            await _dialogs.ShowErrorAsync("Could not load Workshop lookups", "Workshop lookup values could not be loaded.", ex);
            return false;
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanWork))]
    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            await LoadSnapshotsAsync(cancellationToken);
            Publish(SelectedValue?.Id);
            StatusText = "Ready";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            await _dialogs.ShowErrorAsync("Could not load Workshop lookups", "Workshop lookup values could not be loaded.", ex);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanWork))]
    private Task SaveAsync(CancellationToken cancellationToken)
    {
        if (IsBusy || !TryCreateSaveValue(out var value)) return Task.CompletedTask;
        return SaveValueAsync(SelectedLookupType, SelectedValue, value, cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanWork))]
    private Task AddAsync(CancellationToken cancellationToken)
    {
        if (IsBusy) return Task.CompletedTask;
        ClearValidation();
        return SaveValueAsync(SelectedLookupType, null,
            new WorkshopLookupSaveDto { Name = NewName ?? string.Empty, IsActive = true }, cancellationToken);
    }

    private async Task SaveValueAsync(WorkshopLookupTypeOptionViewModel type, WorkshopLookupValueDto? row,
        WorkshopLookupSaveDto value, CancellationToken cancellationToken)
    {
        var version = _typeVersion;
        var selection = SelectedValue;
        IsBusy = true;
        ClearValidation();
        StatusText = "Saving value";
        try
        {
            var result = row is not null
                ? await _lookups.UpdateAsync(type.LookupType, row.Id, value, cancellationToken)
                : await _lookups.CreateAsync(type.LookupType, value, cancellationToken);
            if (!result.IsSuccess)
            {
                if (!IsCurrent(type, version) || !ReferenceEquals(selection, SelectedValue)) return;
                if (result.IsMissing) FormValidationMessage = "The selected value no longer exists.";
                foreach (var error in result.Validation.Errors)
                {
                    if (error.Field == nameof(WorkshopLookupSaveDto.Name)) NameValidationMessage = error.Message;
                    else if (error.Field == nameof(WorkshopLookupSaveDto.Description)) DescriptionValidationMessage = error.Message;
                    else FormValidationMessage = error.Message;
                }
                // Quick-add validation is also visible beside its input.
                if (row is null && HasNameValidationMessage) FormValidationMessage = NameValidationMessage;
                StatusText = "Could not save value";
                return;
            }

            // A committed mutation refreshes consumers even after cancellation or a type switch.
            await NotifyLookupChangedAsync(type.LookupType);
            await LoadSnapshotsAsync(CancellationToken.None);
            if (!IsCurrent(type, version) || !ReferenceEquals(selection, SelectedValue))
            {
                Publish(SelectedValue?.Id);
                return;
            }
            NewName = null;
            SearchText = null;
            Publish(result.Value!.Id);
            StatusText = $"Saved {result.Value.Name}";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!IsCurrent(type, version) || !ReferenceEquals(selection, SelectedValue)) return;
            StatusText = "Could not finish saving value";
            await _dialogs.ShowErrorAsync("Could not finish saving value",
                "The operation could not be completed. Refresh lookup values to check the saved values.", ex);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanEditSelected))]
    private Task DeactivateSelectedAsync(CancellationToken cancellationToken) => SetSelectedActiveAsync(false, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanEditSelected))]
    private Task ReactivateSelectedAsync(CancellationToken cancellationToken) => SetSelectedActiveAsync(true, cancellationToken);

    private async Task SetSelectedActiveAsync(bool active, CancellationToken cancellationToken)
    {
        if (!CanEditSelected() || SelectedValue is not { } row || row.IsActive == active) return;
        var type = SelectedLookupType;
        var version = _typeVersion;
        var action = active ? "Reactivate" : "Deactivate";
        IsBusy = true;
        try
        {
            var message = active ? $"Reactivate \"{row.Name}\"? It will appear in new selections again."
                : $"Deactivate \"{row.Name}\"? Existing assignments and filters will keep this value, but it will not be offered for new selections while inactive.";
            if (!await _dialogs.ConfirmAsync($"{action} {type.SingularName}", message, action)
                || !IsCurrent(type, version) || !ReferenceEquals(row, SelectedValue)) return;
            cancellationToken.ThrowIfCancellationRequested();
            await SaveValueAsync(type, row, new WorkshopLookupSaveDto
            {
                Name = row.Name, Description = row.Description, SortOrder = row.SortOrder, IsActive = active
            }, cancellationToken);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!IsCurrent(type, version) || !ReferenceEquals(row, SelectedValue)) return;
            await _dialogs.ShowErrorAsync("Could not update value", "The lookup value could not be updated. Try again.", ex);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanEditSelected))]
    private async Task DeleteAsync(CancellationToken cancellationToken)
    {
        if (!CanEditSelected() || SelectedValue is not { } row) return;
        var type = SelectedLookupType;
        var version = _typeVersion;
        IsBusy = true;
        ClearValidation();
        try
        {
            var message = type.LookupType == WorkshopLookupType.StorageLocation
                ? $"Delete \"{row.Name}\"? This clears its assignments on tools and consumables. Inventory records will not be deleted. This cannot be undone."
                : $"Delete \"{row.Name}\"? Categories in use cannot be deleted. This cannot be undone.";
            if (!await _dialogs.ConfirmAsync($"Delete {type.SingularName}", message, "Delete")) return;
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsCurrent(type, version) || !ReferenceEquals(row, SelectedValue)) return;
            var result = await _lookups.DeleteAsync(type.LookupType, row.Id, cancellationToken);
            if (result != DeleteWorkshopLookupResult.Deleted)
            {
                if (!IsCurrent(type, version) || !ReferenceEquals(row, SelectedValue)) return;
                FormValidationMessage = result == DeleteWorkshopLookupResult.Missing
                    ? "The selected value no longer exists."
                    : "This category is used by inventory records and cannot be deleted.";
                return;
            }
            await NotifyLookupChangedAsync(type.LookupType);
            await LoadSnapshotsAsync(CancellationToken.None);
            var ownsSelection = IsCurrent(type, version) && ReferenceEquals(row, SelectedValue);
            Publish(ownsSelection ? null : SelectedValue?.Id);
            if (ownsSelection) StatusText = $"Deleted {row.Name}";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!IsCurrent(type, version) || !ReferenceEquals(row, SelectedValue)) return;
            await _dialogs.ShowErrorAsync("Could not finish deleting value",
                "The operation could not be completed. Refresh lookup values to check the saved values.", ex);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanWork))]
    private void NewValue()
    {
        if (IsBusy) return;
        SelectedValue = null;
        ClearEditor();
    }

    [RelayCommand(CanExecute = nameof(CanWork))]
    private void Close()
    {
        if (!IsBusy) CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private bool CanWork() => !IsBusy;
    private bool CanEditSelected() => !IsBusy && SelectedValue is not null;
    private bool IsCurrent(WorkshopLookupTypeOptionViewModel type, long version) =>
        ReferenceEquals(type, SelectedLookupType) && version == _typeVersion;

    private async Task NotifyLookupChangedAsync(WorkshopLookupType type)
    {
        if (LookupChanged is { } changed)
            await Task.WhenAll(changed.GetInvocationList().Cast<Func<WorkshopLookupType, Task>>().Select(handler => handler(type)));
    }

    private async Task LoadSnapshotsAsync(CancellationToken token)
    {
        var snapshots = new Dictionary<WorkshopLookupType, IReadOnlyList<WorkshopLookupValueDto>>();
        foreach (var option in LookupTypes)
        {
            snapshots[option.LookupType] = await _lookups.ListAsync(option.LookupType, false, token);
            token.ThrowIfCancellationRequested();
        }
        foreach (var option in LookupTypes)
        {
            var previous = (_snapshots.GetValueOrDefault(option.LookupType) ?? []).ToDictionary(value => value.Id);
            var values = snapshots[option.LookupType].Select(value =>
                previous.TryGetValue(value.Id, out var existing) && existing == value ? existing : value).ToArray();
            _snapshots[option.LookupType] = values;
            option.ActiveCount = values.Count(value => value.IsActive);
            option.InactiveCount = values.Count(value => !value.IsActive);
        }
    }

    private void Publish(int? selectedId)
    {
        var search = SearchText?.Trim();
        var selection = SelectedValue;
        var draft = (Name, Description, SortOrderText, IsActive);
        var values = Snapshot.Where(value => (ShowInactive || value.IsActive) && (string.IsNullOrEmpty(search)
            || value.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
            || value.Description?.Contains(search, StringComparison.CurrentCultureIgnoreCase) == true)).ToArray();
        _publishing = true;
        try
        {
            Values.Clear();
            foreach (var value in values) Values.Add(value);
            SelectedValue = Values.FirstOrDefault(value => value.Id == selectedId);
        }
        finally { _publishing = false; }
        // The grid may clear its local selection while rows are replaced even
        // when the selected DTO is reused. Republish that unchanged selection.
        OnPropertyChanged(nameof(SelectedValue));
        if (selection is not null && ReferenceEquals(selection, SelectedValue))
            (Name, Description, SortOrderText, IsActive) = draft;
        else ApplySelection(SelectedValue);
        NotifyStateChanged();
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

    private void ClearValidation() =>
        NameValidationMessage = DescriptionValidationMessage = SortOrderValidationMessage = FormValidationMessage = null;

    private void NotifyStateChanged()
    {
        foreach (var property in new[] { nameof(IsEditMode), nameof(IsNewMode), nameof(SaveButtonText), nameof(EditorTitle),
            nameof(HasValues), nameof(HasNoValues), nameof(ResultsText), nameof(SelectionStatusText),
            nameof(CanDeactivateSelected), nameof(CanReactivateSelected) }) OnPropertyChanged(property);
        DeleteCommand.NotifyCanExecuteChanged();
        DeactivateSelectedCommand.NotifyCanExecuteChanged();
        ReactivateSelectedCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedLookupTypeChanged(WorkshopLookupTypeOptionViewModel value)
    {
        ++_typeVersion;
        NewName = null;
        SelectedValue = null;
        ClearEditor();
        Publish(null);
        OnPropertyChanged(nameof(AddButtonText));
        OnPropertyChanged(nameof(SaveButtonText));
        StatusText = "Ready";
    }
    partial void OnSelectedValueChanged(WorkshopLookupValueDto? value)
    {
        if (value is not null && !Values.Any(row => ReferenceEquals(row, value))) { SelectedValue = null; return; }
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
    partial void OnSearchTextChanged(string? value) => Publish(SelectedValue?.Id);
    partial void OnShowInactiveChanged(bool value) => Publish(SelectedValue?.Id);
    partial void OnReturnsToEditorChanged(bool value) => OnPropertyChanged(nameof(CloseButtonText));
    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(IsEditingEnabled));
        RefreshCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
        AddCommand.NotifyCanExecuteChanged();
        NewValueCommand.NotifyCanExecuteChanged();
        CloseCommand.NotifyCanExecuteChanged();
        NotifyStateChanged();
    }
    partial void OnNameValidationMessageChanged(string? value) => OnPropertyChanged(nameof(HasNameValidationMessage));
    partial void OnDescriptionValidationMessageChanged(string? value) => OnPropertyChanged(nameof(HasDescriptionValidationMessage));
    partial void OnSortOrderValidationMessageChanged(string? value) => OnPropertyChanged(nameof(HasSortOrderValidationMessage));
    partial void OnFormValidationMessageChanged(string? value) => OnPropertyChanged(nameof(HasFormValidationMessage));
}

public sealed partial class WorkshopLookupTypeOptionViewModel : ViewModelBase
{
    [ObservableProperty] private int activeCount;
    [ObservableProperty] private int inactiveCount;
    public WorkshopLookupTypeOptionViewModel(WorkshopLookupType lookupType, string displayName, string singularName, string description)
    {
        LookupType = lookupType;
        DisplayName = displayName;
        SingularName = singularName;
        Description = description;
    }
    public WorkshopLookupType LookupType { get; }
    public string DisplayName { get; }
    public string SingularName { get; }
    public string Description { get; }
    public string CountText => $"{ActiveCount} active / {InactiveCount} inactive";
    partial void OnActiveCountChanged(int value) => OnPropertyChanged(nameof(CountText));
    partial void OnInactiveCountChanged(int value) => OnPropertyChanged(nameof(CountText));
}
