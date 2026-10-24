using StashAndBench.Desktop.Services;
using StashAndBench.Application.Currencies;

namespace StashAndBench.Desktop.Configuration;

public sealed class DesktopSettingsStore
{
    // Serialize read/merge/commit across service instances in this process, including path-based callers.
    private static readonly object FileGate = new();
    private readonly string _settingsPath;
    private readonly DesktopSettingsFileOperations _files;
    private DesktopSettings _settings;
    private string? _pendingTheme;
    private string? _pendingCurrency;
    private double? _pendingKitNameColumnWidth;
    private ExchangeRates? _pendingExchangeRates;

    public DesktopSettingsStore(string? settingsPath = null) : this(settingsPath, new DesktopSettingsFileOperations()) { }

    internal DesktopSettingsStore(string? settingsPath, DesktopSettingsFileOperations files)
    {
        _settingsPath = Path.GetFullPath(settingsPath ?? DesktopSettingsFile.GetSettingsPath());
        _files = files;
        var loaded = DesktopSettingsFile.Load(_settingsPath, _files);
        _settings = loaded.Settings;
        Result = loaded.Result;
    }

    public ApplicationTheme ConfiguredTheme => Enum.TryParse<ApplicationTheme>(_settings.Theme, out var theme) ? theme : ApplicationTheme.Light;
    public string? ConfiguredLocalCurrency => _settings.LocalCurrency;
    public double ConfiguredKitNameColumnWidth => _pendingKitNameColumnWidth ?? _settings.KitNameColumnWidth ?? KitListLayout.DefaultNameColumnWidth;
    public ExchangeRates? CachedExchangeRates => _pendingExchangeRates ?? _settings.ExchangeRates;
    public SettingsPersistenceResult Result { get; private set; }
    public bool HasPendingChanges => _pendingTheme is not null || _pendingCurrency is not null || _pendingKitNameColumnWidth is not null || _pendingExchangeRates is not null;
    public bool CanRetry => HasPendingChanges || Result.IsFailure;

    public event EventHandler? Changed;
    // Only a read retry reloads runtime preferences; a save retry must not reapply currency conversions.
    public event EventHandler? Reloaded;

    internal SettingsPersistenceResult SaveTheme(ApplicationTheme theme) => Save(theme: theme.ToString());
    internal SettingsPersistenceResult SaveLocalCurrency(string currencyCode) => Save(currency: currencyCode);
    internal SettingsPersistenceResult SaveKitNameColumnWidth(double width) => Save(nameColumnWidth: KitListLayout.NormalizeNameColumnWidth(width));
    internal SettingsPersistenceResult SaveExchangeRates(ExchangeRates rates)
    {
        if (!rates.IsValid()) throw new ArgumentException("Cached exchange rates must be complete and valid.", nameof(rates));
        return Save(exchangeRates: rates);
    }

    private SettingsPersistenceResult Save(string? theme = null, string? currency = null, double? nameColumnWidth = null, ExchangeRates? exchangeRates = null)
    {
        lock (FileGate)
        {
            _pendingTheme = theme ?? _pendingTheme;
            _pendingCurrency = currency ?? _pendingCurrency;
            _pendingKitNameColumnWidth = nameColumnWidth ?? _pendingKitNameColumnWidth;
            _pendingExchangeRates = exchangeRates ?? _pendingExchangeRates;
            SavePendingChanges();
        }
        Changed?.Invoke(this, EventArgs.Empty);
        return Result;
    }

    public SettingsPersistenceResult Retry()
    {
        bool reloaded;
        lock (FileGate)
        {
            reloaded = !HasPendingChanges;
            if (reloaded)
            {
                var loaded = DesktopSettingsFile.Load(_settingsPath, _files);
                Result = loaded.Result;
                if (!Result.IsFailure) _settings = loaded.Settings;
            }
            else SavePendingChanges();
        }
        if (reloaded && !Result.IsFailure) Reloaded?.Invoke(this, EventArgs.Empty);
        Changed?.Invoke(this, EventArgs.Empty);
        return Result;
    }

    private void SavePendingChanges()
    {
        var loaded = DesktopSettingsFile.Load(_settingsPath, _files);
        if (loaded.Result.IsFailure)
        {
            // Do not overwrite an unreadable file: it may contain a valid preference we cannot merge.
            Result = loaded.Result with { Message = "Preferences are applied for this session but could not be saved because the settings file could not be read. Check access, then retry." };
            return;
        }

        var proposed = loaded.Settings with
        {
            Theme = _pendingTheme ?? loaded.Settings.Theme,
            LocalCurrency = _pendingCurrency ?? loaded.Settings.LocalCurrency,
            KitNameColumnWidth = _pendingKitNameColumnWidth ?? loaded.Settings.KitNameColumnWidth,
            ExchangeRates = _pendingExchangeRates ?? loaded.Settings.ExchangeRates
        };
        Result = DesktopSettingsFile.Save(proposed, _settingsPath, _files);
        if (!Result.IsSaved) return;
        _settings = proposed;
        _pendingTheme = _pendingCurrency = null;
        _pendingKitNameColumnWidth = null;
        _pendingExchangeRates = null;
    }
}
