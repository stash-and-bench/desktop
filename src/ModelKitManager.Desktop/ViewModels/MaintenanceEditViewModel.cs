using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Results;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class MaintenanceEditViewModel : EditorViewModelBase
{
    private const int MaxDescriptionLength = 2000;
    private const int MaxPartsReplacedLength = 2000;
    private const int MaxPerformedByLength = 200;
    private const int MaxNotesLength = 4000;

    private readonly IWorkshopService _workshop;
    private readonly IUserDialogService _dialogs;
    private readonly ICurrencyConversionService _currencyConversionService;
    private readonly CurrencyOptions _currencyOptions;
    private readonly ILocalCurrencySettingsService _localCurrencySettings;
    private readonly TimeProvider _timeProvider;
    private bool _isFormattingAmountText;
    private string _currentLocalCurrencyCode;

    [ObservableProperty]
    private int? maintenanceRecordId;

    [ObservableProperty]
    private int toolId;

    [ObservableProperty]
    private string toolName = string.Empty;

    [ObservableProperty]
    private DateTimeOffset? maintenanceDate;

    [ObservableProperty]
    private MaintenanceTypeOption? selectedMaintenanceType;

    [ObservableProperty]
    private string description = string.Empty;

    [ObservableProperty]
    private string? partsReplaced;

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
    private string? performedBy;

    [ObservableProperty]
    private DateTimeOffset? nextMaintenanceDate;

    [ObservableProperty]
    private string? notes;

    [ObservableProperty]
    private string statusText = "Ready";

    [ObservableProperty]
    private string? maintenanceDateValidationMessage;

    [ObservableProperty]
    private string? maintenanceTypeValidationMessage;

    [ObservableProperty]
    private string? descriptionValidationMessage;

    [ObservableProperty]
    private string? partsReplacedValidationMessage;

    [ObservableProperty]
    private string? originalCostValidationMessage;

    [ObservableProperty]
    private string? convertedCostValidationMessage;

    [ObservableProperty]
    private string? performedByValidationMessage;

    [ObservableProperty]
    private string? nextMaintenanceDateValidationMessage;

    [ObservableProperty]
    private string? notesValidationMessage;

    [ObservableProperty]
    private string? formValidationMessage;

    public MaintenanceEditViewModel(
        IWorkshopService workshop,
        IUserDialogService dialogs,
        ICurrencyConversionService currencyConversionService,
        CurrencyOptions currencyOptions,
        ILocalCurrencySettingsService localCurrencySettings,
        TimeProvider timeProvider)
        : base("Add Maintenance", "Tool maintenance history")
    {
        _workshop = workshop;
        _dialogs = dialogs;
        _currencyConversionService = currencyConversionService;
        _currencyOptions = currencyOptions;
        _localCurrencySettings = localCurrencySettings;
        _timeProvider = timeProvider;
        CurrencyOptionsValidator.ValidateAndNormalize(_currencyOptions);
        _currentLocalCurrencyCode = _currencyOptions.LocalCurrency;
        _localCurrencySettings.LocalCurrencyChanged += OnLocalCurrencyChanged;

        foreach (var maintenanceType in Enum.GetValues<MaintenanceType>())
        {
            MaintenanceTypes.Add(
                new MaintenanceTypeOption(
                    maintenanceType.ToDisplayName(),
                    maintenanceType));
        }

        RefreshCurrencyOptions();
        AcceptDraft();
    }

    public event EventHandler<int>? Saved;

    public event EventHandler<int>? CancelRequested;

    public ObservableCollection<MaintenanceTypeOption> MaintenanceTypes { get; } = new();

    public ObservableCollection<CurrencyOption> Currencies { get; } = new();

    public bool IsEditMode => MaintenanceRecordId.HasValue;

    public string SaveButtonText => IsEditMode ? "Save changes" : "Add record";

    public string LocalCurrencyCostLabel => $"Cost {(_currentLocalCurrencyCode.Length > 0 ? _currentLocalCurrencyCode : "(currency unspecified)")}";

    public bool HasMaintenanceDateValidationMessage =>
        HasMessage(MaintenanceDateValidationMessage);

    public bool HasMaintenanceTypeValidationMessage =>
        HasMessage(MaintenanceTypeValidationMessage);

    public bool HasDescriptionValidationMessage => HasMessage(DescriptionValidationMessage);

    public bool HasPartsReplacedValidationMessage =>
        HasMessage(PartsReplacedValidationMessage);

    public bool HasOriginalCostValidationMessage => HasMessage(OriginalCostValidationMessage);

    public bool HasConvertedCostValidationMessage =>
        HasMessage(ConvertedCostValidationMessage);

    public bool HasPerformedByValidationMessage => HasMessage(PerformedByValidationMessage);

    public bool HasNextMaintenanceDateValidationMessage =>
        HasMessage(NextMaintenanceDateValidationMessage);

    public bool HasNotesValidationMessage => HasMessage(NotesValidationMessage);

    public bool HasFormValidationMessage => HasMessage(FormValidationMessage);

    public string ConversionRateDescription => MockExchangeRateProvider.Description;

    public async Task<bool> StartNewAsync(
        int selectedToolId,
        CancellationToken cancellationToken = default)
    {
        using var operation = BeginLoad(cancellationToken);
        if (operation is null) return false;
        cancellationToken = operation.Token;

        StatusText = "Loading tool";

        try
        {
            var tool = await _workshop.GetToolDetailsAsync(
                selectedToolId,
                cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (tool is null)
            {
                await _dialogs.ShowErrorAsync(
                    "Tool not found",
                    "The selected tool no longer exists.");
                return false;
            }

            ResetFields();
            ToolId = tool.Id;
            ToolName = tool.Name;
            MaintenanceDate = ToDateTimeOffset(GetLocalToday());
            cancellationToken.ThrowIfCancellationRequested();
            AcceptDraft();
            StatusText = "Ready";
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!operation.IsCurrent) return false;
            StatusText = "Could not load tool";
            await _dialogs.ShowErrorAsync(
                "Could not add maintenance",
                "The selected tool could not be loaded.",
                ex);
            return false;
        }
        finally
        {
            if (operation.OwnsSession && !IsSessionReady) ResetFields();
        }
    }

    public async Task<bool> LoadForEditAsync(
        int recordId,
        CancellationToken cancellationToken = default)
    {
        using var operation = BeginLoad(cancellationToken);
        if (operation is null) return false;
        cancellationToken = operation.Token;

        StatusText = "Loading maintenance record";

        try
        {
            var record = await _workshop.GetMaintenanceRecordDetailsAsync(
                recordId,
                cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (record is null)
            {
                await _dialogs.ShowErrorAsync(
                    "Maintenance record not found",
                    "The selected maintenance record no longer exists.");
                return false;
            }

            ApplyRecord(record);
            cancellationToken.ThrowIfCancellationRequested();
            AcceptDraft();
            StatusText = "Ready";
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!operation.IsCurrent) return false;
            StatusText = "Could not load maintenance record";
            await _dialogs.ShowErrorAsync(
                "Could not edit maintenance",
                "The maintenance record could not be loaded.",
                ex);
            return false;
        }
        finally
        {
            if (operation.OwnsSession && !IsSessionReady) ResetFields();
        }
    }

    [RelayCommand]
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        using var operation = BeginOperation("Save", cancellationToken);
        if (operation is null) return;
        cancellationToken = operation.Token;
        if (!TryCreateRecord(out var record))
        {
            StatusText = "Fix validation errors";
            return;
        }

        StatusText = IsEditMode
            ? "Saving maintenance record"
            : "Adding maintenance record";

        try
        {
            var result = IsEditMode
                ? await _workshop.UpdateMaintenanceRecordAsync(
                    MaintenanceRecordId!.Value,
                    record,
                    cancellationToken)
                : await _workshop.CreateMaintenanceRecordAsync(
                    record,
                    cancellationToken);

            if (!operation.IsCurrent) return;
            if (result.IsMissing)
            {
                FormValidationMessage = "The maintenance record no longer exists.";
                StatusText = "Maintenance record was not found";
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

            StatusText = "Maintenance record saved";
            MaintenanceRecordId = result.Value.Id;
            CompleteSave(() => Saved?.Invoke(this, result.Value.ToolId));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!operation.IsCurrent) return;
            FormValidationMessage =
                "The maintenance record could not be saved. Review the form and try again.";
            StatusText = "Could not save maintenance record";
            await _dialogs.ShowErrorAsync(
                "Could not save maintenance record",
                FormValidationMessage,
                ex);
        }

    }

    [RelayCommand]
    private async Task ResetAsync(CancellationToken cancellationToken)
    {
        if (!await CanLeaveAsync(_dialogs, "reset this form")) return;
        var recordId = MaintenanceRecordId;
        var selectedToolId = ToolId;
        EndSession();
        if (recordId.HasValue)
        {
            await LoadForEditAsync(recordId.Value, cancellationToken);
            return;
        }

        await StartNewAsync(selectedToolId, cancellationToken);
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        if (!await CanLeaveAsync(_dialogs, "leave this editor")) return;
        var returnToolId = ToolId;
        EndSession();
        CancelRequested?.Invoke(this, returnToolId);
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

    private bool TryCreateRecord(out ToolMaintenanceRecord record)
    {
        ClearValidationMessages();
        var isValid = true;

        var maintenanceDateValue = ToDateOnly(MaintenanceDate);
        if (!maintenanceDateValue.HasValue)
        {
            MaintenanceDateValidationMessage = "Maintenance date is required.";
            isValid = false;
        }

        if (SelectedMaintenanceType is null)
        {
            MaintenanceTypeValidationMessage = "Maintenance type is required.";
            isValid = false;
        }

        var trimmedDescription = Description.Trim();
        if (trimmedDescription.Length == 0)
        {
            DescriptionValidationMessage = "Description is required.";
            isValid = false;
        }
        else if (trimmedDescription.Length > MaxDescriptionLength)
        {
            DescriptionValidationMessage =
                $"Description must be {MaxDescriptionLength} characters or fewer.";
            isValid = false;
        }

        ValidateLength(
            PartsReplaced,
            MaxPartsReplacedLength,
            "Parts replaced",
            message => PartsReplacedValidationMessage = message,
            ref isValid);
        ValidateLength(
            PerformedBy,
            MaxPerformedByLength,
            "Performed by",
            message => PerformedByValidationMessage = message,
            ref isValid);
        ValidateLength(
            Notes,
            MaxNotesLength,
            "Notes",
            message => NotesValidationMessage = message,
            ref isValid);

        var nextDate = ToDateOnly(NextMaintenanceDate);
        if (maintenanceDateValue.HasValue
            && nextDate.HasValue
            && nextDate.Value < maintenanceDateValue.Value)
        {
            NextMaintenanceDateValidationMessage =
                "Next maintenance date cannot be earlier than maintenance date.";
            isValid = false;
        }

        var validOriginal = TryReadAmount(
            OriginalCostAmountText,
            "Original cost amount",
            out var originalCost,
            out var originalMessage);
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

        if (ToolId <= 0)
        {
            FormValidationMessage = "A tool is required.";
            isValid = false;
        }

        record = new ToolMaintenanceRecord
        {
            ToolId = ToolId,
            MaintenanceDate = maintenanceDateValue ?? default,
            MaintenanceType = SelectedMaintenanceType?.MaintenanceType
                ?? MaintenanceType.Cleaning,
            Description = trimmedDescription,
            PartsReplaced = ToNullIfWhiteSpace(PartsReplaced),
            OriginalCostAmount = originalCost,
            OriginalCostCurrency = SelectedOriginalCostCurrency?.Currency,
            CostUsd = costUsd,
            CostEur = costEur,
            CostLocal = costLocal,
            LocalCurrencyCode = GetValidLocalCurrencyCode(_currentLocalCurrencyCode),
            ExchangeRateUpdatedAt = ExchangeRateUpdatedAt,
            PerformedBy = ToNullIfWhiteSpace(PerformedBy),
            NextMaintenanceDate = nextDate,
            Notes = ToNullIfWhiteSpace(Notes)
        };

        return isValid;
    }

    private void ApplyRecord(ToolMaintenanceRecordDto record)
    {
        MaintenanceRecordId = record.Id;
        ToolId = record.ToolId;
        ToolName = record.ToolName;
        MaintenanceDate = ToDateTimeOffset(record.MaintenanceDate);
        SelectedMaintenanceType = MaintenanceTypes.FirstOrDefault(
            option => option.MaintenanceType == record.MaintenanceType);
        Description = record.Description;
        PartsReplaced = record.PartsReplaced;
        OriginalCostAmountText = FormatAmount(record.OriginalCostAmount);
        SelectedOriginalCostCurrency = record.OriginalCostCurrency.HasValue
            ? FindOrAddCurrency(record.OriginalCostCurrency.Value)
            : null;
        CostUsdText = FormatAmount(record.CostUsd);
        CostEurText = FormatAmount(record.CostEur);
        CostLocalText = FormatAmount(record.CostLocal);
        _currentLocalCurrencyCode = GetValidLocalCurrencyCode(record.LocalCurrencyCode);
        ExchangeRateUpdatedAt = record.ExchangeRateUpdatedAt;
        PerformedBy = record.PerformedBy;
        NextMaintenanceDate = ToDateTimeOffset(record.NextMaintenanceDate);
        Notes = record.Notes;
        ClearValidationMessages();
        UpdateMode();
        OnPropertyChanged(nameof(LocalCurrencyCostLabel));
    }

    private void ResetFields()
    {
        MaintenanceRecordId = null;
        ToolId = 0;
        ToolName = string.Empty;
        MaintenanceDate = null;
        SelectedMaintenanceType = MaintenanceTypes.FirstOrDefault(
            option => option.MaintenanceType == MaintenanceType.Cleaning);
        Description = string.Empty;
        PartsReplaced = null;
        OriginalCostAmountText = null;
        SelectedOriginalCostCurrency = FindCurrency(
            _currencyOptions.DefaultOriginalCurrency);
        CostUsdText = null;
        CostEurText = null;
        CostLocalText = null;
        _currentLocalCurrencyCode = _currencyOptions.LocalCurrency;
        ExchangeRateUpdatedAt = null;
        PerformedBy = null;
        NextMaintenanceDate = null;
        Notes = null;
        ClearValidationMessages();
        UpdateMode();
        OnPropertyChanged(nameof(LocalCurrencyCostLabel));
    }

    private void ApplyValidationErrors(IEnumerable<ValidationError> errors)
    {
        foreach (var error in errors)
        {
            switch (error.Field)
            {
                case nameof(ToolMaintenanceRecord.ToolId):
                    FormValidationMessage = error.Message;
                    break;
                case nameof(ToolMaintenanceRecord.MaintenanceDate):
                    MaintenanceDateValidationMessage = error.Message;
                    break;
                case nameof(ToolMaintenanceRecord.MaintenanceType):
                    MaintenanceTypeValidationMessage = error.Message;
                    break;
                case nameof(ToolMaintenanceRecord.Description):
                    DescriptionValidationMessage = error.Message;
                    break;
                case nameof(ToolMaintenanceRecord.PartsReplaced):
                    PartsReplacedValidationMessage = error.Message;
                    break;
                case nameof(ToolMaintenanceRecord.OriginalCostAmount):
                case nameof(ToolMaintenanceRecord.OriginalCostCurrency):
                    OriginalCostValidationMessage = error.Message;
                    break;
                case nameof(ToolMaintenanceRecord.CostUsd):
                case nameof(ToolMaintenanceRecord.CostEur):
                case nameof(ToolMaintenanceRecord.CostLocal):
                case nameof(ToolMaintenanceRecord.LocalCurrencyCode):
                    ConvertedCostValidationMessage = error.Message;
                    break;
                case nameof(ToolMaintenanceRecord.PerformedBy):
                    PerformedByValidationMessage = error.Message;
                    break;
                case nameof(ToolMaintenanceRecord.NextMaintenanceDate):
                    NextMaintenanceDateValidationMessage = error.Message;
                    break;
                case nameof(ToolMaintenanceRecord.Notes):
                    NotesValidationMessage = error.Message;
                    break;
            }
        }
    }

    private void ClearValidationMessages()
    {
        MaintenanceDateValidationMessage = null;
        MaintenanceTypeValidationMessage = null;
        DescriptionValidationMessage = null;
        PartsReplacedValidationMessage = null;
        OriginalCostValidationMessage = null;
        ConvertedCostValidationMessage = null;
        PerformedByValidationMessage = null;
        NextMaintenanceDateValidationMessage = null;
        NotesValidationMessage = null;
        FormValidationMessage = null;
    }

    private void UpdateMode()
    {
        Title = IsEditMode ? "Edit Maintenance" : "Add Maintenance";
        Subtitle = string.IsNullOrWhiteSpace(ToolName)
            ? "Tool maintenance history"
            : ToolName;
        OnPropertyChanged(nameof(IsEditMode));
        OnPropertyChanged(nameof(SaveButtonText));
    }

    partial void OnMaintenanceRecordIdChanged(int? value) => UpdateMode();

    partial void OnToolNameChanged(string value) => UpdateMode();

    partial void OnMaintenanceDateValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasMaintenanceDateValidationMessage));

    partial void OnMaintenanceTypeValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasMaintenanceTypeValidationMessage));

    partial void OnDescriptionValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasDescriptionValidationMessage));

    partial void OnPartsReplacedValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasPartsReplacedValidationMessage));

    partial void OnOriginalCostValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasOriginalCostValidationMessage));

    partial void OnConvertedCostValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasConvertedCostValidationMessage));

    partial void OnPerformedByValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasPerformedByValidationMessage));

    partial void OnNextMaintenanceDateValidationMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasNextMaintenanceDateValidationMessage));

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

    private DateOnly GetLocalToday()
    {
        return DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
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

    private static string? FormatAmount(decimal? amount) =>
        amount?.ToString("0.00##########################", CultureInfo.CurrentCulture);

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

    private static DateTimeOffset ToDateTimeOffset(DateOnly date)
    {
        return new DateTimeOffset(
            date.ToDateTime(TimeOnly.MinValue),
            TimeSpan.Zero);
    }

    private static DateTimeOffset? ToDateTimeOffset(DateOnly? date) =>
        date.HasValue ? ToDateTimeOffset(date.Value) : null;

    private static DateOnly? ToDateOnly(DateTimeOffset? date) =>
        date.HasValue ? DateOnly.FromDateTime(date.Value.DateTime) : null;

    private static string? ToNullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool HasMessage(string? message) =>
        !string.IsNullOrWhiteSpace(message);

    protected override object?[] CaptureDraft() =>
    [
        Date(MaintenanceDate), SelectedMaintenanceType?.MaintenanceType, Text(Description),
        Text(PartsReplaced), Number(OriginalCostAmountText), SelectedOriginalCostCurrency?.Currency,
        Number(CostUsdText), Number(CostEurText), Number(CostLocalText),
        Text(CostLocalText) is null ? null : _currentLocalCurrencyCode, ExchangeRateUpdatedAt,
        Text(PerformedBy), Date(NextMaintenanceDate), Text(Notes)
    ];

    protected override Task SaveDraftAsync(CancellationToken cancellationToken) => SaveAsync(cancellationToken);

    protected override void OnSessionEnded() => ResetFields();
}
