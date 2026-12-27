using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using StashAndBench.Application.Currencies;
using StashAndBench.Desktop.Configuration;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.ViewModels;

namespace StashAndBench.Tests;

public sealed class DesktopSettingsTests
{
    [Fact]
    public void BugReportLink_PrefillsOnlyTheDesktopVersionAndWindowsBuild()
    {
        var uri = BugReportLink.Create();
        var version = typeof(SettingsViewModel).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
        var fields = System.Web.HttpUtility.ParseQueryString(uri.Query);

        Assert.Equal("https://github.com/stash-and-bench/desktop/issues/new", uri.GetLeftPart(UriPartial.Path));
        Assert.Equal("bug_report.yml", fields["template"]);
        Assert.Equal("v" + version, fields["app-version"]);
        Assert.Equal(OperatingSystem.IsWindows() ? 3 : 2, fields.Count);
        if (OperatingSystem.IsWindows())
            Assert.EndsWith($"(build {Environment.OSVersion.Version.Build})", fields["windows-version"]);
        else
            Assert.Null(fields["windows-version"]);
    }

    [Fact]
    public void BugReportLink_EscapesValuesAndOmitsSourceMetadata()
    {
        var uri = BugReportLink.Create("2.3.4-rc.1+commit", "Windows 11 24H2 (build 26100) & test");
        Assert.Equal("?template=bug_report.yml&app-version=v2.3.4-rc.1&windows-version=Windows%2011%2024H2%20%28build%2026100%29%20%26%20test",
            uri.Query);
    }

    [Theory]
    [InlineData(null, null, "?template=bug_report.yml")]
    [InlineData("v1.2.3", null, "?template=bug_report.yml&app-version=v1.2.3")]
    [InlineData("", "Windows", "?template=bug_report.yml&windows-version=Windows")]
    public void BugReportLink_LeavesUnknownFieldsEditable(string? app, string? windows, string query)
    {
        Assert.Equal(query, BugReportLink.Create(app, windows).Query);
    }

    [Theory]
    [InlineData(19045, "Client", "22H2", "Windows 10 22H2 (build 19045)")]
    [InlineData(22000, "Client", null, "Windows 11 (build 22000)")]
    [InlineData(26100, "Client", "24H2", "Windows 11 24H2 (build 26100)")]
    [InlineData(26100, "Server", "24H2", "Windows Server 24H2 (build 26100)")]
    [InlineData(26100, null, null, "Windows (build 26100)")]
    [InlineData(26100, "Client", "unrecognized value", "Windows 11 (build 26100)")]
    public void BugReportLink_FormatsWindowsVersion(int build, string? installation, string? release, string expected)
    {
        Assert.Equal(expected, BugReportLink.FormatWindowsVersion(new Version(10, 0, build), installation, release));
    }

