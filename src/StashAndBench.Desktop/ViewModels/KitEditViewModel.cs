using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StashAndBench.Application.Currencies;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.ModelKits;
using StashAndBench.Desktop.Services;
using StashAndBench.Domain.Enums;
using StashAndBench.Domain.Scales;
using StashAndBench.Domain.ValueObjects;

namespace StashAndBench.Desktop.ViewModels;

public sealed partial class KitEditViewModel : EditorViewModelBase
{
    private const int MaxNameLength = 200;
    private const int MaxManufacturerCodeLength = 100;
    private const int MaxNotesLength = 4000;
    private const int MaxExternalUrlLength = 2048;
    private const KitStatus DefaultNewKitStatus = KitStatus.Owned;

    private readonly IUserDialogService _dialogs;
    private readonly ICurrencyConversionService _currencyConversionService;
    private readonly CurrencyOptions _currencyOptions;
    private readonly ILocalCurrencySettingsService _localCurrencySettings;
    private readonly IKitLookupService _lookups;
    private readonly IModelKitService _modelKitService;
    private bool _lookupsLoaded;
    private bool _isFormattingAmountText;
    private int? _lastManufacturerId;
    private int? _lastScaleId;
    private int? _lastSellerId;
    private string? _currentLocalCurrencyCode;

    [ObservableProperty]
    private int? kitId;

    [ObservableProperty]
    private string name = string.Empty;

    [ObservableProperty]
    private string? manufacturerCode;

    [ObservableProperty]
    private LookupItemDto? selectedManufacturer;

    [ObservableProperty]
    private LookupItemDto? selectedScale;

    [ObservableProperty]
    private LookupItemDto? selectedKitKind;

    [ObservableProperty]
    private LookupItemDto? selectedSeller;

    [ObservableProperty]
    private KitStatusLookupItemDto? selectedStatus;

    [ObservableProperty]
    private DateTimeOffset? boughtDate;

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
    private string? externalUrl;

    [ObservableProperty]
    private string? notes;

    [ObservableProperty]
    private string statusText = "Ready";

    [ObservableProperty]
    private string? nameValidationMessage;

    [ObservableProperty]
    private string? manufacturerCodeValidationMessage;

    [ObservableProperty]
    private string? manufacturerValidationMessage;

    [ObservableProperty]
    private string? scaleValidationMessage;

    [ObservableProperty]
    private string? kitKindValidationMessage;

    [ObservableProperty]
    private string? statusValidationMessage;

    [ObservableProperty]
    private string? originalCostValidationMessage;

    [ObservableProperty]
    private string? convertedCostValidationMessage;

    [ObservableProperty]
    private string? externalUrlValidationMessage;

    [ObservableProperty]
    private string? notesValidationMessage;

    [ObservableProperty]
    private string? formValidationMessage;

    public KitEditViewModel(
        IModelKitService modelKitService,
        IKitLookupService lookups,
        IUserDialogService dialogs,
        ICurrencyConversionService currencyConversionService,
        CurrencyOptions options,
        ILocalCurrencySettingsService localCurrencySettings)
        : base("Add Kit", "New kit entry")
    {
        _modelKitService = modelKitService;
        _lookups = lookups;
        _dialogs = dialogs;
        _currencyConversionService = currencyConversionService;
        _currencyOptions = options;
        _localCurrencySettings = localCurrencySettings;
        CurrencyOptionsValidator.ValidateAndNormalize(_currencyOptions);
        _currentLocalCurrencyCode = _currencyOptions.LocalCurrency;
        _localCurrencySettings.LocalCurrencyChanged += OnLocalCurrencyChanged;

        foreach (var status in _lookups.ListKitStatuses())
        {
            Statuses.Add(status);
        }

        RefreshCurrencyOptions();

        SelectedStatus = Statuses.FirstOrDefault(status => status.Status == DefaultNewKitStatus);
        SelectedOriginalCostCurrency = FindCurrency(_currencyOptions.DefaultOriginalCurrency);
        AcceptDraft();
    }

    public event EventHandler<int>? Saved;

    public event EventHandler? CancelRequested;

    public ObservableCollection<LookupItemDto> Manufacturers { get; } = new();

    public ObservableCollection<LookupItemDto> Scales { get; } = new();

    public ObservableCollection<LookupItemDto> Sellers { get; } = new();

