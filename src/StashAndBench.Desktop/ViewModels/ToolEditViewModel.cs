using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StashAndBench.Application.Currencies;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.Results;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.Services;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Enums;
using StashAndBench.Domain.ValueObjects;

namespace StashAndBench.Desktop.ViewModels;

public sealed partial class ToolEditViewModel : InventoryEditorViewModelBase
{
    private IReadOnlyList<WorkshopLookupValueDto> _locationValues = [];
    private const int MaxNameLength = 200;
    private const int MaxProductCodeLength = 100;
    private const int MaxDescriptionLength = 2000;
    private const int MaxUrlLength = 2048;
    private const int MaxSerialNumberLength = 200;
    private const int MaxNotesLength = 4000;

    private readonly IWorkshopService _workshop;
    private readonly IKitLookupService _kitLookups;
    private readonly IWorkshopLookupService _workshopLookups;
    private readonly IUserDialogService _dialogs;
    private readonly ICurrencyConversionService _currencyConversionService;
    private readonly CurrencyOptions _currencyOptions;
    private readonly ILocalCurrencySettingsService _localCurrencySettings;
    private bool _lookupsLoaded;
    private bool _isFormattingAmountText;
    private string _currentLocalCurrencyCode;

    [ObservableProperty]
    private int? toolId;

    [ObservableProperty]
    private string name = string.Empty;

    [ObservableProperty]
    private LookupItemDto? selectedManufacturer;

    [ObservableProperty]
    private string? productCode;

    [ObservableProperty]
    private WorkshopLookupValueDto? selectedCategory;

    [ObservableProperty]
    private string? description;

    [ObservableProperty]
    private string quantityText = "1";

    [ObservableProperty]
    private ToolStatusOption? selectedStatus;

    [ObservableProperty]
    private ToolConditionOption? selectedCondition;

    [ObservableProperty]
    private WorkshopLookupValueDto? selectedStorageLocation;

    [ObservableProperty]
    private DateTimeOffset? purchaseDate;

    [ObservableProperty]
    private LookupItemDto? selectedSeller;

    [ObservableProperty]
    private string? originalCostAmountText;

    [ObservableProperty]
    private CurrencyOption? selectedOriginalCostCurrency;

    [ObservableProperty]
    private string? costUsdText;

    [ObservableProperty]
    private string? costEurText;

    [ObservableProperty]
    private string? costLocalText;

    [ObservableProperty]
    private DateTimeOffset? exchangeRateUpdatedAt;

    [ObservableProperty]
    private string? productUrl;

    [ObservableProperty]
    private string? serialNumber;

    [ObservableProperty]
    private DateTimeOffset? warrantyExpirationDate;

    [ObservableProperty]
    private bool isFavorite;

    [ObservableProperty]
    private bool isMaintenanceTrackingEnabled;

    [ObservableProperty]
    private string? notes;

    [ObservableProperty]
    private string statusText = "Ready";

    [ObservableProperty]
    private string? nameValidationMessage;

    [ObservableProperty]
    private string? manufacturerValidationMessage;

    [ObservableProperty]
    private string? categoryValidationMessage;

    [ObservableProperty]
    private string? productCodeValidationMessage;

    [ObservableProperty]
    private string? descriptionValidationMessage;

    [ObservableProperty]
    private string? quantityValidationMessage;

    [ObservableProperty]
    private string? statusValidationMessage;

    [ObservableProperty]
    private string? conditionValidationMessage;

    [ObservableProperty]
    private string? storageLocationValidationMessage;

    [ObservableProperty]
    private string? sellerValidationMessage;

    [ObservableProperty]
    private string? originalCostValidationMessage;

    [ObservableProperty]
    private string? convertedCostValidationMessage;

    [ObservableProperty]
    private string? productUrlValidationMessage;

    [ObservableProperty]
    private string? serialNumberValidationMessage;

    [ObservableProperty]
    private string? warrantyValidationMessage;

    [ObservableProperty]
    private string? notesValidationMessage;

    [ObservableProperty]
    private string? formValidationMessage;

    public ToolEditViewModel(
        IWorkshopService workshop,
        IKitLookupService kitLookups,
        IWorkshopLookupService workshopLookups,
        IUserDialogService dialogs,
        ICurrencyConversionService currencyConversionService,
        CurrencyOptions options,
        ILocalCurrencySettingsService localCurrencySettings)
        : base("Add Tool", "Workshop inventory")
    {
        _workshop = workshop;
        _kitLookups = kitLookups;
        _workshopLookups = workshopLookups;
        _dialogs = dialogs;
        _currencyConversionService = currencyConversionService;
        _currencyOptions = options;
        _localCurrencySettings = localCurrencySettings;
        CurrencyOptionsValidator.ValidateAndNormalize(_currencyOptions);
        _currentLocalCurrencyCode = _currencyOptions.LocalCurrency;
        _localCurrencySettings.LocalCurrencyChanged += OnLocalCurrencyChanged;

        foreach (var status in Enum.GetValues<ToolStatus>())
        {
            Statuses.Add(new ToolStatusOption(status.ToDisplayName(), status));
        }

        foreach (var condition in Enum.GetValues<ToolCondition>())
        {
            Conditions.Add(new ToolConditionOption(condition.ToDisplayName(), condition));
        }

        RefreshCurrencyOptions();
        AcceptDraft();
    }

