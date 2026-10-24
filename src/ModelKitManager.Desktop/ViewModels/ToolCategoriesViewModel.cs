using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class ToolCategoriesViewModel : PageViewModelBase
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

    public ToolCategoriesViewModel(
        IWorkshopLookupService lookups,
        IUserDialogService dialogs)
        : base("Tool Categories", "Workshop reference data")
    {
        _lookups = lookups;
        _dialogs = dialogs;
    }

    public event EventHandler? CloseRequested;

    public event Func<Task>? CategoriesChanged;

    public ObservableCollection<WorkshopLookupValueDto> Categories { get; } = new();

    public bool IsEditMode => SelectedCategory is not null;

    public string SaveButtonText => IsEditMode ? "Save category" : "Add category";

    public bool HasCategories => Categories.Count > 0;

    public bool HasNoCategories => Categories.Count == 0 && !IsBusy;

    public bool HasNameValidationMessage => HasMessage(NameValidationMessage);

    public bool HasDescriptionValidationMessage => HasMessage(DescriptionValidationMessage);

    public bool HasSortOrderValidationMessage => HasMessage(SortOrderValidationMessage);

    public bool HasFormValidationMessage => HasMessage(FormValidationMessage);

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
                    WorkshopLookupType.ToolCategory,
                    value,
                    cancellationToken)
                : await _lookups.UpdateAsync(
                    WorkshopLookupType.ToolCategory,
                    SelectedCategory.Id,
                    value,
                    cancellationToken);

            if (!result.IsSuccess)
            {
                if (result.IsMissing)
                {
                    FormValidationMessage = "The selected category no longer exists.";
                }
                else
                {
                    ApplyValidationErrors(result.Validation.Errors);
                }

                StatusText = "Could not save category";
                return;
            }

            var savedId = result.Value!.Id;
            await ReloadAsync(cancellationToken, savedId);
            await NotifyCategoriesChangedAsync();
            StatusText = $"Saved {result.Value.Name}";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            StatusText = "Could not save category";
            await _dialogs.ShowErrorAsync(
                "Could not save category",
                "The tool category could not be saved.",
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
        var confirmed = await _dialogs.ConfirmAsync(
            "Delete tool category",
            $"Delete \"{category.Name}\"? This cannot be undone.",
            "Delete");
        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        StatusText = $"Deleting {category.Name}";

        try
        {
            var result = await _lookups.DeleteAsync(
                WorkshopLookupType.ToolCategory,
                category.Id,
                cancellationToken);

            if (result == DeleteWorkshopLookupResult.Referenced)
            {
                FormValidationMessage =
                    "This category is used by one or more tools and cannot be deleted.";
                StatusText = "Category is in use";
                return;
            }

            if (result == DeleteWorkshopLookupResult.Missing)
            {
                FormValidationMessage = "The selected category no longer exists.";
                StatusText = "Category was not found";
                return;
            }

            ClearEditor();
            await ReloadAsync(cancellationToken);
            await NotifyCategoriesChangedAsync();
            StatusText = $"Deleted {category.Name}";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            StatusText = "Could not delete category";
            await _dialogs.ShowErrorAsync(
                "Could not delete category",
                "The tool category could not be deleted.",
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

    private async Task NotifyCategoriesChangedAsync()
    {
        if (CategoriesChanged is { } handlers)
        {
            foreach (Func<Task> handler in handlers.GetInvocationList())
            {
                await handler();
            }
        }
    }

    [RelayCommand]
    private void Close()
    {
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private async Task ReloadAsync(
        CancellationToken cancellationToken,
        int? selectedId = null)
    {
        IsBusy = true;
        StatusText = "Loading categories";
        var id = selectedId ?? SelectedCategory?.Id;

        try
        {
            var categories = await _lookups.ListAsync(
                WorkshopLookupType.ToolCategory,
                activeOnly: false,
                cancellationToken);

            Categories.Clear();
            foreach (var category in categories)
            {
                Categories.Add(category);
            }

            SelectedCategory = id.HasValue
                ? Categories.FirstOrDefault(category => category.Id == id.Value)
                : null;
            StatusText = "Ready";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            StatusText = "Could not load categories";
            await _dialogs.ShowErrorAsync(
                "Could not load categories",
                "Tool categories could not be loaded.",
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
        var trimmedName = Name.Trim();
        var isValid = true;

        if (trimmedName.Length == 0)
        {
            NameValidationMessage = "Name is required.";
            isValid = false;
        }
        else if (trimmedName.Length > MaxNameLength)
        {
            NameValidationMessage = $"Name must be {MaxNameLength} characters or fewer.";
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

    private void ApplyValidationErrors(
        IEnumerable<ModelKitManager.Application.Results.ValidationError> errors)
    {
        foreach (var error in errors)
        {
            if (error.Field == nameof(WorkshopLookupSaveDto.Name))
            {
                NameValidationMessage = error.Message;
            }
            else if (error.Field == nameof(WorkshopLookupSaveDto.Description))
            {
                DescriptionValidationMessage = error.Message;
            }
            else
            {
                FormValidationMessage = error.Message;
            }
        }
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
        if (value is null)
        {
            NotifyStateChanged();
            return;
        }

        Name = value.Name;
        Description = value.Description;
        SortOrderText = value.SortOrder.ToString(CultureInfo.CurrentCulture);
        IsActive = value.IsActive;
        ClearValidation();
        NotifyStateChanged();
    }

    partial void OnNameValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasNameValidationMessage));

    partial void OnDescriptionValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasDescriptionValidationMessage));

    partial void OnSortOrderValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasSortOrderValidationMessage));

    partial void OnFormValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasFormValidationMessage));

    partial void OnIsBusyChanged(bool value) => NotifyStateChanged();

    private static bool HasMessage(string? message) =>
        !string.IsNullOrWhiteSpace(message);
}