    public ObservableCollection<LookupItemDto> KitKinds { get; } = new();

    public ObservableCollection<KitStatusLookupItemDto> Statuses { get; } = new();

    public ObservableCollection<CurrencyOption> Currencies { get; } = new();

    public bool IsEditMode => KitId.HasValue;

    public string SaveButtonText => IsEditMode ? "Save Changes" : "Add kit";

    public string LookupSummary => $"{Manufacturers.Count} manufacturers, {Scales.Count} scales, {KitKinds.Count} kinds";

    public bool HasNameValidationMessage => HasMessage(NameValidationMessage);

    public bool HasManufacturerCodeValidationMessage => HasMessage(ManufacturerCodeValidationMessage);

    public bool HasManufacturerValidationMessage => HasMessage(ManufacturerValidationMessage);

    public bool HasScaleValidationMessage => HasMessage(ScaleValidationMessage);

    public bool HasKitKindValidationMessage => HasMessage(KitKindValidationMessage);

    public bool HasStatusValidationMessage => HasMessage(StatusValidationMessage);

    public bool HasOriginalCostValidationMessage => HasMessage(OriginalCostValidationMessage);

    public bool HasConvertedCostValidationMessage => HasMessage(ConvertedCostValidationMessage);

    public bool HasExternalUrlValidationMessage => HasMessage(ExternalUrlValidationMessage);

    public bool HasNotesValidationMessage => HasMessage(NotesValidationMessage);

    public bool HasFormValidationMessage => HasMessage(FormValidationMessage);

    public string ConversionRateDescription => ExchangeRateSource.Description;

    public string LocalCurrencyCostLabel => $"Cost {(_currentLocalCurrencyCode is { Length: > 0 } ? _currentLocalCurrencyCode : "(currency unspecified)")}";

    public async Task<bool> StartNewAsync(CancellationToken cancellationToken = default)
    {
        using var operation = BeginLoad(cancellationToken);
        if (operation is null) return false;
        cancellationToken = operation.Token;
        try
        {
            await EnsureLookupsLoadedAsync(cancellationToken, forceReload: true);
            cancellationToken.ThrowIfCancellationRequested();
            ResetFields();
            Title = "Add Kit";
            Subtitle = "New kit entry";
            StatusText = "Ready";
            AcceptDraft();
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            if (!operation.IsCurrent) return false;
            await _dialogs.ShowErrorAsync("Could not open kit editor",
                "The editor could not be prepared. Try again.", ex);
            return false;
        }
    }

    public async Task<bool> LoadForEditAsync(int kitId, CancellationToken cancellationToken = default)
    {
        using var operation = BeginLoad(cancellationToken);
        if (operation is null) return false;
        cancellationToken = operation.Token;

        StatusText = "Loading kit";

        try
        {
            await EnsureLookupsLoadedAsync(cancellationToken, forceReload: true);

            var details = await _modelKitService.GetDetailsAsync(kitId, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (details is null)
            {
                StatusText = "Kit was not found";
                await _dialogs.ShowErrorAsync("Kit not found", "The selected kit no longer exists.");
                return false;
            }

            ApplyDetails(details);
            Title = "Edit Kit";
            Subtitle = details.Name;
            cancellationToken.ThrowIfCancellationRequested();
            AcceptDraft();
            StatusText = "Ready";
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!operation.IsCurrent) return false;
            StatusText = "Failed to load kit";
            await _dialogs.ShowErrorAsync("Failed to load kit", "The kit could not be loaded for editing.", ex);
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

    [RelayCommand]
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        using var operation = BeginOperation("Save", cancellationToken);
        if (operation is null) return;
        cancellationToken = operation.Token;
        if (!TryCreateSaveDto(out var modelKit))
        {
            StatusText = "Fix validation errors";
            return;
        }

        StatusText = IsEditMode ? "Saving changes" : "Creating kit";

        try
        {
            var result = KitId.HasValue
                ? await _modelKitService.UpdateAsync(KitId.Value, modelKit, cancellationToken)
                : await _modelKitService.CreateAsync(modelKit, cancellationToken);

            if (!operation.IsCurrent) return;
            if (result.Succeeded && result.ModelKit is not null)
            {
                RememberLastUsedLookups(modelKit);
                KitId = result.ModelKit.Id;
                StatusText = "Saved";
                OnModeChanged();
                CompleteSave(() => Saved?.Invoke(this, result.ModelKit.Id));
                return;
            }

            if (result.NotFound)
            {
                StatusText = "Kit was not found";
                await _dialogs.ShowErrorAsync("Could not save kit", "The selected kit no longer exists.");
                return;
            }

            FormValidationMessage = string.Join(" ", result.Validation.Errors.Select(error => error.Message));
            StatusText = "Fix validation errors";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!operation.IsCurrent) return;
            StatusText = "Failed to save kit";
            await _dialogs.ShowErrorAsync("Could not save kit", "The kit could not be saved. Try again.", ex);
        }

    }

