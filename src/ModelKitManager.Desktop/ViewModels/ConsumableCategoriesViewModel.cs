using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class ConsumableCategoriesViewModel : PageViewModelBase
{
    private const int MaxNameLength = 100;
    private const int MaxDescriptionLength = 1000;

    private readonly IWorkshopLookupService _lookups;
    private readonly IUserDialogService _dialogs;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private WorkshopLookupValueDto? selectedCategory;

    [ObservableProperty]
    private string name = string.Empty;

    [ObservableProperty]
    private string? description;

    [ObservableProperty]
    private string sortOrderText = "0";

    [ObservableProperty]
    private bool isActive = true;

    [ObservableProperty]
    private string statusText = "Ready";

    [ObservableProperty]
    private string? nameValidationMessage;

    [ObservableProperty]
    private string? descriptionValidationMessage;

    [ObservableProperty]
    private string? sortOrderValidationMessage;

    [ObservableProperty]
    private string? formValidationMessage;

    public ConsumableCategoriesViewModel(
        IWorkshopLookupService lookups,
        IUserDialogService dialogs)
        : base("Consumable Categories", "Workshop reference data")
    {
        _lookups = lookups;
        _dialogs = dialogs;
    }

    public event EventHandler? CloseRequested;

    public ObservableCollection<WorkshopLookupValueDto> Categories { get; } = new();

    public bool IsEditMode => SelectedCategory is not null;

    public string SaveButtonText =>
        IsEditMode ? "Save category" : "Add category";

    public bool HasCategories => Categories.Count > 0;

    public bool HasNoCategories => Categories.Count == 0 && !IsBusy;

    public Task InitializeAsync(CancellationToken cancellationToken = default) =>
        ReloadAsync(cancellationToken);

    [RelayCommand]
    private Task RefreshAsync(CancellationToken cancellationToken) =>
        ReloadAsync(cancellationToken);

    [RelayCommand]
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        if (!TryCreateSaveValue(out var value))
        {
            StatusText = "Check the highlighted fields";
            return;
        }

        IsBusy = true;
        StatusText = IsEditMode ? "Saving category" : "Adding category";
        try
        {
            var result = SelectedCategory is null
                ? await _lookups.CreateAsync(
                    WorkshopLookupType.ConsumableCategory,
                    value,
                    cancellationToken)
                : await _lookups.UpdateAsync(
                    WorkshopLookupType.ConsumableCategory,
                    SelectedCategory.Id,
                    value,
                    cancellationToken);
            if (!result.IsSuccess)
            {
                FormValidationMessage = result.IsMissing
                    ? "The selected category no longer exists."
                    : string.Join(
                        " ",
                        result.Validation.Errors.Select(error => error.Message));
                return;
            }

            await ReloadAsync(cancellationToken, result.Value!.Id);
            StatusText = $"Saved {result.Value.Name}";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await _dialogs.ShowErrorAsync(
                "Could not save category",
                "The consumable category could not be saved.",
                ex);
        }
        finally
        {
            IsBusy = false;
            NotifyStateChanged();
        }
    }

    [RelayCommand]
    private async Task DeleteAsync(CancellationToken cancellationToken)
    {
        if (SelectedCategory is null)
        {
            return;
        }

        var category = SelectedCategory;
        if (!await _dialogs.ConfirmAsync(
                "Delete consumable category",
                $"Delete \"{category.Name}\"? This cannot be undone.",
                "Delete"))
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _lookups.DeleteAsync(
                WorkshopLookupType.ConsumableCategory,
                category.Id,
                cancellationToken);
            if (result == DeleteWorkshopLookupResult.Referenced)
            {
                FormValidationMessage =
                    "This category is used by one or more consumables and cannot be deleted.";
                return;
            }

            if (result == DeleteWorkshopLookupResult.Missing)
            {
                FormValidationMessage = "The selected category no longer exists.";
                return;
            }

            ClearEditor();
            await ReloadAsync(cancellationToken);
            StatusText = $"Deleted {category.Name}";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await _dialogs.ShowErrorAsync(
                "Could not delete category",
                "The consumable category could not be deleted.",
                ex);
        }
        finally
        {
            IsBusy = false;
            NotifyStateChanged();
        }
    }

    [RelayCommand]
    private void NewCategory()
    {
        SelectedCategory = null;
        ClearEditor();
    }

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    private async Task ReloadAsync(
        CancellationToken cancellationToken,
        int? selectedId = null)
    {
        IsBusy = true;
        try
        {
            var categories = await _lookups.ListAsync(
                WorkshopLookupType.ConsumableCategory,
                activeOnly: false,
                cancellationToken);
            Categories.Clear();
            foreach (var category in categories)
            {
                Categories.Add(category);
            }

            var id = selectedId ?? SelectedCategory?.Id;
            SelectedCategory = id.HasValue
                ? Categories.FirstOrDefault(category => category.Id == id)
                : null;
            StatusText = "Ready";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await _dialogs.ShowErrorAsync(
                "Could not load categories",
                "Consumable categories could not be loaded.",
                ex);
        }
        finally
        {
            IsBusy = false;
            NotifyStateChanged();
        }
    }

    private bool TryCreateSaveValue(out WorkshopLookupSaveDto value)
    {
        ClearValidation();
        var isValid = true;
        var trimmedName = Name.Trim();
        if (trimmedName.Length == 0)
        {
            NameValidationMessage = "Name is required.";
            isValid = false;
        }
        else if (trimmedName.Length > MaxNameLength)
        {
            NameValidationMessage =
                $"Name must be {MaxNameLength} characters or fewer.";
            isValid = false;
        }

        if (Description?.Trim().Length > MaxDescriptionLength)
        {
            DescriptionValidationMessage =
                $"Description must be {MaxDescriptionLength} characters or fewer.";
            isValid = false;
        }

        if (!int.TryParse(
                SortOrderText,
                NumberStyles.Integer,
                CultureInfo.CurrentCulture,
                out var sortOrder))
        {
            SortOrderValidationMessage = "Sort order must be a whole number.";
            isValid = false;
        }

        value = new WorkshopLookupSaveDto
        {
            Name = trimmedName,
            Description = string.IsNullOrWhiteSpace(Description)
                ? null
                : Description.Trim(),
            SortOrder = sortOrder,
            IsActive = IsActive
        };
        return isValid;
    }

    private void ClearEditor()
    {
        Name = string.Empty;
        Description = null;
        SortOrderText = "0";
        IsActive = true;
        ClearValidation();
        NotifyStateChanged();
    }

    private void ClearValidation()
    {
        NameValidationMessage = null;
        DescriptionValidationMessage = null;
        SortOrderValidationMessage = null;
        FormValidationMessage = null;
    }

    private void NotifyStateChanged()
    {
        OnPropertyChanged(nameof(IsEditMode));
        OnPropertyChanged(nameof(SaveButtonText));
        OnPropertyChanged(nameof(HasCategories));
        OnPropertyChanged(nameof(HasNoCategories));
    }

    partial void OnSelectedCategoryChanged(WorkshopLookupValueDto? value)
    {
        if (value is not null)
        {
            Name = value.Name;
            Description = value.Description;
            SortOrderText =
                value.SortOrder.ToString(CultureInfo.CurrentCulture);
            IsActive = value.IsActive;
            ClearValidation();
        }

        NotifyStateChanged();
    }

    partial void OnIsBusyChanged(bool value) => NotifyStateChanged();
}