    public event EventHandler? CancelRequested;

    public event EventHandler? ManageStorageLocationsRequested;

    [RelayCommand]
    private void ManageStorageLocations()
    {
        if (IsEditingEnabled) ManageStorageLocationsRequested?.Invoke(this, EventArgs.Empty);
    }

    public ObservableCollection<LookupItemDto> Manufacturers { get; } = new();

    public ObservableCollection<WorkshopLookupValueDto> Categories { get; } = new();

    public ObservableCollection<ToolStatusOption> Statuses { get; } = new();

    public ObservableCollection<ToolConditionOption> Conditions { get; } = new();

    public ObservableCollection<WorkshopLookupValueDto> StorageLocations { get; } = new();

    public ObservableCollection<LookupItemDto> Sellers { get; } = new();

    public ObservableCollection<CurrencyOption> Currencies { get; } = new();

    public override bool IsEditMode => ToolId.HasValue;

    public string SaveButtonText => IsEditMode ? "Save changes" : "Save";

    public string LocalCurrencyCostLabel => $"Cost {(_currentLocalCurrencyCode.Length > 0 ? _currentLocalCurrencyCode : "(currency unspecified)")}";

    public bool HasNameValidationMessage => HasMessage(NameValidationMessage);

    public bool HasManufacturerValidationMessage => HasMessage(ManufacturerValidationMessage);

    public bool HasCategoryValidationMessage => HasMessage(CategoryValidationMessage);

    public bool HasProductCodeValidationMessage => HasMessage(ProductCodeValidationMessage);

    public bool HasDescriptionValidationMessage => HasMessage(DescriptionValidationMessage);

    public bool HasQuantityValidationMessage => HasMessage(QuantityValidationMessage);

    public bool HasStatusValidationMessage => HasMessage(StatusValidationMessage);

    public bool HasConditionValidationMessage => HasMessage(ConditionValidationMessage);

    public bool HasStorageLocationValidationMessage =>
        HasMessage(StorageLocationValidationMessage);

    public bool HasSellerValidationMessage => HasMessage(SellerValidationMessage);

    public bool HasOriginalCostValidationMessage => HasMessage(OriginalCostValidationMessage);

    public bool HasConvertedCostValidationMessage => HasMessage(ConvertedCostValidationMessage);

    public bool HasProductUrlValidationMessage => HasMessage(ProductUrlValidationMessage);

    public bool HasSerialNumberValidationMessage => HasMessage(SerialNumberValidationMessage);

    public bool HasWarrantyValidationMessage => HasMessage(WarrantyValidationMessage);

    public bool HasNotesValidationMessage => HasMessage(NotesValidationMessage);

    public bool HasFormValidationMessage => HasMessage(FormValidationMessage);

    public string ConversionRateDescription => ExchangeRateSource.Description;

    protected override (int? Category, int? Location) DefaultsForNextItem =>
        (SelectedCategory?.Id, SelectedStorageLocation?.Id);

    protected override async Task<bool> StartDraftAsync(int? category, int? location, CancellationToken cancellationToken)
    {
        using var operation = BeginLoad(cancellationToken);
        if (operation is null) return false;
        cancellationToken = operation.Token;
        try
        {
            await EnsureLookupsLoadedAsync(cancellationToken, forceReload: true);
            cancellationToken.ThrowIfCancellationRequested();
            ResetFields();
            SelectedCategory = Categories.FirstOrDefault(item => item.IsActive && item.Id == category);
            SelectedStorageLocation = StorageLocations.FirstOrDefault(item => item.IsActive && item.Id == location);
            StatusText = category.HasValue ? "Item saved. Ready for another." : "Ready";
            AcceptDraft();
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            if (!operation.IsCurrent) return false;
            await _dialogs.ShowErrorAsync("Could not open tool editor",
                category.HasValue
                    ? "Your item was saved. The next form could not be opened. Choose Add in Inventory to try again."
                    : "The editor could not be prepared. Try again.", ex);
            return false;
        }
    }