    [RelayCommand]
    private async Task ResetAsync(CancellationToken cancellationToken)
    {
        if (!await CanLeaveAsync(_dialogs, "reset this form")) return;
        var id = KitId;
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
    private void ClearManufacturer()
    {
        SelectedManufacturer = null;
    }

    [RelayCommand]
    private void ClearScale()
    {
        SelectedScale = null;
    }

    [RelayCommand]
    private void ClearKitKind()
    {
        SelectedKitKind = null;
    }

    [RelayCommand]
    private void ClearSeller()
    {
        SelectedSeller = null;
    }

    [RelayCommand]
    private void ClearOriginalCostCurrency()
    {
        SelectedOriginalCostCurrency = null;
    }

    [RelayCommand]
    private async Task RecalculateCurrenciesAsync(CancellationToken cancellationToken)
    {
        using var operation = BeginOperation("Convert", cancellationToken);
        if (operation is null) return;
        cancellationToken = operation.Token;
        OriginalCostValidationMessage = null;
        ConvertedCostValidationMessage = null;

        if (!TryReadAmount(OriginalCostAmountText, "Original cost amount", out var originalCostAmount, out var originalCostMessage))
        {
            OriginalCostValidationMessage = originalCostMessage;
            StatusText = "Fix validation errors";
            return;
        }

        if (!originalCostAmount.HasValue)
        {
            OriginalCostValidationMessage = "Original cost amount is required before recalculating currencies.";
            StatusText = "Fix validation errors";
            return;
        }

        if (SelectedOriginalCostCurrency is null)
        {
            OriginalCostValidationMessage = "Original cost currency is required before recalculating currencies.";
            StatusText = "Fix validation errors";
            return;
        }

        OriginalCostAmountText = FormatAmount(originalCostAmount);

        StatusText = "Recalculating currencies";

        try
        {
            var result = await _currencyConversionService.ConvertAsync(
                originalCostAmount.Value,
                SelectedOriginalCostCurrency.Currency.Value,
                cancellationToken);

            if (!operation.IsCurrent) return;
            if (!result.Success)
            {
                ConvertedCostValidationMessage = result.ErrorMessage ?? "Currency conversion failed.";
                StatusText = "Currency conversion failed";
                return;
            }

            CostUsdText = FormatAmount(result.CostUsd);
            CostEurText = FormatAmount(result.CostEur);
            CostLocalText = FormatAmount(result.CostLocal);
            _currentLocalCurrencyCode = result.LocalCurrencyCode;
            OnPropertyChanged(nameof(LocalCurrencyCostLabel));
            ExchangeRateUpdatedAt = result.ExchangeRateUpdatedAt;
            StatusText = "Currencies recalculated";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!operation.IsCurrent) return;
            ConvertedCostValidationMessage = "Currency conversion failed. Try again.";
            StatusText = "Currency conversion failed";
            await _dialogs.ShowErrorAsync("Currency conversion failed", ConvertedCostValidationMessage, ex);
        }

    }