    [Fact]
    public void ThemeNamesAndNumbers_RemainCompatible()
    {
        Assert.Equal(new[] { "Light", "Dark", "Windows", "Bootstrap", "BootstrapDark" }, Enum.GetNames<ApplicationTheme>().Take(5));
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, Enum.GetValues<ApplicationTheme>().Take(5).Select(theme => (int)theme));
        Assert.Equal(new[] { "ScarletLinen", "JadeCircuit", "PorcelainSky", "OchreCarbon", "CrimsonOrbit", "IvorySignal", "MidnightHarbor", "CopperField" }, Enum.GetNames<ApplicationTheme>().Skip(5));
        Assert.Equal(Enumerable.Range(5, 8), Enum.GetValues<ApplicationTheme>().Skip(5).Select(theme => (int)theme));
    }

    [Theory]
    [InlineData("create", true)]
    [InlineData("write", true)]
    [InlineData("flush", true)]
    [InlineData("close", true)]
    [InlineData("commit", true)]
    [InlineData("write", false)]
    [InlineData("commit", false)]
    public void InterruptedSave_PreservesPreviousBytesAndRetriesAllPreferences(string stage, bool existing)
    {
        using var location = new SettingsLocation();
        var previous = "{\"Theme\":\"Bootstrap\",\"LocalCurrency\":\"UAH\"}";
        if (existing) File.WriteAllText(location.Path, previous);
        var files = new FaultFiles { FailureStage = stage };
        var store = new DesktopSettingsStore(location.Path, files);
        Assert.False(store.SaveTheme(ApplicationTheme.BootstrapDark).IsSaved);
        Assert.False(store.SaveKitNameColumnWidth(417.5).IsSaved);
        Assert.Equal(417.5, store.ConfiguredKitNameColumnWidth);
        var options = DesktopCurrencyConfiguration.Load(location.Path);
        var currency = new LocalCurrencySettingsService(options, store);
        var events = 0;
        currency.LocalCurrencyChanged += (_, _) => events++;
        var result = currency.ApplyLocalCurrency("PLN");
        Assert.Equal(SettingsPersistenceStatus.IoFailure, result.Status);
        Assert.Equal("PLN", options.LocalCurrency);
        Assert.Equal(1, events);
        Assert.True(store.HasPendingChanges);
        Assert.True(store.CanRetry);
        Assert.Contains("this session", result.Message);
        if (existing) Assert.Equal(previous, File.ReadAllText(location.Path));
        else Assert.False(File.Exists(location.Path));
        Assert.Empty(Directory.GetFiles(location.Root, "*.tmp"));

        // A partial leftover from a terminated process is never considered a settings file.
        var interrupted = System.IO.Path.Combine(location.Root, ".desktop-settings-interrupted.tmp");
        File.WriteAllText(interrupted, "{\"Theme\":");
        var restarted = new DesktopSettingsStore(location.Path);
        Assert.Equal(existing ? ApplicationTheme.Bootstrap : ApplicationTheme.Light, restarted.ConfiguredTheme);
        Assert.Equal(existing ? "UAH" : null, restarted.ConfiguredLocalCurrency);
        Assert.Equal(220, restarted.ConfiguredKitNameColumnWidth);

        files.FailureStage = null;
        Assert.True(store.Retry().IsSaved);
        Assert.False(store.HasPendingChanges);
        Assert.False(store.CanRetry);
        Assert.Equal(1, events); // Persistence retry must not change valuation preferences again.
        restarted = new DesktopSettingsStore(location.Path);
        Assert.Equal(ApplicationTheme.BootstrapDark, restarted.ConfiguredTheme);
        Assert.Equal("PLN", DesktopCurrencyConfiguration.Load(restarted).LocalCurrency);
        Assert.Equal(417.5, restarted.ConfiguredKitNameColumnWidth);
        Assert.Equal("{\"Theme\":", File.ReadAllText(interrupted));
    }

    [Fact]
    public void AtomicCommit_StagesBesideDestinationAndFlushesAndClosesBeforeReplacement()
    {
        using var location = new SettingsLocation();
        const string previous = "{\"Theme\":\"Light\",\"LocalCurrency\":\"JPY\"}";
        File.WriteAllText(location.Path, previous);
        var files = new ObservedFiles(location.Path, previous);
        var store = new DesktopSettingsStore(location.Path, files);
        Assert.True(store.SaveTheme(ApplicationTheme.Bootstrap).IsSaved);
        Assert.Equal(new[] { "write", "flush", "commit" }, files.Stages);
        using var json = JsonDocument.Parse(File.ReadAllText(location.Path));
        Assert.Equal("Bootstrap", json.RootElement.GetProperty("Theme").GetString());
        Assert.Equal("JPY", json.RootElement.GetProperty("LocalCurrency").GetString());
        Assert.Empty(Directory.GetFiles(location.Root, "*.tmp"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("42")]
    [InlineData("{\"Theme\":{},\"LocalCurrency\":[]}")]
    [InlineData("{\"Theme\":\"FutureTheme\",\"LocalCurrency\":\"CHF\"}")]
    [InlineData("{\"Theme\":99,\"LocalCurrency\":true}")]
    public void MalformedSettings_UseDefaultsWithoutModifyingFileAndAllowCorrection(string json)
    {
        using var location = new SettingsLocation();
        File.WriteAllText(location.Path, json);
        var store = new DesktopSettingsStore(location.Path);
        Assert.Equal(SettingsPersistenceStatus.Recovered, store.Result.Status);
        Assert.Equal(ApplicationTheme.Light, store.ConfiguredTheme);
        var defaults = DesktopCurrencyConfiguration.Load(System.IO.Path.Combine(location.Root, "missing.json"));
        Assert.Equal(defaults.LocalCurrency, DesktopCurrencyConfiguration.Load(store).LocalCurrency);
        Assert.Equal(json, File.ReadAllText(location.Path));
        Assert.True(store.SaveTheme(ApplicationTheme.Dark).IsSaved);
        Assert.Equal(ApplicationTheme.Dark, new DesktopSettingsStore(location.Path).ConfiguredTheme);
    }

    [Theory]
    [InlineData("{\"Theme\":\"BootstrapDark\",\"LocalCurrency\":\"CHF\"}", ApplicationTheme.BootstrapDark, null)]
    [InlineData("{\"Theme\":{},\"LocalCurrency\":\"pln\"}", ApplicationTheme.Light, "PLN")]
    [InlineData("{\"Theme\":\"FutureTheme\",\"LocalCurrency\":\"JPY\"}", ApplicationTheme.Light, "JPY")]
    public void MalformedPreference_RecoversValidSibling(string json, ApplicationTheme expectedTheme, string? expectedCurrency)
    {
        using var location = new SettingsLocation();
        File.WriteAllText(location.Path, json);
        var store = new DesktopSettingsStore(location.Path);
        Assert.Equal(SettingsPersistenceStatus.Recovered, store.Result.Status);
        Assert.Equal(expectedTheme, store.ConfiguredTheme);
        Assert.Equal(expectedCurrency, store.ConfiguredLocalCurrency);
    }

    [Theory]
    [InlineData("null", 220, false)]
    [InlineData("100", 100, false)]
    [InlineData("417.5", 417.5, false)]
    [InlineData("600", 600, false)]
    [InlineData("0", 100, true)]
    [InlineData("-20", 100, true)]
    [InlineData("9999", 600, true)]
    [InlineData("1e400", 220, true)]
    [InlineData("\"wide\"", 220, true)]
    [InlineData("{}", 220, true)]
    public void KitNameColumnWidth_LoadsWithinLimitsAndRecoversOtherPreferences(string value, double expected, bool recovered)
    {
        using var location = new SettingsLocation();
        var json = "{\"Theme\":\"Dark\",\"LocalCurrency\":\"PLN\",\"KitNameColumnWidth\":" + value + "}";
        File.WriteAllText(location.Path, json);
        var store = new DesktopSettingsStore(location.Path);
        Assert.Equal(expected, store.ConfiguredKitNameColumnWidth);
        Assert.Equal(recovered ? SettingsPersistenceStatus.Recovered : SettingsPersistenceStatus.Loaded, store.Result.Status);
        Assert.Equal(ApplicationTheme.Dark, store.ConfiguredTheme);
        Assert.Equal("PLN", store.ConfiguredLocalCurrency);
        Assert.Equal(json, File.ReadAllText(location.Path));
    }

    [Fact]
    public void KitNameColumnWidth_MergesWithPreferencesSavedByOtherStoreInstances()
    {
        using var location = new SettingsLocation();
        var layout = new DesktopSettingsStore(location.Path);
        var preferences = new DesktopSettingsStore(location.Path);
        Assert.True(layout.SaveKitNameColumnWidth(417.5).IsSaved);
        Assert.True(preferences.SaveTheme(ApplicationTheme.Dark).IsSaved);
        Assert.True(preferences.SaveLocalCurrency("PLN").IsSaved);
        Assert.True(layout.SaveKitNameColumnWidth(5000).IsSaved);
        var restarted = new DesktopSettingsStore(location.Path);
        Assert.Equal(600, restarted.ConfiguredKitNameColumnWidth);
        Assert.Equal(ApplicationTheme.Dark, restarted.ConfiguredTheme);
        Assert.Equal("PLN", restarted.ConfiguredLocalCurrency);
    }

    [Fact]
    public void ReadFailure_RetryRestoresPreferencesAndDoesNotOverwriteUnreadableSettings()
    {
        using var location = new SettingsLocation();
        const string previous = "{\"Theme\":\"BootstrapDark\",\"LocalCurrency\":\"PLN\",\"KitNameColumnWidth\":400}";
        File.WriteAllText(location.Path, previous);
        var files = new FaultFiles { DenyRead = true };
        var store = new DesktopSettingsStore(location.Path, files);
        Assert.Equal(SettingsPersistenceStatus.AccessDenied, store.Result.Status);
        Assert.Equal(220, store.ConfiguredKitNameColumnWidth);
        var options = DesktopCurrencyConfiguration.Load(store);
        var currency = new LocalCurrencySettingsService(options, store);
        var themes = new StubThemes(store);
        var vm = new SettingsViewModel(themes, currency, store);
        Assert.True(vm.CanRetryPersistence);
        vm.RetryPersistenceCommand.Execute(null);
        Assert.True(vm.CanRetryPersistence);
        Assert.Equal(previous, File.ReadAllText(location.Path));
        files.DenyRead = false;
        vm.RetryPersistenceCommand.Execute(null);
        Assert.Equal("PLN", options.LocalCurrency);
        Assert.Equal("PLN", vm.SelectedLocalCurrency?.Code);
        Assert.Equal(ApplicationTheme.BootstrapDark, vm.SelectedTheme?.Theme);
        Assert.Equal(400, store.ConfiguredKitNameColumnWidth);
        Assert.Equal(SettingsPersistenceStatus.Loaded, store.Result.Status);
        Assert.False(vm.CanRetryPersistence);
        Assert.Equal(previous, File.ReadAllText(location.Path)); // Read retry never writes defaults.

        files.DenyRead = true;
        Assert.False(currency.ApplyLocalCurrency("JPY").IsSaved);
        Assert.Equal(previous, File.ReadAllText(location.Path));
        files.DenyRead = false;
        Assert.True(store.Retry().IsSaved);
        var restarted = new DesktopSettingsStore(location.Path);
        Assert.Equal(ApplicationTheme.BootstrapDark, restarted.ConfiguredTheme);
        Assert.Equal("JPY", restarted.ConfiguredLocalCurrency);
        Assert.Equal(400, restarted.ConfiguredKitNameColumnWidth);
    }

    [Fact]
    public void ReadOnlyFile_ShowsTemporarySelectionAndRetrySavesWithoutAnotherCurrencyEvent()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var location = new SettingsLocation();
        File.WriteAllText(location.Path, "{\"Theme\":\"BootstrapDark\",\"LocalCurrency\":\"UAH\"}");
        var previous = File.ReadAllBytes(location.Path);
        var store = new DesktopSettingsStore(location.Path);
        var currency = new LocalCurrencySettingsService(DesktopCurrencyConfiguration.Load(store), store);
        var vm = new SettingsViewModel(new StubThemes(store), currency, store);
        var notifications = new List<string?>();
        vm.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);
        var events = 0;
        currency.LocalCurrencyChanged += (_, _) => events++;
        File.SetAttributes(location.Path, FileAttributes.ReadOnly);
        try
        {
            vm.SelectedLocalCurrency = vm.LocalCurrencies.Single(item => item.Code == "PLN");
            Assert.Equal(SettingsPersistenceStatus.AccessDenied, store.Result.Status);
            Assert.Equal("PLN", currency.CurrentCurrencyCode);
            Assert.Equal("PLN", vm.SelectedLocalCurrency.Code);
            Assert.True(vm.HasUnsavedPreferences);
            Assert.True(vm.RetryPersistenceCommand.CanExecute(null));
            Assert.Contains("this session", vm.PersistenceMessage);
            Assert.Contains(nameof(vm.PersistenceMessage), notifications);
            Assert.Equal(previous, File.ReadAllBytes(location.Path));
            Assert.Equal("UAH", DesktopCurrencyConfiguration.Load(location.Path).LocalCurrency);
            vm.RetryPersistenceCommand.Execute(null);
            Assert.True(vm.HasUnsavedPreferences);
            Assert.Equal(1, events);
        }
        finally { File.SetAttributes(location.Path, FileAttributes.Normal); }

        vm.RetryPersistenceCommand.Execute(null);
        Assert.False(vm.HasUnsavedPreferences);
        Assert.False(vm.CanRetryPersistence);
        Assert.Contains("saved successfully", vm.PersistenceMessage);
        Assert.Equal(1, events);
        var restarted = new DesktopSettingsStore(location.Path);
        Assert.Equal("PLN", DesktopCurrencyConfiguration.Load(restarted).LocalCurrency);
        Assert.Equal(ApplicationTheme.BootstrapDark, restarted.ConfiguredTheme);
    }

    [Fact]
    public void ReadOnlyDirectory_ReturnsAccessFailureAndRetriesAfterAccessIsRestored()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var location = new SettingsLocation();
        var directory = new DirectoryInfo(location.Root);
        var restricted = directory.GetAccessControl();
        var deny = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.Write, AccessControlType.Deny);
        restricted.AddAccessRule(deny);
        var store = new DesktopSettingsStore(location.Path);
        try
        {
            directory.SetAccessControl(restricted);
            Assert.Equal(SettingsPersistenceStatus.AccessDenied, store.SaveTheme(ApplicationTheme.Bootstrap).Status);
            Assert.False(File.Exists(location.Path));
        }
        finally
        {
            restricted.RemoveAccessRuleSpecific(deny);
            directory.SetAccessControl(restricted);
        }
        Assert.True(store.Retry().IsSaved);
        Assert.Equal(ApplicationTheme.Bootstrap, new DesktopSettingsStore(location.Path).ConfiguredTheme);
    }

    [Fact]
    public void SameCurrencySelection_RetriesFailedSaveAndPreservesTheme()
    {
        using var location = new SettingsLocation();
        File.WriteAllText(location.Path, "{\"Theme\":\"Bootstrap\",\"LocalCurrency\":\"UAH\"}");
        var files = new FaultFiles { FailureStage = "commit" };
        var store = new DesktopSettingsStore(location.Path, files);
        var currency = new LocalCurrencySettingsService(DesktopCurrencyConfiguration.Load(store), store);
        Assert.False(currency.ApplyLocalCurrency("PLN").IsSaved);
        files.FailureStage = null;
        Assert.True(currency.ApplyLocalCurrency("PLN").IsSaved);
        Assert.Equal(ApplicationTheme.Bootstrap, new DesktopSettingsStore(location.Path).ConfiguredTheme);
        Assert.Throws<InvalidOperationException>(() => currency.ApplyLocalCurrency("CHF"));
        Assert.Equal("PLN", currency.CurrentCurrencyCode);
    }

    private sealed class StubThemes : IApplicationThemeService
    {
        private readonly DesktopSettingsStore _settings;
        public StubThemes(DesktopSettingsStore settings)
        {
            _settings = settings;
            CurrentTheme = settings.ConfiguredTheme;
            settings.Reloaded += (_, _) => CurrentTheme = settings.ConfiguredTheme;
        }
        public IReadOnlyList<ApplicationThemeOption> AvailableThemes => Enum.GetValues<ApplicationTheme>().Select(theme => new ApplicationThemeOption(theme, theme.ToString(), "")).ToArray();
        public ApplicationTheme CurrentTheme { get; private set; }
        public void ApplyConfiguredTheme() { }
        public SettingsPersistenceResult ApplyTheme(ApplicationTheme theme)
        {
            CurrentTheme = theme;
            return _settings.SaveTheme(theme);
        }
    }

    internal sealed class SettingsLocation : IDisposable
    {
        public string Root { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "StashAndBench.SettingsTests", Guid.NewGuid().ToString("N"));
        public string Path => System.IO.Path.Combine(Root, "desktop-settings.json");
        public SettingsLocation() => Directory.CreateDirectory(Root);
        public void Dispose() => Directory.Delete(Root, recursive: true);
    }

    internal sealed class FaultFiles : DesktopSettingsFileOperations
    {
        public string? FailureStage { get; set; }
        public bool DenyRead { get; set; }
        public override Stream OpenRead(string path) => DenyRead ? throw new UnauthorizedAccessException("Test read denial") : base.OpenRead(path);
        public override Stream CreateTemporaryFile(string path) => FailureStage switch
        {
            "create" => throw new IOException("Test creation interruption"),
            "close" => new CloseFailureStream(path),
            _ => base.CreateTemporaryFile(path)
        };
        public override void WriteContents(Stream stream, byte[] contents)
        {
            if (FailureStage == "write")
            {
                stream.Write(contents.AsSpan(0, contents.Length / 2));
                throw new IOException("Test partial write interruption");
            }
            base.WriteContents(stream, contents);
        }
        public override void FlushToDisk(Stream stream)
        {
            base.FlushToDisk(stream);
            if (FailureStage == "flush") throw new IOException("Test flush interruption");
        }
        public override void Commit(string temporaryPath, string destinationPath)
        {
            if (FailureStage == "commit") throw new IOException("Test pre-commit interruption");
            base.Commit(temporaryPath, destinationPath);
        }
    }

    private sealed class CloseFailureStream : FileStream
    {
        public CloseFailureStream(string path)
            : base(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)
        {
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) throw new IOException("Test close interruption");
        }
    }

    private sealed class ObservedFiles : DesktopSettingsFileOperations
    {
        private readonly string _destination;
        private readonly string _previous;

        public ObservedFiles(
            string destination,
            string previous)
        {
            _destination = destination;
            _previous = previous;
        }

        public List<string> Stages { get; } = [];
        public override void WriteContents(Stream stream, byte[] contents)
        {
            Assert.Equal(_previous, File.ReadAllText(_destination));
            Stages.Add("write");
            base.WriteContents(stream, contents);
        }
        public override void FlushToDisk(Stream stream)
        {
            Assert.Equal(_previous, File.ReadAllText(_destination));
            Stages.Add("flush");
            base.FlushToDisk(stream);
        }
        public override void Commit(string temporaryPath, string destinationPath)
        {
            Assert.Equal(System.IO.Path.GetDirectoryName(destinationPath), System.IO.Path.GetDirectoryName(temporaryPath));
            Assert.Equal(_previous, File.ReadAllText(_destination));
            using (var stream = File.Open(temporaryPath, FileMode.Open, FileAccess.Read, FileShare.None))
            using (var json = JsonDocument.Parse(stream))
                Assert.Equal("Bootstrap", json.RootElement.GetProperty("Theme").GetString());
            Stages.Add("commit");
            base.Commit(temporaryPath, destinationPath);
        }
    }
}