    public async Task<bool> LoadForEditAsync(
        int toolId,
        CancellationToken cancellationToken = default)
    {
        using var operation = BeginLoad(cancellationToken);
        if (operation is null) return false;
        cancellationToken = operation.Token;

        StatusText = "Loading tool";

        try
        {
            await EnsureLookupsLoadedAsync(cancellationToken, forceReload: true);
            var details = await _workshop.GetToolDetailsAsync(toolId, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (details is null)
            {
                await _dialogs.ShowErrorAsync(
                    "Tool not found",
                    "The selected tool no longer exists.");
                return false;
            }

            ApplyDetails(details);
            cancellationToken.ThrowIfCancellationRequested();
            AcceptDraft();
            StatusText = "Ready";
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!operation.IsCurrent) return false;
            StatusText = "Failed to load tool";
            await _dialogs.ShowErrorAsync(
                "Could not load tool",
                "The tool could not be loaded for editing.",
                ex);
            return false;
        }
        finally
        {
            if (operation.OwnsSession && !IsSessionReady) ResetFields();
        }
    }

    [RelayCommand]
    private async Task LoadLookupsAsync(CancellationToken cancellationToken)
    {
        using var operation = BeginOperation("Lookups", cancellationToken);
        if (operation is null) return;
        try { await EnsureLookupsLoadedAsync(operation.Token, forceReload: true); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!operation.IsCurrent) return;
            await _dialogs.ShowErrorAsync("Could not reload lookups",
                "The editor lookups could not be refreshed. Try again.", ex);
        }
    }

    protected override async Task PersistAsync(Action<int> saved, CancellationToken cancellationToken)
    {
        using var operation = BeginOperation("Save", cancellationToken);
        if (operation is null) return;
        cancellationToken = operation.Token;
        if (!TryCreateTool(out var tool))
        {
            StatusText = "Fix validation errors";
            return;
        }

        StatusText = IsEditMode ? "Saving tool" : "Adding tool";

        try
        {
            var result = IsEditMode
                ? await _workshop.UpdateToolAsync(ToolId!.Value, tool, cancellationToken)
                : await _workshop.CreateToolAsync(tool, cancellationToken);

            if (!operation.IsCurrent) return;
            if (result.IsMissing)
            {
                FormValidationMessage = "The tool no longer exists.";
                StatusText = "Tool was not found";
                return;
            }

            if (!operation.IsCurrent) return;
            if (!result.IsSuccess || result.Value is null)
            {
                ApplyValidationErrors(result.Validation.Errors);
                FormValidationMessage ??= string.Join(
                    " ",
                    result.Validation.Errors.Select(error => error.Message));
                StatusText = "Fix validation errors";
                return;
            }

            StatusText = "Tool saved";
            ToolId = result.Value.Id;
            CompleteSave(() => saved(result.Value.Id));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!operation.IsCurrent) return;
            FormValidationMessage =
                "The tool could not be saved. Review the form and try again.";
            StatusText = "Could not save tool";
            await _dialogs.ShowErrorAsync(
                "Could not save tool",
                FormValidationMessage,
                ex);
        }

    }

    [RelayCommand]
    private async Task ResetAsync(CancellationToken cancellationToken)
    {
        if (!await CanLeaveAsync(_dialogs, "reset this form")) return;
        var id = ToolId;
        EndSession();
        if (id.HasValue)
        {
            await LoadForEditAsync(id.Value, cancellationToken);
            return;
        }

        await StartNewAsync(cancellationToken);
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        if (!await CanLeaveAsync(_dialogs, "leave this editor")) return;
        EndSession();
        CancelRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void ClearManufacturer() => SelectedManufacturer = null;

    [RelayCommand]
    private void ClearStorageLocation() => SelectedStorageLocation = null;

    [RelayCommand]
    private void ClearSeller() => SelectedSeller = null;

    [RelayCommand]
    private void ClearOriginalCostCurrency() => SelectedOriginalCostCurrency = null;

    [RelayCommand]
    private async Task RecalculateCurrenciesAsync(CancellationToken cancellationToken)
    {
        using var operation = BeginOperation("Convert", cancellationToken);
        if (operation is null) return;
        cancellationToken = operation.Token;
        OriginalCostValidationMessage = null;
        ConvertedCostValidationMessage = null;

        if (!TryReadAmount(
                OriginalCostAmountText,
                "Original cost amount",
                out var amount,
                out var message))
        {
            OriginalCostValidationMessage = message;
            StatusText = "Fix validation errors";
            return;
        }

        if (!amount.HasValue)
        {
            OriginalCostValidationMessage =
                "Original cost amount is required before recalculating currencies.";
            StatusText = "Fix validation errors";
            return;
        }

        if (SelectedOriginalCostCurrency is null)
        {
            OriginalCostValidationMessage =
                "Original cost currency is required before recalculating currencies.";
            StatusText = "Fix validation errors";
            return;
        }

        StatusText = "Recalculating currencies";

        try
        {
            var result = await _currencyConversionService.ConvertAsync(
                amount.Value,
                SelectedOriginalCostCurrency.Currency.Value,
                cancellationToken);
            if (!operation.IsCurrent) return;
            if (!result.Success)
            {
                ConvertedCostValidationMessage =
                    result.ErrorMessage ?? "Currency conversion failed.";
                StatusText = "Currency conversion failed";
                return;
            }

            OriginalCostAmountText = FormatAmount(amount);
            CostUsdText = FormatAmount(result.CostUsd);
            CostEurText = FormatAmount(result.CostEur);
            CostLocalText = FormatAmount(result.CostLocal);
            _currentLocalCurrencyCode = result.LocalCurrencyCode;
            ExchangeRateUpdatedAt = result.ExchangeRateUpdatedAt;
            OnPropertyChanged(nameof(LocalCurrencyCostLabel));
            StatusText = "Currencies recalculated";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!operation.IsCurrent) return;
            ConvertedCostValidationMessage = "Currency conversion failed. Try again.";
            StatusText = "Currency conversion failed";
        }

    }

    private async Task EnsureLookupsLoadedAsync(
        CancellationToken cancellationToken,
        bool forceReload)
    {
        if (_lookupsLoaded && !forceReload)
        {
            return;
        }

        var categoryId = SelectedCategory?.Id;
        var manufacturers = await _kitLookups.ListManufacturersAsync(false, cancellationToken);
        var sellers = await _kitLookups.ListSellersAsync(false, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        SelectedManufacturer = LookupChoices.Replace(Manufacturers, manufacturers, IsSessionReady ? SelectedManufacturer : null, true);
        SelectedSeller = LookupChoices.Replace(Sellers, sellers, IsSessionReady ? SelectedSeller : null, true);
        await ReplaceAsync(
            Categories,
            _workshopLookups.ListAsync(
                WorkshopLookupType.ToolCategory,
                activeOnly: true,
                cancellationToken), cancellationToken);
        var locations = await _workshopLookups.ListAsync(WorkshopLookupType.StorageLocation, false, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        _locationValues = locations;
        SelectedStorageLocation = LookupChoices.ReplaceWorkshopValues(StorageLocations, locations,
            IsSessionReady ? SelectedStorageLocation : null);
        SelectedCategory = FindById(Categories, categoryId);
        _lookupsLoaded = true;
    }

    public Task RefreshLookupsAsync(CancellationToken cancellationToken = default) =>
        RefreshSessionLookupsAsync(async token =>
        {
            var manufacturers = await _kitLookups.ListManufacturersAsync(false, token);
            var sellers = await _kitLookups.ListSellersAsync(false, token);
            token.ThrowIfCancellationRequested();
            SelectedManufacturer = LookupChoices.Replace(Manufacturers, manufacturers, SelectedManufacturer, true);
            SelectedSeller = LookupChoices.Replace(Sellers, sellers, SelectedSeller, true);
        }, cancellationToken);

    public Task RefreshCategoriesAsync(CancellationToken cancellationToken = default) =>
        RefreshSessionLookupsAsync(async token =>
        {
            var categories = await _workshopLookups.ListAsync(WorkshopLookupType.ToolCategory, false, token);
            token.ThrowIfCancellationRequested();
            SelectedCategory = LookupChoices.ReplaceWorkshopValues(Categories, categories, SelectedCategory);
        }, cancellationToken);

    public Task RefreshStorageLocationsAsync(int? chooseId = null, CancellationToken cancellationToken = default) =>
        RefreshSessionLookupsAsync(async token =>
        {
            var locations = await _workshopLookups.ListAsync(WorkshopLookupType.StorageLocation, false, token);
            token.ThrowIfCancellationRequested();
            _locationValues = locations;
            SelectedStorageLocation = LookupChoices.ReplaceWorkshopValues(StorageLocations, locations, SelectedStorageLocation, chooseId);
        }, cancellationToken);

    private void ApplyDetails(ToolDetailsDto details)
    {
        ToolId = details.Id;
        Name = details.Name;
        SelectedManufacturer = FindOrAdd(
            Manufacturers,
            details.ManufacturerId,
            details.Manufacturer);
        ProductCode = details.ProductCode;
        SelectedCategory = FindOrAdd(
            Categories,
            details.ToolCategoryId,
            details.Category);
        Description = details.Description;
        QuantityText = details.Quantity.ToString(CultureInfo.CurrentCulture);
        SelectedStatus = Statuses.FirstOrDefault(status => status.Status == details.Status);
        SelectedCondition = Conditions.FirstOrDefault(
            condition => condition.Condition == details.Condition);
        SelectedStorageLocation = LookupChoices.ReplaceWorkshopValues(StorageLocations, _locationValues,
            _locationValues.FirstOrDefault(value => value.Id == details.StorageLocationId));
        PurchaseDate = ToDateTimeOffset(details.PurchaseDate);
        SelectedSeller = FindOrAdd(Sellers, details.SellerId, details.Seller);
        OriginalCostAmountText = FormatAmount(details.OriginalCostAmount);
        SelectedOriginalCostCurrency = details.OriginalCostCurrency.HasValue
            ? FindOrAddCurrency(details.OriginalCostCurrency.Value)
            : null;
        CostUsdText = FormatAmount(details.CostUsd);
        CostEurText = FormatAmount(details.CostEur);
        CostLocalText = FormatAmount(details.CostLocal);
        _currentLocalCurrencyCode = GetValidLocalCurrencyCode(details.LocalCurrencyCode);
        ExchangeRateUpdatedAt = details.ExchangeRateUpdatedAt;
        ProductUrl = details.ProductUrl;
        SerialNumber = details.SerialNumber;
        WarrantyExpirationDate = ToDateTimeOffset(details.WarrantyExpirationDate);
        IsFavorite = details.IsFavorite;
        IsMaintenanceTrackingEnabled = details.IsMaintenanceTrackingEnabled;
        Notes = details.Notes;

        ClearValidationMessages();
        UpdateMode();
        OnPropertyChanged(nameof(LocalCurrencyCostLabel));
    }

    private void ResetFields()
    {
        ToolId = null;
        Name = string.Empty;
        SelectedManufacturer = null;
        ProductCode = null;
        SelectedCategory = null;
        Description = null;
        QuantityText = "1";
        SelectedStatus = Statuses.FirstOrDefault(
            status => status.Status == ToolStatus.Available);
        SelectedCondition = Conditions.FirstOrDefault(
            condition => condition.Condition == ToolCondition.Good);
        SelectedStorageLocation = null;
        PurchaseDate = null;
        SelectedSeller = null;
        OriginalCostAmountText = null;
        SelectedOriginalCostCurrency = FindCurrency(_currencyOptions.DefaultOriginalCurrency);
        CostUsdText = null;
        CostEurText = null;
        CostLocalText = null;
        _currentLocalCurrencyCode = _currencyOptions.LocalCurrency;
        ExchangeRateUpdatedAt = null;
        ProductUrl = null;
        SerialNumber = null;
        WarrantyExpirationDate = null;
        IsFavorite = false;
        IsMaintenanceTrackingEnabled = false;
        Notes = null;

        ClearValidationMessages();
        UpdateMode();
        OnPropertyChanged(nameof(LocalCurrencyCostLabel));
    }

    private bool TryCreateTool(out Tool tool)
    {
        ClearValidationMessages();
        var isValid = true;
        var trimmedName = Name.Trim();

        if (trimmedName.Length == 0)
        {
            NameValidationMessage = "Tool name is required.";
            isValid = false;
        }
        else if (trimmedName.Length > MaxNameLength)
        {
            NameValidationMessage = $"Tool name must be {MaxNameLength} characters or fewer.";
            isValid = false;
        }

        ValidateLength(
            ProductCode,
            MaxProductCodeLength,
            "Product code",
            message => ProductCodeValidationMessage = message,
            ref isValid);
        ValidateLength(
            Description,
            MaxDescriptionLength,
            "Description",
            message => DescriptionValidationMessage = message,
            ref isValid);
        ValidateLength(
            SerialNumber,
            MaxSerialNumberLength,
            "Serial number",
            message => SerialNumberValidationMessage = message,
            ref isValid);
        ValidateLength(
            Notes,
            MaxNotesLength,
            "Notes",
            message => NotesValidationMessage = message,
            ref isValid);

        if (SelectedCategory is null)
        {
            CategoryValidationMessage = "Category is required.";
            isValid = false;
        }

        if (!int.TryParse(
                QuantityText,
                NumberStyles.Integer,
                CultureInfo.CurrentCulture,
                out var quantity)
            || quantity < 1)
        {
            QuantityValidationMessage = "Quantity must be a whole number of at least 1.";
            isValid = false;
        }

        if (SelectedStatus is null)
        {
            StatusValidationMessage = "Status is required.";
            isValid = false;
        }

        if (SelectedCondition is null)
        {
            ConditionValidationMessage = "Condition is required.";
            isValid = false;
        }

        var validOriginal = TryReadAmount(
            OriginalCostAmountText,
            "Original cost amount",
            out var originalCost,
            out var originalMessage);
        OriginalCostInput = validOriginal ? nameof(SelectedOriginalCostCurrency) : nameof(OriginalCostAmountText);
        if (!validOriginal)
        {
            OriginalCostValidationMessage = originalMessage;
            isValid = false;
        }
        else if (originalCost.HasValue && SelectedOriginalCostCurrency is null)
        {
            OriginalCostValidationMessage =
                "Original cost currency is required when an amount is entered.";
            isValid = false;
        }

        var validUsd = TryReadAmount(
            CostUsdText,
            "Cost USD",
            out var costUsd,
            out var usdMessage);
        var validEur = TryReadAmount(
            CostEurText,
            "Cost EUR",
            out var costEur,
            out var eurMessage);
        var validLocal = TryReadAmount(
            CostLocalText,
            LocalCurrencyCostLabel,
            out var costLocal,
            out var localMessage);
        ConvertedCostInput = !validUsd ? nameof(CostUsdText) : !validEur ? nameof(CostEurText) : nameof(CostLocalText);
        if (!validUsd || !validEur || !validLocal)
        {
            ConvertedCostValidationMessage = usdMessage ?? eurMessage ?? localMessage;
            isValid = false;
        }
        else if (costLocal.HasValue && !CurrencyCode.TryCreate(_currentLocalCurrencyCode, out _))
        {
            ConvertedCostValidationMessage = "Local currency code is required when local cost is entered. Recalculate to assign the preferred currency.";
            isValid = false;
        }

        var trimmedUrl = ToNullIfWhiteSpace(ProductUrl);
        if (trimmedUrl?.Length > MaxUrlLength)
        {
            ProductUrlValidationMessage =
                $"Product URL must be {MaxUrlLength} characters or fewer.";
            isValid = false;
        }
        else if (trimmedUrl is not null
            && (!Uri.TryCreate(trimmedUrl, UriKind.Absolute, out var uri)
                || uri.Scheme is not ("http" or "https")))
        {
            ProductUrlValidationMessage =
                "Product URL must be a valid HTTP or HTTPS URL.";
            isValid = false;
        }

        var purchaseDate = ToDateOnly(PurchaseDate);
        var warrantyDate = ToDateOnly(WarrantyExpirationDate);
        if (purchaseDate.HasValue
            && warrantyDate.HasValue
            && warrantyDate.Value < purchaseDate.Value)
        {
            WarrantyValidationMessage =
                "Warranty expiration date cannot be earlier than purchase date.";
            isValid = false;
        }

        tool = new Tool
        {
            Name = trimmedName,
            ManufacturerId = SelectedManufacturer?.Id,
            ProductCode = ToNullIfWhiteSpace(ProductCode),
            ToolCategoryId = SelectedCategory?.Id ?? 0,
            Description = ToNullIfWhiteSpace(Description),
            Quantity = quantity,
            Status = SelectedStatus?.Status ?? ToolStatus.Available,
            Condition = SelectedCondition?.Condition ?? ToolCondition.Good,
            StorageLocationId = SelectedStorageLocation?.Id,
            PurchaseDate = purchaseDate,
            SellerId = SelectedSeller?.Id,
            OriginalCostAmount = originalCost,
            OriginalCostCurrency = SelectedOriginalCostCurrency?.Currency,
            CostUsd = costUsd,
            CostEur = costEur,
            CostLocal = costLocal,
            LocalCurrencyCode = GetValidLocalCurrencyCode(_currentLocalCurrencyCode),
            ExchangeRateUpdatedAt = ExchangeRateUpdatedAt,
            ProductUrl = trimmedUrl,
            SerialNumber = ToNullIfWhiteSpace(SerialNumber),
            WarrantyExpirationDate = warrantyDate,
            IsFavorite = IsFavorite,
            IsMaintenanceTrackingEnabled = IsMaintenanceTrackingEnabled,
            Notes = ToNullIfWhiteSpace(Notes)
        };

        return isValid;
    }

    private void ApplyValidationErrors(IEnumerable<ValidationError> errors)
    {
        foreach (var error in errors)
        {
            switch (error.Field)
            {
                case nameof(Tool.Name):
                    NameValidationMessage = error.Message;
                    break;
                case nameof(Tool.ManufacturerId):
                    ManufacturerValidationMessage = error.Message;
                    break;
                case nameof(Tool.ToolCategoryId):
                    CategoryValidationMessage = error.Message;
                    break;
                case nameof(Tool.ProductCode):
                    ProductCodeValidationMessage = error.Message;
                    break;
                case nameof(Tool.Description):
                    DescriptionValidationMessage = error.Message;
                    break;
                case nameof(Tool.Quantity):
                    QuantityValidationMessage = error.Message;
                    break;
                case nameof(Tool.Status):
                    StatusValidationMessage = error.Message;
                    break;
                case nameof(Tool.Condition):
                    ConditionValidationMessage = error.Message;
                    break;
                case nameof(Tool.StorageLocationId):
                    StorageLocationValidationMessage = error.Message;
                    break;
                case nameof(Tool.SellerId):
                    SellerValidationMessage = error.Message;
                    break;
                case nameof(Tool.OriginalCostAmount):
                case nameof(Tool.OriginalCostCurrency):
                    OriginalCostValidationMessage = error.Message;
                    break;
                case nameof(Tool.CostUsd):
                case nameof(Tool.CostEur):
                case nameof(Tool.CostLocal):
                case nameof(Tool.LocalCurrencyCode):
                    ConvertedCostValidationMessage = error.Message;
                    break;
                case nameof(Tool.ProductUrl):
                    ProductUrlValidationMessage = error.Message;
                    break;
                case nameof(Tool.SerialNumber):
                    SerialNumberValidationMessage = error.Message;
                    break;
                case nameof(Tool.WarrantyExpirationDate):
                    WarrantyValidationMessage = error.Message;
                    break;
                case nameof(Tool.Notes):
                    NotesValidationMessage = error.Message;
                    break;
            }
        }
    }

    private void ClearValidationMessages()
    {
        NameValidationMessage = null;
        ManufacturerValidationMessage = null;
        CategoryValidationMessage = null;
        ProductCodeValidationMessage = null;
        DescriptionValidationMessage = null;
        QuantityValidationMessage = null;
        StatusValidationMessage = null;
        ConditionValidationMessage = null;
        StorageLocationValidationMessage = null;
        SellerValidationMessage = null;
        OriginalCostValidationMessage = null;
        ConvertedCostValidationMessage = null;
        ProductUrlValidationMessage = null;
        SerialNumberValidationMessage = null;
        WarrantyValidationMessage = null;
        NotesValidationMessage = null;
        FormValidationMessage = null;
    }

    private void UpdateMode()
    {
        Title = IsEditMode ? "Edit Tool" : "Add Tool";
        Subtitle = IsEditMode ? "Update workshop inventory" : "Create a workshop inventory item";
        OnPropertyChanged(nameof(IsEditMode));
        OnPropertyChanged(nameof(SaveButtonText));
    }

    partial void OnToolIdChanged(int? value) => UpdateMode();

    partial void OnNameValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasNameValidationMessage));

    partial void OnManufacturerValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasManufacturerValidationMessage));

    partial void OnCategoryValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasCategoryValidationMessage));

    partial void OnProductCodeValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasProductCodeValidationMessage));

    partial void OnDescriptionValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasDescriptionValidationMessage));

    partial void OnQuantityValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasQuantityValidationMessage));

    partial void OnStatusValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasStatusValidationMessage));

    partial void OnConditionValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasConditionValidationMessage));

    partial void OnStorageLocationValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasStorageLocationValidationMessage));

    partial void OnSellerValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasSellerValidationMessage));

    partial void OnOriginalCostValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasOriginalCostValidationMessage));

    partial void OnConvertedCostValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasConvertedCostValidationMessage));

    partial void OnProductUrlValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasProductUrlValidationMessage));

    partial void OnSerialNumberValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasSerialNumberValidationMessage));

    partial void OnWarrantyValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasWarrantyValidationMessage));

    partial void OnNotesValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasNotesValidationMessage));

    partial void OnFormValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasFormValidationMessage));

    partial void OnOriginalCostAmountTextChanged(string? value) =>
        FormatAmountText(value, formatted => OriginalCostAmountText = formatted);

    partial void OnCostUsdTextChanged(string? value) =>
        FormatAmountText(value, formatted => CostUsdText = formatted);

    partial void OnCostEurTextChanged(string? value) =>
        FormatAmountText(value, formatted => CostEurText = formatted);

    partial void OnCostLocalTextChanged(string? value) =>
        FormatAmountText(value, formatted => CostLocalText = formatted);

    private void OnLocalCurrencyChanged(object? sender, LocalCurrencyChangedEventArgs e)
    {
        if (!IsEditMode && string.IsNullOrWhiteSpace(CostLocalText))
        {
            _currentLocalCurrencyCode = e.CurrentCurrencyCode;
        }
        RefreshCurrencyOptions();
        OnPropertyChanged(nameof(LocalCurrencyCostLabel));
    }

    private void RefreshCurrencyOptions()
    {
        var supportedCodes =
            CurrencyOptionsValidator.GetSupportedCurrencyCodes(_currencyOptions);

        foreach (var code in supportedCodes)
        {
            if (FindCurrency(code) is null)
            {
                Currencies.Add(new CurrencyOption(code, CurrencyCode.Parse(code)));
            }
        }
    }

    private CurrencyOption? FindCurrency(string? code)
    {
        return CurrencyCode.TryCreate(code, out var currency)
            ? Currencies.FirstOrDefault(option => option.Currency == currency)
            : null;
    }

    private CurrencyOption FindOrAddCurrency(CurrencyCode currency)
    {
        var existing = Currencies.FirstOrDefault(option => option.Currency == currency);
        if (existing is not null)
        {
            return existing;
        }

        var option = new CurrencyOption($"{currency.Value} (saved)", currency);
        Currencies.Add(option);
        return option;
    }

    private string GetValidLocalCurrencyCode(string? code)
    {
        return CurrencyCode.TryCreate(code, out var currency)
            ? currency.Value
            : string.Empty;
    }

    private static void ValidateLength(
        string? value,
        int maxLength,
        string label,
        Action<string> setMessage,
        ref bool isValid)
    {
        if (value is null || value.Trim().Length <= maxLength)
        {
            return;
        }

        setMessage($"{label} must be {maxLength} characters or fewer.");
        isValid = false;
    }

    private static async Task ReplaceAsync<T>(
        ObservableCollection<T> target,
        Task<IReadOnlyList<T>> sourceTask, CancellationToken cancellationToken)
    {
        var source = await sourceTask;
        cancellationToken.ThrowIfCancellationRequested();
        target.Clear();

        foreach (var item in source)
        {
            target.Add(item);
        }
    }

    private static LookupItemDto? FindById(
        IEnumerable<LookupItemDto> values,
        int? id)
    {
        return id.HasValue
            ? values.FirstOrDefault(value => value.Id == id.Value)
            : null;
    }

    private static WorkshopLookupValueDto? FindById(
        IEnumerable<WorkshopLookupValueDto> values,
        int? id)
    {
        return id.HasValue
            ? values.FirstOrDefault(value => value.Id == id.Value)
            : null;
    }

    private static LookupItemDto? FindOrAdd(
        ObservableCollection<LookupItemDto> values,
        int? id,
        string? name)
    {
        var existing = FindById(values, id);
        if (existing is not null || !id.HasValue || string.IsNullOrWhiteSpace(name))
        {
            return existing;
        }

        var value = new LookupItemDto(id.Value, name, false);
        values.Add(value);
        return value;
    }

    private static WorkshopLookupValueDto? FindOrAdd(
        ObservableCollection<WorkshopLookupValueDto> values,
        int? id,
        string? name)
    {
        var existing = FindById(values, id);
        if (existing is not null || !id.HasValue || string.IsNullOrWhiteSpace(name))
        {
            return existing;
        }

        var value = new WorkshopLookupValueDto(
            id.Value,
            name,
            null,
            0,
            false,
            default,
            default);
        values.Add(value);
        return value;
    }

    private static bool TryReadAmount(
        string? text,
        string fieldName,
        out decimal? amount,
        out string? message)
    {
        amount = null;
        message = null;

        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!decimal.TryParse(
                text.Trim(),
                NumberStyles.Number,
                CultureInfo.CurrentCulture,
                out var parsed)
            && !decimal.TryParse(
                text.Trim(),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out parsed))
        {
            message = $"{fieldName} must be a valid number.";
            return false;
        }

        if (parsed < 0)
        {
            message = $"{fieldName} cannot be negative.";
            return false;
        }

        amount = parsed;
        return true;
    }

    private static string? FormatAmount(decimal? amount)
    {
        return amount?.ToString("0.00##########################", CultureInfo.CurrentCulture);
    }

    private void FormatAmountText(string? text, Action<string?> update)
    {
        if (_isFormattingAmountText
            || !TryReadAmount(text, "Amount", out var amount, out _)
            || !amount.HasValue)
        {
            return;
        }

        var formatted = FormatAmount(amount);
        if (string.Equals(text, formatted, StringComparison.Ordinal))
        {
            return;
        }

        _isFormattingAmountText = true;
        try
        {
            update(formatted);
        }
        finally
        {
            _isFormattingAmountText = false;
        }
    }

    private static DateTimeOffset? ToDateTimeOffset(DateOnly? date)
    {
        return date.HasValue
            ? new DateTimeOffset(date.Value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            : null;
    }

    private static DateOnly? ToDateOnly(DateTimeOffset? date)
    {
        return date.HasValue ? DateOnly.FromDateTime(date.Value.DateTime) : null;
    }

    private static string? ToNullIfWhiteSpace(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static bool HasMessage(string? message)
    {
        return !string.IsNullOrWhiteSpace(message);
    }

    protected override object?[] CaptureDraft() =>
    [
        Text(Name), SelectedManufacturer?.Id, Text(ProductCode), SelectedCategory?.Id,
        Text(Description), Integer(QuantityText), SelectedStatus?.Status, SelectedCondition?.Condition,
        SelectedStorageLocation?.Id, Date(PurchaseDate), SelectedSeller?.Id,
        Number(OriginalCostAmountText), SelectedOriginalCostCurrency?.Currency,
        Number(CostUsdText), Number(CostEurText), Number(CostLocalText),
        Text(CostLocalText) is null ? null : _currentLocalCurrencyCode, ExchangeRateUpdatedAt,
        Text(ProductUrl), Text(SerialNumber), Date(WarrantyExpirationDate),
        IsFavorite, IsMaintenanceTrackingEnabled, Text(Notes)
    ];

    protected override void OnSessionEnded() => ResetFields();
}