    private async Task EnsureLookupsLoadedAsync(
        CancellationToken cancellationToken,
        bool forceReload = false)
    {
        if (_lookupsLoaded && !forceReload)
        {
            return;
        }

        StatusText = "Loading lookups";

        var manufacturers = await _lookups.ListManufacturersAsync(false, cancellationToken);
        var scales = await _lookups.ListScalesAsync(false, cancellationToken);
        var sellers = await _lookups.ListSellersAsync(false, cancellationToken);
        var kinds = await _lookups.ListKitKindsAsync(false, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        SelectedManufacturer = LookupChoices.Replace(Manufacturers, manufacturers, IsSessionReady ? SelectedManufacturer : null, true);
        SelectedScale = LookupChoices.Replace(Scales, scales, IsSessionReady ? SelectedScale : null, true, scales: true);
        SelectedSeller = LookupChoices.Replace(Sellers, sellers, IsSessionReady ? SelectedSeller : null, true);
        SelectedKitKind = LookupChoices.Replace(KitKinds, kinds, IsSessionReady ? SelectedKitKind : null, true);

        _lookupsLoaded = true;
        StatusText = "Ready";
        OnPropertyChanged(nameof(LookupSummary));
    }

    public Task RefreshLookupsAsync(CancellationToken cancellationToken = default, ScaleMergePreview? merge = null)
    {
        if (merge is not null && _lastScaleId == merge.Source.Id) _lastScaleId = merge.Target.Id;
        return RefreshSessionLookupsAsync(token =>
        {
            if (merge is not null)
            {
                RemapBaselineValue(new DraftScale(merge.Source.Id), new DraftScale(merge.Target.Id));
                if (SelectedScale?.Id == merge.Source.Id)
                    SelectedScale = new LookupItemDto(merge.Target.Id, merge.Target.Name, merge.Target.IsActive);
            }
            return EnsureLookupsLoadedAsync(token, forceReload: true);
        }, cancellationToken);
    }

    private void ApplyDetails(ModelKitDetailsDto details)
    {
        KitId = details.Id;
        Name = details.Name;
        ManufacturerCode = details.ManufacturerCode;
        SelectedManufacturer = FindOrAddAssignedLookup(Manufacturers, details.ManufacturerId, details.Manufacturer);
        SelectedScale = FindOrAddAssignedScale(Scales, details.ScaleId, details.Scale);
        SelectedKitKind = FindOrAddAssignedLookup(KitKinds, details.KitKindId, details.KitKind);
        SelectedSeller = FindOrAddAssignedLookup(Sellers, details.SellerId, details.Seller);
        SelectedStatus = Statuses.FirstOrDefault(status => status.Status == details.Status);
        BoughtDate = ToDateTimeOffset(details.BoughtDate);
        OriginalCostAmountText = FormatAmount(details.OriginalCostAmount);
        SelectedOriginalCostCurrency = details.OriginalCostCurrency.HasValue
            ? FindOrAddCurrency(details.OriginalCostCurrency.Value)
            : null;
        CostUsdText = FormatAmount(details.CostUsd);
        CostEurText = FormatAmount(details.CostEur);
        CostLocalText = FormatAmount(details.CostLocal);
        _currentLocalCurrencyCode = GetValidLocalCurrencyCode(details.LocalCurrencyCode);
        OnPropertyChanged(nameof(LocalCurrencyCostLabel));
        ExchangeRateUpdatedAt = details.ExchangeRateUpdatedAt;
        ExternalUrl = details.ExternalUrl;
        Notes = details.Notes;

        ClearValidationMessages();
        OnModeChanged();
    }

    private void ResetFields()
    {
        KitId = null;
        Name = string.Empty;
        ManufacturerCode = null;
        SelectedManufacturer = FindById(Manufacturers, _lastManufacturerId);
        SelectedScale = FindById(Scales, _lastScaleId);
        SelectedKitKind = null;
        SelectedSeller = FindById(Sellers, _lastSellerId);
        SelectedStatus = Statuses.FirstOrDefault(status => status.Status == DefaultNewKitStatus);
        BoughtDate = null;
        OriginalCostAmountText = null;
        SelectedOriginalCostCurrency = FindCurrency(_currencyOptions.DefaultOriginalCurrency);
        CostUsdText = null;
        CostEurText = null;
        CostLocalText = null;
        _currentLocalCurrencyCode = _currencyOptions.LocalCurrency;
        ExchangeRateUpdatedAt = null;
        OnPropertyChanged(nameof(LocalCurrencyCostLabel));
        ExternalUrl = null;
        Notes = null;

        ClearValidationMessages();
        OnModeChanged();
    }

    private bool TryCreateSaveDto(out ModelKitSaveDto modelKit)
    {
        ClearValidationMessages();

        var isValid = true;
        var trimmedName = Name.Trim();

        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            NameValidationMessage = "Name is required.";
            isValid = false;
        }
        else if (trimmedName.Length > MaxNameLength)
        {
            NameValidationMessage = $"Name must be {MaxNameLength} characters or fewer.";
            isValid = false;
        }

        if (ManufacturerCode?.Trim().Length > MaxManufacturerCodeLength)
        {
            ManufacturerCodeValidationMessage = $"Manufacturer code must be {MaxManufacturerCodeLength} characters or fewer.";
            isValid = false;
        }

        if (SelectedManufacturer is null)
        {
            ManufacturerValidationMessage = "Manufacturer is required.";
            isValid = false;
        }

        if (SelectedScale is null)
        {
            ScaleValidationMessage = "Scale is required.";
            isValid = false;
        }

        if (SelectedKitKind is null)
        {
            KitKindValidationMessage = "Kit type is required.";
            isValid = false;
        }

        if (SelectedStatus is null)
        {
            StatusValidationMessage = "Status is required.";
            isValid = false;
        }

        var hasValidOriginalCostAmount = TryReadAmount(OriginalCostAmountText, "Original cost amount", out var originalCostAmount, out var originalCostMessage);
        if (!hasValidOriginalCostAmount)
        {
            OriginalCostValidationMessage = originalCostMessage;
            isValid = false;
        }

        if (hasValidOriginalCostAmount && !originalCostAmount.HasValue)
        {
            OriginalCostValidationMessage = "Original cost amount is required.";
            isValid = false;
        }
        else if (hasValidOriginalCostAmount && SelectedOriginalCostCurrency is null)
        {
            OriginalCostValidationMessage = "Original cost currency is required.";
            isValid = false;
        }

        var hasValidCostUsd = TryReadAmount(CostUsdText, "Cost USD", out var costUsd, out var costUsdMessage);
        var hasValidCostEur = TryReadAmount(CostEurText, "Cost EUR", out var costEur, out var costEurMessage);
        var hasValidCostLocal = TryReadAmount(CostLocalText, LocalCurrencyCostLabel, out var costLocal, out var costLocalMessage);

        if (!hasValidCostUsd || !hasValidCostEur || !hasValidCostLocal)
        {
            ConvertedCostValidationMessage = costUsdMessage ?? costEurMessage ?? costLocalMessage;
            isValid = false;
        }
        else if (costLocal.HasValue && !CurrencyCode.TryCreate(_currentLocalCurrencyCode, out _))
        {
            ConvertedCostValidationMessage = "Local currency code is required when local cost is entered. Recalculate to assign the preferred currency.";
            isValid = false;
        }

        if (hasValidOriginalCostAmount)
        {
            OriginalCostAmountText = FormatAmount(originalCostAmount);
        }

        if (hasValidCostUsd)
        {
            CostUsdText = FormatAmount(costUsd);
        }

        if (hasValidCostEur)
        {
            CostEurText = FormatAmount(costEur);
        }

        if (hasValidCostLocal)
        {
            CostLocalText = FormatAmount(costLocal);
        }

        var trimmedExternalUrl = string.IsNullOrWhiteSpace(ExternalUrl) ? null : ExternalUrl.Trim();
        if (trimmedExternalUrl?.Length > MaxExternalUrlLength)
        {
            ExternalUrlValidationMessage = $"External link must be {MaxExternalUrlLength} characters or fewer.";
            isValid = false;
        }
        else if (trimmedExternalUrl is not null
            && (!Uri.TryCreate(trimmedExternalUrl, UriKind.Absolute, out var externalUri)
                || externalUri.Scheme is not ("http" or "https")))
        {
            ExternalUrlValidationMessage = "External link must be a valid HTTP or HTTPS URL.";
            isValid = false;
        }

        if (Notes?.Trim().Length > MaxNotesLength)
        {
            NotesValidationMessage = $"Notes must be {MaxNotesLength} characters or fewer.";
            isValid = false;
        }

        modelKit = new ModelKitSaveDto
        {
            Name = trimmedName,
            ManufacturerId = SelectedManufacturer?.Id,
            ManufacturerCode = ToNullIfWhiteSpace(ManufacturerCode),
            ScaleId = SelectedScale?.Id,
            KitKindId = SelectedKitKind?.Id,
            SellerId = SelectedSeller?.Id,
            Status = SelectedStatus?.Status ?? DefaultNewKitStatus,
            BoughtDate = ToDateOnly(BoughtDate),
            OriginalCostAmount = originalCostAmount,
            OriginalCostCurrency = SelectedOriginalCostCurrency?.Currency,
            CostUsd = costUsd,
            CostEur = costEur,
            CostLocal = costLocal,
            LocalCurrencyCode = GetCurrentLocalCurrencyCode(),
            ExchangeRateUpdatedAt = ExchangeRateUpdatedAt,
            ExternalUrl = trimmedExternalUrl,
            Notes = ToNullIfWhiteSpace(Notes)
        };

        return isValid;
    }

