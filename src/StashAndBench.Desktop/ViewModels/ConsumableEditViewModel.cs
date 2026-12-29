using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StashAndBench.Application.ConsumablePhotos;
using StashAndBench.Application.Currencies;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.Results;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.Services;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Enums;
using StashAndBench.Domain.ValueObjects;

namespace StashAndBench.Desktop.ViewModels;

public sealed partial class ConsumableEditViewModel
    : InventoryEditorViewModelBase,
      IDisposable
{
    private IReadOnlyList<WorkshopLookupValueDto> _locationValues = [];
    private const int MaxNameLength = 200;
    private const int MaxProductCodeLength = 100;
    private const int MaxDescriptionLength = 2000;
    private const int MaxUrlLength = 2048;
    private const int MaxNotesLength = 4000;

    private readonly IWorkshopService _workshop;
    private readonly IKitLookupService _kitLookups;
    private readonly IWorkshopLookupService _workshopLookups;
    private readonly IUserDialogService _dialogs;
    private readonly ICurrencyConversionService _currencyConversionService;
    private readonly CurrencyOptions _currencyOptions;
    private readonly ILocalCurrencySettingsService _localCurrencySettings;
    private readonly IConsumablePhotoService? _photoService;
    private readonly IConsumablePhotoProcessor? _photoProcessor;
    private readonly IConsumablePhotoFileOpenService? _photoFiles;
    private readonly IConsumablePhotoBitmapService? _photoBitmaps;
    private readonly IConsumablePhotoPreviewService? _photoPreviewService;
    private readonly ILogger<ConsumableEditViewModel> _logger;
    private bool _lookupsLoaded;
    private bool _isFormattingAmountText;
    private string _currentLocalCurrencyCode;
    private bool _hadStoredPhoto;
    private ProcessedConsumablePhoto? _pendingPhoto;
    private ConsumablePhotoChangeKind _photoChangeKind;
    private byte[]? _photoContentForPreview;
    private CancellationTokenSource? _photoProcessingCancellation;

    [ObservableProperty]
    private int? consumableId;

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
    private ConsumableTrackingModeOption? selectedTrackingMode;

    [ObservableProperty]
    private string? currentQuantityText;

    [ObservableProperty]
    private ConsumableQuantityUnitOption? selectedQuantityUnit;

    [ObservableProperty]
    private ConsumableApproximateLevelOption? selectedApproximateLevel;

    [ObservableProperty]
    private string? minimumQuantityText;

    [ObservableProperty]
    private string? targetQuantityText;

    [ObservableProperty]
    private string? packageSizeText;

    [ObservableProperty]
    private WorkshopLookupValueDto? selectedStorageLocation;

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
    private DateTimeOffset? purchaseDate;

    [ObservableProperty]
    private DateTimeOffset? openedDate;

    [ObservableProperty]
    private DateTimeOffset? expirationDate;

    [ObservableProperty]
    private string? notes;

    [ObservableProperty]
    private string? notesValidationMessage;

    [ObservableProperty]
    private string statusText = "Ready";

    [ObservableProperty]
    private string? nameValidationMessage;

    [ObservableProperty]
    private string? categoryValidationMessage;

    [ObservableProperty]
    private string? trackingValidationMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowExactFields), nameof(HasInactiveStockError))]
    private string? currentQuantityValidationMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowExactFields), nameof(HasInactiveStockError))]
    private string? quantityUnitValidationMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLevelFields), nameof(HasInactiveStockError))]
    private string? approximateLevelValidationMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowExactFields), nameof(HasInactiveStockError))]
    private string? minimumQuantityValidationMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowExactFields), nameof(HasInactiveStockError))]
    private string? targetQuantityValidationMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowExactFields), nameof(HasInactiveStockError))]
    private string? packageSizeValidationMessage;

    [ObservableProperty]
    private string? originalCostValidationMessage;

    [ObservableProperty]
    private string? convertedCostValidationMessage;

    [ObservableProperty]
    private string? productUrlValidationMessage;

    [ObservableProperty]
    private string? lifecycleValidationMessage;

    [ObservableProperty]
    private string? formValidationMessage;

    [ObservableProperty]
    private IImage? photoPreview;

    [ObservableProperty]
    private string photoStatusText = "No photo selected.";

    [ObservableProperty]
    private string? photoValidationMessage;

    [ObservableProperty]
    private bool isProcessingPhoto;

    [ObservableProperty]
    private bool isPhotoCancellationRequested;

    [ObservableProperty]
    private bool isStoredPhotoUnavailable;

    public ConsumableEditViewModel(
        IWorkshopService workshop,
        IKitLookupService kitLookups,
        IWorkshopLookupService workshopLookups,
        IUserDialogService dialogs,
        ICurrencyConversionService currencyConversionService,
        CurrencyOptions options,
        ILocalCurrencySettingsService localCurrencySettings,
        IConsumablePhotoService? photoService = null,
        IConsumablePhotoProcessor? photoProcessor = null,
        IConsumablePhotoFileOpenService? photoFiles = null,
        IConsumablePhotoBitmapService? photoBitmaps = null,
        IConsumablePhotoPreviewService? photoPreviewService = null,
        ILogger<ConsumableEditViewModel>? logger = null)
        : base("Add Material", "Workshop stock inventory")
    {
        _workshop = workshop;
        _kitLookups = kitLookups;
        _workshopLookups = workshopLookups;
        _dialogs = dialogs;
        _currencyConversionService = currencyConversionService;
        _currencyOptions = options;
        _localCurrencySettings = localCurrencySettings;
        _photoService = photoService;
        _photoProcessor = photoProcessor;
        _photoFiles = photoFiles;
        _photoBitmaps = photoBitmaps;
        _photoPreviewService = photoPreviewService;
        _logger = logger ?? NullLogger<ConsumableEditViewModel>.Instance;
        CurrencyOptionsValidator.ValidateAndNormalize(_currencyOptions);
        _currentLocalCurrencyCode = _currencyOptions.LocalCurrency;
        _localCurrencySettings.LocalCurrencyChanged += OnLocalCurrencyChanged;

        foreach (var mode in Enum.GetValues<ConsumableTrackingMode>())
        {
            TrackingModes.Add(
                new ConsumableTrackingModeOption(mode.ToDisplayName(), mode));
        }

        foreach (var unit in Enum.GetValues<ConsumableQuantityUnit>())
        {
            QuantityUnits.Add(
                new ConsumableQuantityUnitOption(unit.ToDisplayName(), unit));
        }

        foreach (var level in Enum.GetValues<ConsumableApproximateLevel>())
        {
            ApproximateLevels.Add(
                new ConsumableApproximateLevelOption(level.ToDisplayName(), level));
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

    public ObservableCollection<ConsumableTrackingModeOption> TrackingModes { get; } =
        new();

    public ObservableCollection<ConsumableQuantityUnitOption> QuantityUnits { get; } =
        new();

    public ObservableCollection<ConsumableApproximateLevelOption> ApproximateLevels
    {
        get;
    } = new();

    public ObservableCollection<WorkshopLookupValueDto> StorageLocations { get; } =
        new();

    public ObservableCollection<LookupItemDto> Sellers { get; } = new();

    public ObservableCollection<CurrencyOption> Currencies { get; } = new();

    public override bool IsEditMode => ConsumableId.HasValue;

    public string SaveButtonText =>
        IsEditMode ? "Save changes" : "Save";

    public string ConversionRateDescription => ExchangeRateSource.Description;

    public string LocalCurrencyCostLabel => $"Cost {(_currentLocalCurrencyCode.Length > 0 ? _currentLocalCurrencyCode : "(currency unspecified)")}";

    public bool IsExactQuantity =>
        SelectedTrackingMode?.TrackingMode
        == ConsumableTrackingMode.ExactQuantity;

    public bool IsApproximateLevel =>
        SelectedTrackingMode?.TrackingMode
        == ConsumableTrackingMode.ApproximateLevel;

    public bool IsNotTracked =>
        SelectedTrackingMode?.TrackingMode
        == ConsumableTrackingMode.NotTracked;

    public bool ShowsPackageSize => IsExactQuantity || IsApproximateLevel;

    public bool HasPhotoPreview => PhotoPreview is not null;

    public bool HasNoPhotoPreview => PhotoPreview is null;

    public bool CanRemovePhoto =>
        (_hadStoredPhoto && _photoChangeKind != ConsumablePhotoChangeKind.Remove) || _pendingPhoto is not null;

    public bool CanRetryStoredPhoto => IsStoredPhotoUnavailable
        && _photoChangeKind == ConsumablePhotoChangeKind.Unchanged;

    public string PhotoChangeStatusText => _photoChangeKind switch
    {
        ConsumablePhotoChangeKind.Replace => "Pending photo replacement — saved only when you save the material.",
        ConsumablePhotoChangeKind.Remove => "Pending photo removal — saved only when you save the material.",
        _ => ""
    };

    public string PhotoProcessingText => IsPhotoCancellationRequested
        ? "Canceling photo processing… The previous photo choice will be kept."
        : "Processing photo… You can cancel and keep the previous photo choice.";

    public string SelectPhotoButtonText =>
        CanRemovePhoto ? "Replace photo" : "Select photo";

    public string TrackingHelpText => SelectedTrackingMode?.TrackingMode switch
    {
        ConsumableTrackingMode.ExactQuantity =>
            "Exact stock uses current and minimum quantities to calculate status.",
        ConsumableTrackingMode.ApproximateLevel =>
            "Approximate stock uses the selected level. Exact values are preserved but inactive.",
        _ =>
            "Stock status and low-stock calculations are unavailable. Existing stock values are preserved."
    };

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
            await _dialogs.ShowErrorAsync("Could not open material editor",
                category.HasValue
                    ? "Your item was saved. The next form could not be opened. Choose Add in Inventory to try again."
                    : "The editor could not be prepared. Try again.", ex);
            return false;
        }
    }

    public async Task<bool> LoadForEditAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        using var operation = BeginLoad(cancellationToken);
        if (operation is null) return false;
        cancellationToken = operation.Token;

        StatusText = "Loading material";
        try
        {
            await EnsureLookupsLoadedAsync(cancellationToken, forceReload: true);
            var consumable = await _workshop.GetConsumableAsync(id, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (consumable is null)
            {
                await _dialogs.ShowErrorAsync(
                    "Material not found",
                    "The selected material no longer exists.");
                return false;
            }

            ApplyConsumable(consumable);
            await LoadStoredPhotoAsync(id, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            AcceptDraft();
            StatusText = "Ready";
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!operation.IsCurrent) return false;
            StatusText = "Could not load material";
            await _dialogs.ShowErrorAsync(
                "Could not load material",
                "The material could not be loaded for editing.",
                ex);
            return false;
        }
        finally
        {
            if (operation.OwnsSession && !IsSessionReady) ResetFields();
        }
    }

    protected override async Task PersistAsync(Action<int> saved, CancellationToken cancellationToken)
    {
        using var operation = BeginOperation("Save", cancellationToken);
        if (operation is null) return;
        cancellationToken = operation.Token;
        if (!TryCreateConsumable(out var consumable))
        {
            StatusText = "Fix validation errors";
            return;
        }

        StatusText = IsEditMode ? "Saving material" : "Adding material";
        try
        {
            var result = IsEditMode
                ? await _workshop.UpdateConsumableAsync(
                    ConsumableId!.Value,
                    consumable,
                    CreatePhotoChange(),
                    cancellationToken)
                : await _workshop.CreateConsumableAsync(
                    consumable,
                    _pendingPhoto,
                    cancellationToken);

            if (!operation.IsCurrent) return;
            if (result.IsMissing)
            {
                FormValidationMessage = "The material no longer exists.";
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

            StatusText = "Material saved";
            var savedId = result.Value.Id;
            ConsumableId = savedId;
            if (_photoChangeKind != ConsumablePhotoChangeKind.Unchanged)
            {
                _hadStoredPhoto = _photoChangeKind == ConsumablePhotoChangeKind.Replace;
                PhotoStatusText = _hadStoredPhoto ? "Photo saved." : "No photo selected.";
            }
            _photoChangeKind = ConsumablePhotoChangeKind.Unchanged;
            _pendingPhoto = null;
            NotifyPhotoStateChanged();
            CompleteSave(() => saved(savedId));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!operation.IsCurrent) return;
            FormValidationMessage =
                "The material could not be saved. Review the form and try again.";
            StatusText = "Could not save material";
            await _dialogs.ShowErrorAsync(
                "Could not save material",
                FormValidationMessage,
                ex);
        }

    }

    [RelayCommand]
    private async Task ResetAsync(CancellationToken cancellationToken)
    {
        if (!await CanLeaveAsync(_dialogs, "reset this form")) return;
        var id = ConsumableId;
        EndSession();
        if (id.HasValue)
        {
            await LoadForEditAsync(id.Value, cancellationToken);
        }
        else
        {
            await StartNewAsync(cancellationToken);
        }
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        if (!await CanLeaveAsync(_dialogs, "leave this editor")) return;
        EndSession();
        CancelRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task SelectPhotoAsync(CancellationToken cancellationToken)
    {
        using var operation = BeginOperation("Photo", cancellationToken);
        if (operation is null) return;
        cancellationToken = operation.Token;
        if (_photoFiles is null
            || _photoProcessor is null
            || _photoBitmaps is null)
        {
            PhotoValidationMessage =
                "Photo selection is not available in this application session.";
            return;
        }

        _photoProcessingCancellation?.Cancel();
        var processingCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _photoProcessingCancellation = processingCancellation;
        IsPhotoCancellationRequested = false;

        try
        {
            await using var selection =
                await _photoFiles.SelectAsync(processingCancellation.Token);
            processingCancellation.Token.ThrowIfCancellationRequested();
            if (!operation.IsCurrent) return;
            if (selection is null)
            {
                return;
            }

            IsProcessingPhoto = true;

            StatusText = "Processing photo";
            PhotoValidationMessage = null;

            var processed = await Task.Run(
                () => _photoProcessor.ProcessAsync(
                    selection.Content,
                    processingCancellation.Token),
                processingCancellation.Token);
            processingCancellation.Token.ThrowIfCancellationRequested();
            if (!operation.IsCurrent) return;
            if (!_photoBitmaps.TryCreate(processed.Content, out var preview)
                || preview is null)
            {
                throw new ConsumablePhotoProcessingException(
                    ConsumablePhotoProcessingError.DecodeFailed,
                    "The processed photo could not be previewed.");
            }

            ReplacePhotoPreview(preview);
            _pendingPhoto = processed;
            _photoContentForPreview = processed.Content;
            _photoChangeKind = ConsumablePhotoChangeKind.Replace;
            IsStoredPhotoUnavailable = false;
            PhotoStatusText =
                $"{selection.FileName} · {processed.Width} × {processed.Height} · "
                + $"{FormatBytes(processed.Content.Length)}";
            operation.PhotoAccepted = true;
            StatusText = "Photo ready";
            NotifyPhotoStateChanged();
        }
        catch (OperationCanceledException)
        {
            if (operation.OwnsSession)
            {
                StatusText = "Photo selection canceled";
                PhotoValidationMessage = "Photo selection canceled. The previous photo choice is unchanged.";
            }
        }
        catch (ConsumablePhotoProcessingException ex)
        {
            if (!operation.IsCurrent) return;
            _logger.LogWarning(
                ex,
                "Material photo processing failed with {ProcessingError}.",
                ex.Error);
            PhotoValidationMessage = ex.Message + " Choose another file to retry. The previous photo choice is unchanged.";
            StatusText = "Photo not changed";
        }
        catch (Exception ex)
        {
            if (!operation.IsCurrent) return;
            _logger.LogWarning(ex, "Could not read the selected material photo.");
            PhotoValidationMessage =
                "The selected photo could not be read. Choose another file to retry. The previous photo choice is unchanged.";
            StatusText = "Photo not changed";
        }
        finally
        {
            if (ReferenceEquals(
                    _photoProcessingCancellation,
                    processingCancellation))
            {
                _photoProcessingCancellation = null;
            }

            processingCancellation.Dispose();
            if (operation.OwnsSession)
            {
                IsProcessingPhoto = false;
                IsPhotoCancellationRequested = false;
            }

        }
    }

    [RelayCommand]
    private void CancelPhotoProcessing()
    {
        if (!IsProcessingPhoto || _photoProcessingCancellation is null) return;
        IsPhotoCancellationRequested = true;
        _photoProcessingCancellation.Cancel();
    }

    [RelayCommand]
    private async Task RetryStoredPhotoAsync(CancellationToken cancellationToken)
    {
        if (!CanRetryStoredPhoto || ConsumableId is not { } id) return;
        using var operation = BeginOperation("PhotoRetry", cancellationToken);
        if (operation is null) return;
        try { await LoadStoredPhotoAsync(id, operation.Token); }
        catch (OperationCanceledException) { }
    }

    [RelayCommand]
    private void RemovePhoto()
    {
        if (!CanStartOperation) return;
        ReplacePhotoPreview(null);
        _pendingPhoto = null;
        _photoContentForPreview = null;
        _photoChangeKind = _hadStoredPhoto
            ? ConsumablePhotoChangeKind.Remove
            : ConsumablePhotoChangeKind.Unchanged;
        PhotoStatusText = _hadStoredPhoto
            ? "The stored photo will be removed when you save."
            : "No photo selected.";
        PhotoValidationMessage = null;
        IsStoredPhotoUnavailable = false;
        NotifyPhotoStateChanged();
    }

    [RelayCommand]
    private async Task OpenPhotoPreviewAsync(CancellationToken cancellationToken)
    {
        if (_photoPreviewService is null || _photoContentForPreview is null)
        {
            return;
        }

        var content = _photoContentForPreview;
        try
        {
            if (!await _photoPreviewService.ShowAsync(
                    string.IsNullOrWhiteSpace(Name)
                        ? "Material photo"
                        : $"{Name} photo",
                    content,
                    cancellationToken) && ReferenceEquals(content, _photoContentForPreview))
            {
                PhotoValidationMessage = "The photo preview could not be opened. Try Open preview again or choose another file. Your photo choice is unchanged.";
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not open the material photo preview.");
            if (ReferenceEquals(content, _photoContentForPreview))
                PhotoValidationMessage = "The photo preview could not be opened. Try Open preview again. Your photo choice is unchanged.";
        }
    }

    [RelayCommand]
    private void ClearManufacturer() => SelectedManufacturer = null;

    [RelayCommand]
    private void ClearStorageLocation() => SelectedStorageLocation = null;

    [RelayCommand]
    private void ClearSeller() => SelectedSeller = null;

    [RelayCommand]
    private void ClearOriginalCostCurrency() =>
        SelectedOriginalCostCurrency = null;

    [RelayCommand]
    private async Task RecalculateCurrenciesAsync(
        CancellationToken cancellationToken)
    {
        using var operation = BeginOperation("Convert", cancellationToken);
        if (operation is null) return;
        cancellationToken = operation.Token;
        OriginalCostValidationMessage = null;
        ConvertedCostValidationMessage = null;
        if (!TryReadNonNegativeAmount(
                OriginalCostAmountText,
                "Original cost amount",
                out var amount,
                out var message)
            || !amount.HasValue)
        {
            OriginalCostValidationMessage =
                message
                ?? "Original cost amount is required before recalculating currencies.";
            return;
        }

        if (SelectedOriginalCostCurrency is null)
        {
            OriginalCostValidationMessage =
                "Original cost currency is required before recalculating currencies.";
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
        }

    }

    private bool TryCreateConsumable(out Consumable consumable)
    {
        ClearValidation();
        var isValid = true;
        var trimmedName = Name.Trim();
        ValidateRequiredText(
            trimmedName,
            MaxNameLength,
            "Material name",
            message => NameValidationMessage = message,
            ref isValid);
        ValidateOptionalText(
            ProductCode,
            MaxProductCodeLength,
            "Product code",
            message => FormValidationMessage = message,
            ref isValid);
        ValidateOptionalText(
            Description,
            MaxDescriptionLength,
            "Description",
            message => FormValidationMessage = message,
            ref isValid);
        ValidateOptionalText(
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

        if (SelectedTrackingMode is null)
        {
            TrackingValidationMessage = "Tracking mode is required.";
            isValid = false;
        }

        var currentValid = TryReadAmount(
            CurrentQuantityText,
            out var currentQuantity);
        var minimumValid = TryReadAmount(
            MinimumQuantityText,
            out var minimumQuantity);
        var targetValid = TryReadAmount(
            TargetQuantityText,
            out var targetQuantity);
        if (!currentValid)
        {
            CurrentQuantityValidationMessage = "Current quantity must be a number.";
            isValid = false;
        }

        if (!minimumValid)
        {
            MinimumQuantityValidationMessage = "Minimum quantity must be a number.";
            isValid = false;
        }

        if (!targetValid)
        {
            TargetQuantityValidationMessage = "Target quantity must be a number.";
            isValid = false;
        }

        if (IsExactQuantity)
        {
            if (!currentQuantity.HasValue)
            {
                CurrentQuantityValidationMessage = "Current quantity is required.";
                isValid = false;
            }
            else if (currentQuantity < 0)
            {
                CurrentQuantityValidationMessage =
                    "Current quantity cannot be negative.";
                isValid = false;
            }

            if (SelectedQuantityUnit is null)
            {
                QuantityUnitValidationMessage = "Quantity unit is required.";
                isValid = false;
            }

            if (minimumQuantity < 0)
            {
                MinimumQuantityValidationMessage =
                    "Minimum quantity cannot be negative.";
                isValid = false;
            }

            if (targetQuantity < 0)
            {
                TargetQuantityValidationMessage =
                    "Target quantity cannot be negative.";
                isValid = false;
            }

            if (minimumQuantity.HasValue
                && targetQuantity.HasValue
                && targetQuantity < minimumQuantity)
            {
                TargetQuantityValidationMessage =
                    "Target quantity cannot be less than minimum quantity.";
                isValid = false;
            }
        }
        else if (IsApproximateLevel && SelectedApproximateLevel is null)
        {
            ApproximateLevelValidationMessage =
                "Approximate level is required.";
            isValid = false;
        }

        if (!TryReadNonNegativeAmount(
                PackageSizeText,
                "Package size",
                out var packageSize,
                out var packageMessage))
        {
            PackageSizeValidationMessage = packageMessage;
            isValid = false;
        }

        var validOriginal = TryReadNonNegativeAmount(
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

        var validUsd = TryReadNonNegativeAmount(
            CostUsdText,
            "Cost USD",
            out var costUsd,
            out var usdMessage);
        var validEur = TryReadNonNegativeAmount(
            CostEurText,
            "Cost EUR",
            out var costEur,
            out var eurMessage);
        var validLocal = TryReadNonNegativeAmount(
            CostLocalText,
            LocalCurrencyCostLabel,
            out var costLocal,
            out var localMessage);
        ConvertedCostInput = !validUsd ? nameof(CostUsdText) : !validEur ? nameof(CostEurText) : nameof(CostLocalText);
        if (!validUsd || !validEur || !validLocal)
        {
            ConvertedCostValidationMessage =
                usdMessage ?? eurMessage ?? localMessage;
            isValid = false;
        }
        else if (costLocal.HasValue && !CurrencyCode.TryCreate(_currentLocalCurrencyCode, out _))
        {
            ConvertedCostValidationMessage = "Local currency code is required when local cost is entered. Recalculate to assign the preferred currency.";
            isValid = false;
        }

        var trimmedUrl = ToNullIfWhiteSpace(ProductUrl);
        if (trimmedUrl?.Length > MaxUrlLength
            || trimmedUrl is not null
                && (!Uri.TryCreate(trimmedUrl, UriKind.Absolute, out var uri)
                    || uri.Scheme is not ("http" or "https")))
        {
            ProductUrlValidationMessage =
                "Product URL must be a valid HTTP or HTTPS URL.";
            isValid = false;
        }

        var purchaseDate = ToDateOnly(PurchaseDate);
        var openedDate = ToDateOnly(OpenedDate);
        var expirationDate = ToDateOnly(ExpirationDate);
        if (expirationDate.HasValue
            && (purchaseDate.HasValue && expirationDate < purchaseDate
                || openedDate.HasValue && expirationDate < openedDate))
        {
            LifecycleValidationMessage =
                "Expiration date cannot be earlier than purchase or opened date.";
            isValid = false;
        }

        consumable = new Consumable
        {
            Name = trimmedName,
            ManufacturerId = SelectedManufacturer?.Id,
            ProductCode = ToNullIfWhiteSpace(ProductCode),
            ConsumableCategoryId = SelectedCategory?.Id ?? 0,
            Description = ToNullIfWhiteSpace(Description),
            TrackingMode = SelectedTrackingMode?.TrackingMode
                ?? ConsumableTrackingMode.NotTracked,
            CurrentQuantity = currentQuantity,
            QuantityUnit = SelectedQuantityUnit?.QuantityUnit,
            ApproximateLevel = SelectedApproximateLevel?.ApproximateLevel,
            MinimumQuantity = minimumQuantity,
            TargetQuantity = targetQuantity,
            PackageSize = packageSize,
            StorageLocationId = SelectedStorageLocation?.Id,
            SellerId = SelectedSeller?.Id,
            OriginalCostAmount = originalCost,
            OriginalCostCurrency = SelectedOriginalCostCurrency?.Currency,
            CostUsd = costUsd,
            CostEur = costEur,
            CostLocal = costLocal,
            LocalCurrencyCode =
                GetValidLocalCurrencyCode(_currentLocalCurrencyCode),
            ExchangeRateUpdatedAt = ExchangeRateUpdatedAt,
            ProductUrl = trimmedUrl,
            PurchaseDate = purchaseDate,
            OpenedDate = openedDate,
            ExpirationDate = expirationDate,
            Notes = ToNullIfWhiteSpace(Notes)
        };

        return isValid;
    }

    private async Task EnsureLookupsLoadedAsync(
        CancellationToken cancellationToken,
        bool forceReload)
    {
        if (_lookupsLoaded && !forceReload)
        {
            return;
        }

        var manufacturers = await _kitLookups.ListManufacturersAsync(false, cancellationToken);
        var sellers = await _kitLookups.ListSellersAsync(false, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        SelectedManufacturer = LookupChoices.Replace(Manufacturers, manufacturers, IsSessionReady ? SelectedManufacturer : null, true);
        SelectedSeller = LookupChoices.Replace(Sellers, sellers, IsSessionReady ? SelectedSeller : null, true);
        await ReplaceAsync(
            Categories,
            _workshopLookups.ListAsync(
                WorkshopLookupType.ConsumableCategory,
                activeOnly: true,
                cancellationToken), cancellationToken);
        var locations = await _workshopLookups.ListAsync(WorkshopLookupType.StorageLocation, false, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        _locationValues = locations;
        SelectedStorageLocation = LookupChoices.ReplaceWorkshopValues(StorageLocations, locations,
            IsSessionReady ? SelectedStorageLocation : null);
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
            var categories = await _workshopLookups.ListAsync(WorkshopLookupType.ConsumableCategory, false, token);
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

    private void ApplyConsumable(Consumable consumable)
    {
        ConsumableId = consumable.Id;
        Name = consumable.Name;
        SelectedManufacturer = FindOrAdd(
            Manufacturers,
            consumable.ManufacturerId,
            consumable.Manufacturer?.Name);
        ProductCode = consumable.ProductCode;
        SelectedCategory = FindOrAdd(
            Categories,
            consumable.ConsumableCategoryId,
            consumable.ConsumableCategory?.Name);
        Description = consumable.Description;
        SelectedTrackingMode = TrackingModes.FirstOrDefault(
            mode => mode.TrackingMode == consumable.TrackingMode);
        CurrentQuantityText = FormatQuantity(consumable.CurrentQuantity);
        SelectedQuantityUnit = QuantityUnits.FirstOrDefault(
            unit => unit.QuantityUnit == consumable.QuantityUnit);
        SelectedApproximateLevel = ApproximateLevels.FirstOrDefault(
            level => level.ApproximateLevel == consumable.ApproximateLevel);
        MinimumQuantityText = FormatQuantity(consumable.MinimumQuantity);
        TargetQuantityText = FormatQuantity(consumable.TargetQuantity);
        PackageSizeText = FormatQuantity(consumable.PackageSize);
        SelectedStorageLocation = LookupChoices.ReplaceWorkshopValues(StorageLocations, _locationValues,
            _locationValues.FirstOrDefault(value => value.Id == consumable.StorageLocationId));
        SelectedSeller = FindOrAdd(
            Sellers,
            consumable.SellerId,
            consumable.Seller?.Name);
        OriginalCostAmountText = FormatAmount(consumable.OriginalCostAmount);
        SelectedOriginalCostCurrency = consumable.OriginalCostCurrency.HasValue
            ? FindOrAddCurrency(consumable.OriginalCostCurrency.Value)
            : null;
        CostUsdText = FormatAmount(consumable.CostUsd);
        CostEurText = FormatAmount(consumable.CostEur);
        CostLocalText = FormatAmount(consumable.CostLocal);
        _currentLocalCurrencyCode =
            GetValidLocalCurrencyCode(consumable.LocalCurrencyCode);
        ExchangeRateUpdatedAt = consumable.ExchangeRateUpdatedAt;
        ProductUrl = consumable.ProductUrl;
        PurchaseDate = ToDateTimeOffset(consumable.PurchaseDate);
        OpenedDate = ToDateTimeOffset(consumable.OpenedDate);
        ExpirationDate = ToDateTimeOffset(consumable.ExpirationDate);
        Notes = consumable.Notes;
        ClearValidation();
        NotifyModeChanged();
    }

    private async Task LoadStoredPhotoAsync(
        int consumableId,
        CancellationToken cancellationToken)
    {
        ClearPhotoState();
        if (_photoService is null)
        {
            return;
        }

        try
        {
            var photo = await _photoService.GetAsync(consumableId, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (photo is null)
            {
                return;
            }

            _hadStoredPhoto = true;
            _photoContentForPreview = photo.Content;
            PhotoStatusText =
                $"Stored photo · {photo.Width} × {photo.Height} · "
                + FormatBytes(photo.ContentLength);

            if (_photoBitmaps?.TryCreate(photo.Content, out var preview) == true
                && preview is not null)
            {
                ReplacePhotoPreview(preview);
            }
            else
            {
                IsStoredPhotoUnavailable = true;
                PhotoValidationMessage =
                    "The stored photo cannot be displayed. Retry loading photo, or choose another file. It stays saved unless you replace or remove it.";
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _logger.LogWarning(ex, "Could not load the stored photo for material {ConsumableId}.", consumableId);
            _hadStoredPhoto = true;
            IsStoredPhotoUnavailable = true;
            PhotoStatusText = "Stored photo unavailable.";
            PhotoValidationMessage = "The photo could not be loaded. Retry loading photo. You can edit and save other fields; the saved photo stays unchanged.";
        }
        NotifyPhotoStateChanged();
    }

    public bool HasPhotoChange => _photoChangeKind != ConsumablePhotoChangeKind.Unchanged;

    public bool ShowExactFields => IsExactQuantity || CurrentQuantityValidationMessage is not null
        || QuantityUnitValidationMessage is not null || MinimumQuantityValidationMessage is not null
        || TargetQuantityValidationMessage is not null || PackageSizeValidationMessage is not null && IsNotTracked;

    public bool ShowLevelFields => IsApproximateLevel || ApproximateLevelValidationMessage is not null;

    public bool HasInactiveStockError => ShowExactFields && !IsExactQuantity || ShowLevelFields && !IsApproximateLevel;

    private ConsumablePhotoChange CreatePhotoChange()
    {
        return _photoChangeKind switch
        {
            ConsumablePhotoChangeKind.Replace when _pendingPhoto is not null =>
                ConsumablePhotoChange.Replace(_pendingPhoto),
            ConsumablePhotoChangeKind.Remove => ConsumablePhotoChange.Remove,
            _ => ConsumablePhotoChange.Unchanged
        };
    }

    private void ClearPhotoState()
    {
        _photoProcessingCancellation?.Cancel();
        IsProcessingPhoto = false;
        IsPhotoCancellationRequested = false;
        IsStoredPhotoUnavailable = false;
        ReplacePhotoPreview(null);
        _hadStoredPhoto = false;
        _pendingPhoto = null;
        _photoContentForPreview = null;
        _photoChangeKind = ConsumablePhotoChangeKind.Unchanged;
        PhotoStatusText = "No photo selected.";
        PhotoValidationMessage = null;
        NotifyPhotoStateChanged();
    }

    private void ReplacePhotoPreview(IImage? preview)
    {
        var previous = PhotoPreview;
        PhotoPreview = preview;
        (previous as IDisposable)?.Dispose();
    }

    private void NotifyPhotoStateChanged()
    {
        OnPropertyChanged(nameof(HasPhotoPreview));
        OnPropertyChanged(nameof(HasNoPhotoPreview));
        OnPropertyChanged(nameof(CanRemovePhoto));
        OnPropertyChanged(nameof(SelectPhotoButtonText));
        OnPropertyChanged(nameof(PhotoChangeStatusText));
        OnPropertyChanged(nameof(HasPhotoChange));
        OnPropertyChanged(nameof(CanRetryStoredPhoto));
    }

    partial void OnIsStoredPhotoUnavailableChanged(bool value) => NotifyPhotoStateChanged();
    partial void OnIsPhotoCancellationRequestedChanged(bool value) => OnPropertyChanged(nameof(PhotoProcessingText));

    private static string FormatBytes(int bytes)
    {
        return bytes >= 1024 * 1024
            ? $"{bytes / (1024d * 1024d):0.##} MB"
            : $"{Math.Max(1, bytes / 1024d):0.#} KB";
    }

    private void ResetFields()
    {
        ClearPhotoState();
        ConsumableId = null;
        Name = string.Empty;
        SelectedManufacturer = null;
        ProductCode = null;
        SelectedCategory = null;
        Description = null;
        SelectedTrackingMode = TrackingModes.First(
            mode => mode.TrackingMode == ConsumableTrackingMode.NotTracked);
        CurrentQuantityText = "0";
        SelectedQuantityUnit = QuantityUnits.FirstOrDefault(
            unit => unit.QuantityUnit == ConsumableQuantityUnit.Pieces);
        SelectedApproximateLevel = ApproximateLevels.FirstOrDefault(
            level => level.ApproximateLevel == ConsumableApproximateLevel.Unknown);
        MinimumQuantityText = null;
        TargetQuantityText = null;
        PackageSizeText = null;
        SelectedStorageLocation = null;
        SelectedSeller = null;
        OriginalCostAmountText = null;
        SelectedOriginalCostCurrency =
            FindCurrency(_currencyOptions.DefaultOriginalCurrency);
        CostUsdText = null;
        CostEurText = null;
        CostLocalText = null;
        _currentLocalCurrencyCode = _currencyOptions.LocalCurrency;
        ExchangeRateUpdatedAt = null;
        ProductUrl = null;
        PurchaseDate = null;
        OpenedDate = null;
        ExpirationDate = null;
        Notes = null;
        ClearValidation();
        NotifyModeChanged();
    }

    private void ApplyValidationErrors(IEnumerable<ValidationError> errors)
    {
        foreach (var error in errors)
        {
            switch (error.Field)
            {
                case nameof(Consumable.Name):
                    NameValidationMessage = error.Message;
                    break;
                case nameof(Consumable.ConsumableCategoryId):
                    CategoryValidationMessage = error.Message;
                    break;
                case nameof(Consumable.TrackingMode):
                    TrackingValidationMessage = error.Message;
                    break;
                case nameof(Consumable.CurrentQuantity):
                    CurrentQuantityValidationMessage = error.Message;
                    break;
                case nameof(Consumable.QuantityUnit):
                    QuantityUnitValidationMessage = error.Message;
                    break;
                case nameof(Consumable.ApproximateLevel):
                    ApproximateLevelValidationMessage = error.Message;
                    break;
                case nameof(Consumable.MinimumQuantity):
                    MinimumQuantityValidationMessage = error.Message;
                    break;
                case nameof(Consumable.TargetQuantity):
                    TargetQuantityValidationMessage = error.Message;
                    break;
                case nameof(Consumable.PackageSize):
                    PackageSizeValidationMessage = error.Message;
                    break;
                case nameof(Consumable.OriginalCostAmount):
                case nameof(Consumable.OriginalCostCurrency):
                    OriginalCostValidationMessage = error.Message;
                    break;
                case nameof(Consumable.CostUsd):
                case nameof(Consumable.CostEur):
                case nameof(Consumable.CostLocal):
                case nameof(Consumable.LocalCurrencyCode):
                    ConvertedCostValidationMessage = error.Message;
                    break;
                case nameof(Consumable.ProductUrl):
                    ProductUrlValidationMessage = error.Message;
                    break;
                case nameof(Consumable.Notes):
                    NotesValidationMessage = error.Message;
                    break;
                case nameof(Consumable.ExpirationDate):
                    LifecycleValidationMessage = error.Message;
                    break;
                default:
                    FormValidationMessage = error.Message;
                    break;
            }
        }
    }

    private void ClearValidation()
    {
        NameValidationMessage = null;
        CategoryValidationMessage = null;
        TrackingValidationMessage = null;
        CurrentQuantityValidationMessage = null;
        QuantityUnitValidationMessage = null;
        ApproximateLevelValidationMessage = null;
        MinimumQuantityValidationMessage = null;
        TargetQuantityValidationMessage = null;
        PackageSizeValidationMessage = null;
        OriginalCostValidationMessage = null;
        ConvertedCostValidationMessage = null;
        ProductUrlValidationMessage = null;
        LifecycleValidationMessage = null;
        NotesValidationMessage = null;
        FormValidationMessage = null;
    }

    private void NotifyModeChanged()
    {
        Title = IsEditMode ? "Edit Material" : "Add Material";
        Subtitle = IsEditMode
            ? "Update workshop stock"
            : "Create a workshop stock item";
        OnPropertyChanged(nameof(IsEditMode));
        OnPropertyChanged(nameof(SaveButtonText));
        OnPropertyChanged(nameof(ShowExactFields));
        OnPropertyChanged(nameof(ShowLevelFields));
        OnPropertyChanged(nameof(HasInactiveStockError));
        OnPropertyChanged(nameof(IsExactQuantity));
        OnPropertyChanged(nameof(IsApproximateLevel));
        OnPropertyChanged(nameof(IsNotTracked));
        OnPropertyChanged(nameof(ShowsPackageSize));
        OnPropertyChanged(nameof(TrackingHelpText));
        OnPropertyChanged(nameof(LocalCurrencyCostLabel));
    }

    partial void OnConsumableIdChanged(int? value) => NotifyModeChanged();

    partial void OnPhotoPreviewChanged(IImage? value) =>
        NotifyPhotoStateChanged();

    partial void OnSelectedTrackingModeChanged(
        ConsumableTrackingModeOption? value) => NotifyModeChanged();

    partial void OnOriginalCostAmountTextChanged(string? value) =>
        FormatAmountText(value, formatted => OriginalCostAmountText = formatted);

    partial void OnCostUsdTextChanged(string? value) =>
        FormatAmountText(value, formatted => CostUsdText = formatted);

    partial void OnCostEurTextChanged(string? value) =>
        FormatAmountText(value, formatted => CostEurText = formatted);

    partial void OnCostLocalTextChanged(string? value) =>
        FormatAmountText(value, formatted => CostLocalText = formatted);

    private void OnLocalCurrencyChanged(
        object? sender,
        LocalCurrencyChangedEventArgs e)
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
        foreach (var code in
            CurrencyOptionsValidator.GetSupportedCurrencyCodes(_currencyOptions))
        {
            if (FindCurrency(code) is null)
            {
                Currencies.Add(new CurrencyOption(code, CurrencyCode.Parse(code)));
            }
        }
    }

    public void Dispose()
    {
        _localCurrencySettings.LocalCurrencyChanged -= OnLocalCurrencyChanged;
        EndSession();
    }

    private CurrencyOption? FindCurrency(string? code) =>
        CurrencyCode.TryCreate(code, out var currency)
            ? Currencies.FirstOrDefault(option => option.Currency == currency)
            : null;

    private CurrencyOption FindOrAddCurrency(CurrencyCode currency)
    {
        var existing = Currencies.FirstOrDefault(
            option => option.Currency == currency);
        if (existing is not null)
        {
            return existing;
        }

        var option = new CurrencyOption($"{currency.Value} (saved)", currency);
        Currencies.Add(option);
        return option;
    }

    private string GetValidLocalCurrencyCode(string? code) =>
        CurrencyCode.TryCreate(code, out var currency)
            ? currency.Value
            : string.Empty;

    private static bool TryReadAmount(string? text, out decimal? amount)
    {
        amount = null;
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
            return false;
        }

        amount = parsed;
        return true;
    }

    private static bool TryReadNonNegativeAmount(
        string? text,
        string label,
        out decimal? amount,
        out string? message)
    {
        message = null;
        if (!TryReadAmount(text, out amount))
        {
            message = $"{label} must be a valid number.";
            return false;
        }

        if (amount < 0)
        {
            message = $"{label} cannot be negative.";
            return false;
        }

        return true;
    }

    private static void ValidateRequiredText(
        string value,
        int maxLength,
        string label,
        Action<string> setMessage,
        ref bool isValid)
    {
        if (value.Length == 0)
        {
            setMessage($"{label} is required.");
            isValid = false;
        }
        else if (value.Length > maxLength)
        {
            setMessage($"{label} must be {maxLength} characters or fewer.");
            isValid = false;
        }
    }

    private static void ValidateOptionalText(
        string? value,
        int maxLength,
        string label,
        Action<string> setMessage,
        ref bool isValid)
    {
        if (value?.Trim().Length > maxLength)
        {
            setMessage($"{label} must be {maxLength} characters or fewer.");
            isValid = false;
        }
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

    private static LookupItemDto? FindOrAdd(
        ObservableCollection<LookupItemDto> values,
        int? id,
        string? name)
    {
        var existing = id.HasValue
            ? values.FirstOrDefault(value => value.Id == id.Value)
            : null;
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
        var existing = id.HasValue
            ? values.FirstOrDefault(value => value.Id == id.Value)
            : null;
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

    private static string? FormatQuantity(decimal? quantity) =>
        quantity?.ToString("0.##", CultureInfo.CurrentCulture);

    private static string? FormatAmount(decimal? amount) =>
        amount?.ToString("0.00##########################", CultureInfo.CurrentCulture);

    private void FormatAmountText(string? text, Action<string?> update)
    {
        if (_isFormattingAmountText
            || !TryReadNonNegativeAmount(
                text,
                "Amount",
                out var amount,
                out _)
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

    private static DateTimeOffset? ToDateTimeOffset(DateOnly? date) =>
        date.HasValue
            ? new DateTimeOffset(
                date.Value.ToDateTime(TimeOnly.MinValue),
                TimeSpan.Zero)
            : null;

    private static DateOnly? ToDateOnly(DateTimeOffset? date) =>
        date.HasValue ? DateOnly.FromDateTime(date.Value.DateTime) : null;

    private static string? ToNullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    protected override object?[] CaptureDraft() =>
    [
        Text(Name), SelectedManufacturer?.Id, Text(ProductCode), SelectedCategory?.Id,
        Text(Description), SelectedTrackingMode?.TrackingMode, Number(CurrentQuantityText),
        SelectedQuantityUnit?.QuantityUnit, SelectedApproximateLevel?.ApproximateLevel,
        Number(MinimumQuantityText), Number(TargetQuantityText), Number(PackageSizeText),
        SelectedStorageLocation?.Id, SelectedSeller?.Id, Number(OriginalCostAmountText),
        SelectedOriginalCostCurrency?.Currency, Number(CostUsdText), Number(CostEurText),
        Number(CostLocalText), Text(CostLocalText) is null ? null : _currentLocalCurrencyCode,
        ExchangeRateUpdatedAt, Text(ProductUrl), Date(PurchaseDate), Date(OpenedDate),
        Date(ExpirationDate), Text(Notes), _photoChangeKind, _pendingPhoto
    ];

    protected override void OnSessionEnded() => ResetFields();
}