    private void ClearValidationMessages()
    {
        NameValidationMessage = null;
        ManufacturerCodeValidationMessage = null;
        ManufacturerValidationMessage = null;
        ScaleValidationMessage = null;
        KitKindValidationMessage = null;
        StatusValidationMessage = null;
        OriginalCostValidationMessage = null;
        ConvertedCostValidationMessage = null;
        ExternalUrlValidationMessage = null;
        NotesValidationMessage = null;
        FormValidationMessage = null;
    }

    private void OnModeChanged()
    {
        OnPropertyChanged(nameof(IsEditMode));
        OnPropertyChanged(nameof(SaveButtonText));
    }

    partial void OnKitIdChanged(int? value)
    {
        OnModeChanged();
    }

    partial void OnNameValidationMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasNameValidationMessage));
    }

    partial void OnManufacturerCodeValidationMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasManufacturerCodeValidationMessage));
    }

    partial void OnManufacturerValidationMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasManufacturerValidationMessage));
    }

    partial void OnScaleValidationMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasScaleValidationMessage));
    }

    partial void OnKitKindValidationMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasKitKindValidationMessage));
    }

    partial void OnStatusValidationMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasStatusValidationMessage));
    }

    partial void OnOriginalCostValidationMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasOriginalCostValidationMessage));
    }

    partial void OnConvertedCostValidationMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasConvertedCostValidationMessage));
    }

    partial void OnExternalUrlValidationMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasExternalUrlValidationMessage));
    }

    partial void OnNotesValidationMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasNotesValidationMessage));
    }

    partial void OnFormValidationMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasFormValidationMessage));
    }

    partial void OnOriginalCostAmountTextChanged(string? value)
    {
        FormatAmountText(value, formatted => OriginalCostAmountText = formatted);
    }

    partial void OnCostUsdTextChanged(string? value)
    {
        FormatAmountText(value, formatted => CostUsdText = formatted);
    }

    partial void OnCostEurTextChanged(string? value)
    {
        FormatAmountText(value, formatted => CostEurText = formatted);
    }

    partial void OnCostLocalTextChanged(string? value)
    {
        FormatAmountText(value, formatted => CostLocalText = formatted);
    }

    private void OnLocalCurrencyChanged(object? sender, LocalCurrencyChangedEventArgs e)
    {
        var shouldMoveDefaultOriginalCurrency = !IsEditMode
            && string.IsNullOrWhiteSpace(OriginalCostAmountText)
            && SelectedOriginalCostCurrency?.Currency.Value == e.PreviousCurrencyCode;

        RefreshCurrencyOptions();

        if (shouldMoveDefaultOriginalCurrency)
        {
            SelectedOriginalCostCurrency = FindCurrency(e.CurrentCurrencyCode);
            RefreshCurrencyOptions();
        }

        if (!IsEditMode && string.IsNullOrWhiteSpace(CostLocalText))
        {
            _currentLocalCurrencyCode = e.CurrentCurrencyCode;
        }
        OnPropertyChanged(nameof(LocalCurrencyCostLabel));
    }

    private static LookupItemDto? FindById(
        IEnumerable<LookupItemDto> lookups,
        int? id)
    {
        return id.HasValue
            ? lookups.FirstOrDefault(lookup => lookup.Id == id.Value)
            : null;
    }

    private void RememberLastUsedLookups(ModelKitSaveDto modelKit)
    {
        _lastManufacturerId = modelKit.ManufacturerId;
        _lastScaleId = modelKit.ScaleId;
        _lastSellerId = modelKit.SellerId;
    }

    private static LookupItemDto? FindOrAddAssignedLookup(
        ObservableCollection<LookupItemDto> lookups,
        int? id,
        string? name)
    {
        var existing = FindById(lookups, id);
        if (existing is not null || !id.HasValue || string.IsNullOrWhiteSpace(name))
        {
            return existing;
        }

        var inactiveLookup = new LookupItemDto(id.Value, name, false);
        lookups.Add(inactiveLookup);

        return inactiveLookup;
    }

    private static LookupItemDto? FindOrAddAssignedScale(
        ObservableCollection<LookupItemDto> lookups,
        int? id,
        string? name)
    {
        var existing = FindById(lookups, id);
        if (existing is not null || !id.HasValue || string.IsNullOrWhiteSpace(name))
        {
            return existing;
        }

        return InsertScaleInOrder(lookups, new LookupItemDto(id.Value, name, false));
    }

    private static LookupItemDto InsertScaleInOrder(
        ObservableCollection<LookupItemDto> lookups,
        LookupItemDto scale)
    {
        var insertionIndex = 0;

        while (insertionIndex < lookups.Count
               && ModelScaleComparer.Instance.Compare(lookups[insertionIndex].Name, scale.Name) <= 0)
        {
            insertionIndex++;
        }

        lookups.Insert(insertionIndex, scale);
        return scale;
    }

    private CurrencyOption? FindCurrency(string? currencyCode)
    {
        return CurrencyCode.TryCreate(currencyCode, out var parsedCurrencyCode)
            ? Currencies.FirstOrDefault(currency => currency.Currency == parsedCurrencyCode)
            : null;
    }

    private void RefreshCurrencyOptions()
    {
        var supportedCurrencyCodes = CurrencyOptionsValidator.GetSupportedCurrencyCodes(_currencyOptions);
        foreach (var currencyCode in supportedCurrencyCodes)
        {
            if (FindCurrency(currencyCode) is null)
            {
                Currencies.Add(new CurrencyOption(currencyCode, CurrencyCode.Parse(currencyCode)));
            }
        }

        for (var index = Currencies.Count - 1; index >= 0; index--)
        {
            var currency = Currencies[index];
            if (!supportedCurrencyCodes.Contains(currency.Currency.Value, StringComparer.Ordinal)
                && !IsSavedCurrency(currency)
                && currency != SelectedOriginalCostCurrency)
            {
                Currencies.RemoveAt(index);
            }
        }
    }

    private CurrencyOption FindOrAddCurrency(CurrencyCode currencyCode)
    {
        var existing = Currencies.FirstOrDefault(currency => currency.Currency == currencyCode);
        if (existing is not null)
        {
            return existing;
        }

        var savedCurrency = new CurrencyOption($"{currencyCode.Value} (saved)", currencyCode);
        Currencies.Add(savedCurrency);

        return savedCurrency;
    }

    private string GetCurrentLocalCurrencyCode()
    {
        return GetValidLocalCurrencyCode(_currentLocalCurrencyCode);
    }

    private string GetValidLocalCurrencyCode(string? localCurrencyCode)
    {
        return CurrencyCode.TryCreate(localCurrencyCode, out var parsedLocalCurrencyCode)
            ? parsedLocalCurrencyCode.Value
            : string.Empty;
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

        if (!decimal.TryParse(text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out var parsed)
            && !decimal.TryParse(text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out parsed))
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

    private static bool IsSavedCurrency(CurrencyOption currency)
    {
        return currency.DisplayName.EndsWith(" (saved)", StringComparison.Ordinal);
    }

    private readonly record struct DraftScale(int? Id);

    protected override object?[] CaptureDraft() =>
    [
        Text(Name), Text(ManufacturerCode), SelectedManufacturer?.Id, new DraftScale(SelectedScale?.Id),
        SelectedKitKind?.Id, SelectedSeller?.Id, SelectedStatus?.Status, Date(BoughtDate),
        Number(OriginalCostAmountText), SelectedOriginalCostCurrency?.Currency,
        Number(CostUsdText), Number(CostEurText), Number(CostLocalText),
        Text(CostLocalText) is null ? null : _currentLocalCurrencyCode,
        ExchangeRateUpdatedAt, Text(ExternalUrl), Text(Notes)
    ];

    protected override Task SaveDraftAsync(CancellationToken cancellationToken) => SaveAsync(cancellationToken);

    protected override void OnSessionEnded() => ResetFields();
}

public sealed record CurrencyOption(string DisplayName, CurrencyCode Currency);
