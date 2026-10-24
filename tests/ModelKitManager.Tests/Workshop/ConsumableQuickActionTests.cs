using System.Globalization;
using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelKitManager.Application;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Desktop.ViewModels;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Infrastructure;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Tests.Workshop;

public sealed class ConsumableQuickActionTests
{
    [Theory]
    [InlineData("2.125", "0.125")]
    [InlineData("1", "-1")]
    [InlineData("0.125", "-0.125")]
    public async Task ConcurrentAdjustments_OnSeparateConnections_DetectConflictAndAllowRetry(
        string initialText, string adjustmentText)
    {
        using var fixture = new Fixture();
        var initial = decimal.Parse(initialText, CultureInfo.InvariantCulture);
        var adjustment = decimal.Parse(adjustmentText, CultureInfo.InvariantCulture);
        await fixture.EditAsync(item => item.CurrentQuantity = initial);
        using var firstConnection = fixture.OpenConnection();
        using var secondConnection = fixture.OpenConnection();
        Assert.NotSame(firstConnection, secondConnection);
        var firstStore = fixture.Store(firstConnection);
        var secondStore = fixture.Store(secondConnection);
        var gate = new ReadGate(2);
        var first = fixture.Service(gate.Wrap(firstStore));
        var second = fixture.Service(gate.Wrap(secondStore));

        var results = await Task.WhenAll(
            first.AdjustConsumableQuantityAsync(1, adjustment),
            second.AdjustConsumableQuantityAsync(1, adjustment)).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Single(results, result => result.IsSuccess);
        var conflict = Assert.Single(results, result => !result.IsSuccess);
        Assert.Contains(conflict.Validation.Errors, error => error.Message.Contains("changed"));
        Assert.Equal(initial + adjustment, (await fixture.Workshop.GetConsumableAsync(1))!.CurrentQuantity);
        var retry = await fixture.Workshop.AdjustConsumableQuantityAsync(1, adjustment);
        Assert.Equal(initial + adjustment * 2 >= 0, retry.IsSuccess);
        Assert.Equal(initial + adjustment * (retry.IsSuccess ? 2 : 1),
            (await fixture.Workshop.GetConsumableAsync(1))!.CurrentQuantity);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrentSetActions_RejectStaleSnapshots(bool approximate)
    {
        using var fixture = new Fixture();
        if (approximate)
            await fixture.EditAsync(item => item.TrackingMode = ConsumableTrackingMode.ApproximateLevel);
        using var firstConnection = fixture.OpenConnection();
        using var secondConnection = fixture.OpenConnection();
        var gate = new ReadGate(2);
        var first = fixture.Service(gate.Wrap(fixture.Store(firstConnection)));
        var second = fixture.Service(gate.Wrap(fixture.Store(secondConnection)));
        var results = approximate
            ? await Task.WhenAll(
                first.SetConsumableApproximateLevelAsync(1, ConsumableApproximateLevel.Low),
                second.SetConsumableApproximateLevelAsync(1, ConsumableApproximateLevel.Empty))
            : await Task.WhenAll(first.SetConsumableQuantityAsync(1, 9.125m),
                second.AdjustConsumableQuantityAsync(1, 0.125m));
        Assert.Single(results, result => result.IsSuccess);
        Assert.Single(results, result => result.Validation.Errors.Any(error => error.Message.Contains("changed")));
        var saved = (await fixture.Workshop.GetConsumableAsync(1))!;
        Assert.Equal(approximate ? 1m : results.Single(result => result.IsSuccess).Value!.CurrentQuantity,
            saved.CurrentQuantity);
        Assert.Equal(approximate ? results.Single(result => result.IsSuccess).Value!.ApproximateLevel
            : ConsumableApproximateLevel.Half, saved.ApproximateLevel);
    }

    [Theory]
    [InlineData("Mode")]
    [InlineData("Unit")]
    [InlineData("Minimum")]
    [InlineData("Notes")]
    [InlineData("Currency")]
    [InlineData("Delete")]
    public async Task ConcurrentEdits_AreNotOverwritten_EvenWithFixedTimestamps(string change)
    {
        using var fixture = new Fixture();
        using var connection = fixture.OpenConnection();
        var gate = new ReadGate(1, autoRelease: false);
        var service = fixture.Service(gate.Wrap(fixture.Store(connection)));
        var action = service.AdjustConsumableQuantityAsync(1, 1);
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var original = (await fixture.Workshop.GetConsumableAsync(1))!;
        if (change == "Delete")
            await fixture.Workshop.DeleteConsumableAsync(1);
        else
            await fixture.EditAsync(item =>
            {
                switch (change)
                {
                    case "Mode": item.TrackingMode = ConsumableTrackingMode.NotTracked; break;
                    case "Unit": item.QuantityUnit = ConsumableQuantityUnit.Grams; break;
                    case "Minimum": item.MinimumQuantity = 5; break;
                    case "Notes": item.Notes = "Edited elsewhere"; break;
                    case "Currency": item.CostLocal = 1; item.LocalCurrencyCode = "EUR"; break;
                }
            });
        gate.Release.TrySetResult();
        var result = await action;
        Assert.False(result.IsSuccess);
        Assert.Equal(change == "Delete", result.IsMissing);
        if (change == "Delete") return;
        var saved = (await fixture.Workshop.GetConsumableAsync(1))!;
        Assert.Equal(original.UpdatedAt, saved.UpdatedAt);
        Assert.Equal(1m, saved.CurrentQuantity);
        if (change == "Notes") Assert.Equal("Edited elsewhere", saved.Notes);
        if (change == "Mode") Assert.Equal(ConsumableTrackingMode.NotTracked, saved.TrackingMode);
        if (change == "Unit") Assert.Equal(ConsumableQuantityUnit.Grams, saved.QuantityUnit);
        if (change == "Currency") Assert.Equal("EUR", saved.LocalCurrencyCode);
        if (change == "Minimum") Assert.Equal(5m, saved.MinimumQuantity);
    }

    [Fact]
    public async Task QuantityBoundariesAndFractionalPrecision_AreValidatedWithoutClamping()
    {
        using var fixture = new Fixture();
        Assert.True((await fixture.Workshop.AdjustConsumableQuantityAsync(1, -1)).IsSuccess);
        Assert.False((await fixture.Workshop.AdjustConsumableQuantityAsync(1, -1)).IsSuccess);
        Assert.False((await fixture.Workshop.SetConsumableQuantityAsync(1, -0.000001m)).IsSuccess);
        Assert.Equal(0m, (await fixture.Workshop.GetConsumableAsync(1))!.CurrentQuantity);
        Assert.True((await fixture.Workshop.SetConsumableQuantityAsync(1, 0.000125m)).IsSuccess);
        Assert.False((await fixture.Workshop.AdjustConsumableQuantityAsync(1, -1)).IsSuccess);
        Assert.True((await fixture.Workshop.AdjustConsumableQuantityAsync(1, 0.000125m)).IsSuccess);
        Assert.Equal(0.00025m, (await fixture.Workshop.GetConsumableAsync(1))!.CurrentQuantity);
        Assert.True((await fixture.Workshop.SetConsumableQuantityAsync(1, decimal.MaxValue)).IsSuccess);
        Assert.False((await fixture.Workshop.AdjustConsumableQuantityAsync(1, 1)).IsSuccess);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task QuickActions_KeepFullApplicationValidation(bool approximate)
    {
        using var fixture = new Fixture();
        await fixture.EditAsync(item =>
        {
            item.CostLocal = 5;
            item.LocalCurrencyCode = null;
            if (approximate) item.TrackingMode = ConsumableTrackingMode.ApproximateLevel;
        });
        var result = approximate
            ? await fixture.Workshop.SetConsumableApproximateLevelAsync(1, ConsumableApproximateLevel.Low)
            : await fixture.Workshop.AdjustConsumableQuantityAsync(1, 1);
        Assert.False(result.IsSuccess);
        Assert.Contains(result.Validation.Errors, error => error.Field == nameof(Consumable.LocalCurrencyCode));
        Assert.Equal(1m, (await fixture.Workshop.GetConsumableAsync(1))!.CurrentQuantity);
        Assert.Equal(ConsumableApproximateLevel.Half, (await fixture.Workshop.GetConsumableAsync(1))!.ApproximateLevel);
    }

    [Fact]
    public async Task QuickActions_CaptureTargetBeforeReentrantSelection_AndExcludeOtherMutations()
    {
        using var fixture = new Fixture();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var wrapped = ServiceProxy.Wrap<IWorkshopService>(fixture.Workshop, out var proxy);
        var calls = 0;
        proxy.Overrides[nameof(IWorkshopService.AdjustConsumableQuantityAsync)] = (_, args) => UpdateAsync(args);
        async Task<WorkshopSaveResult<Consumable>> UpdateAsync(object?[] args)
        {
            ++calls;
            Assert.Equal(1, args[0]);
            started.TrySetResult();
            await release.Task;
            return await fixture.Workshop.AdjustConsumableQuantityAsync((int)args[0]!, (decimal)args[1]!);
        }
        using var viewModel = fixture.List(wrapped);
        await viewModel.InitializeAsync();
        await viewModel.OpenConsumableDetailsAsync(1);
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(viewModel.IsMutating) && viewModel.IsMutating)
                viewModel.SelectedConsumable = viewModel.Consumables.Single(item => item.Id == 2);
        };
        var update = viewModel.IncreaseQuantityCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(viewModel.IncreaseQuantityCommand.CanExecute(null));
        Assert.False(viewModel.SetQuantityCommand.CanExecute(null));
        Assert.False(viewModel.UseOneCommand.CanExecute(null));
        Assert.False(viewModel.DeleteCommand.CanExecute(viewModel.SelectedConsumable));
        Assert.False(viewModel.EditCommand.CanExecute(viewModel.SelectedConsumable));
        Assert.False(viewModel.AddToolRelationshipCommand.CanExecute(null));
        await viewModel.SetQuantityCommand.ExecuteAsync(null);
        await viewModel.UseOneCommand.ExecuteAsync(null);
        await viewModel.DeleteCommand.ExecuteAsync(viewModel.SelectedConsumable);
        viewModel.EditCommand.Execute(viewModel.SelectedConsumable);
        Assert.Equal(1, calls);
        Assert.Empty(fixture.Dialogs.Errors);
        release.TrySetResult();
        await update;
        Assert.False(viewModel.IsMutating);
        Assert.Equal(2, viewModel.SelectedConsumableDetails!.Id);
        Assert.Equal(2m, (await fixture.Workshop.GetConsumableAsync(1))!.CurrentQuantity);
        Assert.Equal(1m, (await fixture.Workshop.GetConsumableAsync(2))!.CurrentQuantity);
    }

    [Fact]
    public async Task ApproximateAction_CapturesTargetAndLevelBeforePublishingBusyState()
    {
        using var fixture = new Fixture();
        await fixture.EditAsync(item => item.TrackingMode = ConsumableTrackingMode.ApproximateLevel);
        using var viewModel = fixture.List();
        await viewModel.InitializeAsync();
        await viewModel.OpenConsumableDetailsAsync(1);
        viewModel.SelectedQuickApproximateLevel = viewModel.ApproximateLevels.Single(
            option => option.ApproximateLevel == ConsumableApproximateLevel.Low);
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName != nameof(viewModel.IsMutating) || !viewModel.IsMutating) return;
            viewModel.SelectedQuickApproximateLevel = viewModel.ApproximateLevels.Single(
                option => option.ApproximateLevel == ConsumableApproximateLevel.Empty);
            viewModel.SelectedConsumable = viewModel.Consumables.Single(item => item.Id == 2);
        };
        await viewModel.SetApproximateLevelCommand.ExecuteAsync(null);
        Assert.Equal(ConsumableApproximateLevel.Low, (await fixture.Workshop.GetConsumableAsync(1))!.ApproximateLevel);
        Assert.Equal(ConsumableApproximateLevel.Half, (await fixture.Workshop.GetConsumableAsync(2))!.ApproximateLevel);
        Assert.Equal(2, viewModel.SelectedConsumableDetails!.Id);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    [InlineData("uk-UA")]
    public async Task SetQuantity_UsesLocalOrInvariantDecimalSeparatorWithoutRounding(string cultureName)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            using var fixture = new Fixture();
            using var viewModel = fixture.List();
            await viewModel.InitializeAsync();
            await viewModel.OpenConsumableDetailsAsync(1);
            foreach (var input in new[] { 0.000125m.ToString(CultureInfo.CurrentCulture), "0.000125" })
            {
                viewModel.SetQuantityText = input;
                await viewModel.SetQuantityCommand.ExecuteAsync(null);
                Assert.Equal(0.000125m, (await fixture.Workshop.GetConsumableAsync(1))!.CurrentQuantity);
                Assert.Equal(0.000125m.ToString(CultureInfo.CurrentCulture), viewModel.SetQuantityText);
            }
            Assert.Empty(fixture.Dialogs.Errors);
        }
        finally { CultureInfo.CurrentCulture = previousCulture; }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedOrCanceledAction_ReleasesMutationGuard(bool cancel)
    {
        using var fixture = new Fixture();
        var wrapped = ServiceProxy.Wrap<IWorkshopService>(fixture.Workshop, out var proxy);
        proxy.Overrides[nameof(IWorkshopService.AdjustConsumableQuantityAsync)] = (_, _) => cancel
            ? Task.FromCanceled<WorkshopSaveResult<Consumable>>(new CancellationToken(true))
            : Task.FromResult(WorkshopSaveResult<Consumable>.Missing());
        using var viewModel = fixture.List(wrapped);
        await viewModel.InitializeAsync();
        await viewModel.OpenConsumableDetailsAsync(1);
        if (cancel)
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => viewModel.IncreaseQuantityCommand.ExecuteAsync(null));
        else
            await viewModel.IncreaseQuantityCommand.ExecuteAsync(null);
        Assert.False(viewModel.IsMutating);
        Assert.True(viewModel.CanChangeQuantity);
        Assert.Equal(1m, (await fixture.Workshop.GetConsumableAsync(1))!.CurrentQuantity);
        Assert.Equal(cancel ? 0 : 1, fixture.Dialogs.Errors.Count);
    }

    [Theory]
    [InlineData(ConsumableStockState.LowStock, true)]
    [InlineData(ConsumableStockState.LowStock, false)]
    [InlineData(ConsumableStockState.OutOfStock, true)]
    public async Task QuickActions_RefreshFiltersAndClearDetailsWhenItemLeavesFilter(
        ConsumableStockState state, bool increase)
    {
        using var fixture = new Fixture();
        await fixture.EditAsync(item => { item.CurrentQuantity = state == ConsumableStockState.OutOfStock ? 0 : 1; item.MinimumQuantity = 2; });
        using var viewModel = fixture.List();
        await viewModel.ShowStockStateAsync(state);
        await viewModel.OpenConsumableDetailsAsync(1);
        await (increase ? viewModel.IncreaseQuantityCommand : viewModel.DecreaseQuantityCommand).ExecuteAsync(null);
        Assert.DoesNotContain(viewModel.Consumables, item => item.Id == 1);
        Assert.Null(viewModel.SelectedConsumable);
        Assert.Null(viewModel.SelectedConsumableDetails);
        Assert.False(viewModel.SetQuantityCommand.CanExecute(null));
        Assert.Equal(state, viewModel.SelectedStockStateFilter!.StockState);
    }

    [Fact]
    public async Task PresetsAndFractionalControls_AreExplicitAndConsistent()
    {
        using var fixture = new Fixture();
        await fixture.EditAsync(item => { item.CurrentQuantity = 0.000125m; item.MinimumQuantity = 1; });
        await fixture.EditAsync(item => item.CurrentQuantity = 0, id: 2);
        using var viewModel = fixture.List();
        await viewModel.ShowLowStockCommand.ExecuteAsync(null);
        Assert.Equal(1, Assert.Single(viewModel.Consumables).Id);
        Assert.Contains("Low Stock", viewModel.FilterSummaryText);
        Assert.Contains("excludes out of stock", viewModel.FilterSummaryText);
        Assert.False(viewModel.NeedsRestockOnly);
        await viewModel.OpenConsumableDetailsAsync(1);
        Assert.Equal(0.000125m.ToString(CultureInfo.CurrentCulture), viewModel.SetQuantityText);
        Assert.Contains(viewModel.SetQuantityText!, viewModel.SelectedConsumableDetails!.CurrentStock);
        Assert.False(viewModel.DecreaseQuantityCommand.CanExecute(null));
        Assert.False(viewModel.UseOneCommand.CanExecute(null));
        Assert.Contains("require at least 1", viewModel.QuantityRestrictionText);
        Assert.Equal("Milliliters", viewModel.SelectedConsumableDetails.QuantityUnit);
        viewModel.NeedsRestockOnly = true;
        await viewModel.ReloadAsync();
        Assert.Null(viewModel.SelectedStockStateFilter);
        Assert.Equal(2, viewModel.Consumables.Count);
        Assert.Contains("Low or Out of Stock", viewModel.FilterSummaryText);
        await viewModel.ShowAllConsumablesCommand.ExecuteAsync(null);
        Assert.False(viewModel.NeedsRestockOnly);
        Assert.Null(viewModel.SelectedStockStateFilter);
        Assert.Equal("Preset: All Consumables", viewModel.FilterSummaryText);
        await viewModel.ShowLowStockViewAsync();
        Assert.Equal(1, Assert.Single(viewModel.Consumables).Id);
        await viewModel.ShowStockStateAsync(ConsumableStockState.OutOfStock);
        await viewModel.OpenConsumableDetailsAsync(2);
        Assert.False(viewModel.CanSubtractOne);
        Assert.True(viewModel.CanChangeQuantity);
    }

    [Fact]
    public async Task EditorModeChangesAndQuickActions_PreserveInactiveSavedValues()
    {
        using var fixture = new Fixture();
        using var editor = new ConsumableEditViewModel(fixture.Workshop,
            fixture.Services.GetRequiredService<IKitLookupService>(),
            fixture.Services.GetRequiredService<IWorkshopLookupService>(), fixture.Dialogs,
            fixture.Services.GetRequiredService<ICurrencyConversionService>(),
            fixture.Services.GetRequiredService<CurrencyOptions>(), new LocalCurrency());
        Assert.True(await editor.LoadForEditAsync(1));
        foreach (var mode in new[] { ConsumableTrackingMode.ApproximateLevel, ConsumableTrackingMode.NotTracked, ConsumableTrackingMode.ExactQuantity })
        {
            editor.SelectedTrackingMode = editor.TrackingModes.Single(option => option.TrackingMode == mode);
            await editor.SaveCommand.ExecuteAsync(null);
            var saved = (await fixture.Workshop.GetConsumableAsync(1))!;
            Assert.Equal(mode, saved.TrackingMode);
            Assert.Equal(1m, saved.CurrentQuantity);
            Assert.Equal(ConsumableQuantityUnit.Milliliters, saved.QuantityUnit);
            Assert.Equal(ConsumableApproximateLevel.Half, saved.ApproximateLevel);
            Assert.Equal(2m, saved.MinimumQuantity);
            Assert.Equal(3m, saved.TargetQuantity);
            Assert.Equal(5m, saved.PackageSize);
            if (mode == ConsumableTrackingMode.ApproximateLevel)
            {
                Assert.False((await fixture.Workshop.AdjustConsumableQuantityAsync(1, 1)).IsSuccess);
                Assert.True((await fixture.Workshop.SetConsumableApproximateLevelAsync(1, ConsumableApproximateLevel.Low)).IsSuccess);
                Assert.Equal(1m, (await fixture.Workshop.GetConsumableAsync(1))!.CurrentQuantity);
            }
            if (mode == ConsumableTrackingMode.NotTracked)
                Assert.False((await fixture.Workshop.SetConsumableApproximateLevelAsync(1, ConsumableApproximateLevel.Low)).IsSuccess);
        }
        Assert.True((await fixture.Workshop.AdjustConsumableQuantityAsync(1, 1)).IsSuccess);
        Assert.Equal(ConsumableApproximateLevel.Half, (await fixture.Workshop.GetConsumableAsync(1))!.ApproximateLevel);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    private sealed class ReadGate
    {
        private readonly int _participants;
        private readonly bool _autoRelease;

        public ReadGate(
            int participants,
            bool autoRelease = true)
        {
            _participants = participants;
            _autoRelease = autoRelease;
        }

        private int _reads;
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IWorkshopStore Wrap(IWorkshopStore store)
        {
            var wrapped = ServiceProxy.Wrap(store, out var proxy);
            proxy.Overrides[nameof(IWorkshopStore.GetConsumableAsync)] = (_, args) => ReadAsync(args);
            async Task<Consumable?> ReadAsync(object?[] args)
            {
                var result = await store.GetConsumableAsync((int)args[0]!, (CancellationToken)args[1]!);
                if (Interlocked.Increment(ref _reads) == _participants)
                {
                    Entered.TrySetResult();
                    if (_autoRelease) Release.TrySetResult();
                }
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(10));
                return result;
            }
            return wrapped;
        }
    }

    public class ServiceProxy : DispatchProxy
    {
        private object _target = null!;
        public Dictionary<string, Func<MethodInfo, object?[], object?>> Overrides { get; } = [];
        public static T Wrap<T>(T target, out ServiceProxy proxy) where T : class
        {
            var result = Create<T, ServiceProxy>();
            proxy = (ServiceProxy)(object)result;
            proxy._target = target;
            return result;
        }
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (Overrides.TryGetValue(method!.Name, out var action)) return action(method, args!);
            try { return method.Invoke(_target, args); }
            catch (TargetInvocationException error) { throw error.InnerException!; }
        }
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "ModelKitManager.Tests", Guid.NewGuid().ToString("N"));
        private readonly FixedClock _clock = new();
        public ServiceProvider Services { get; }
        public IWorkshopService Workshop => Services.GetRequiredService<IWorkshopService>();
        public Dialogs Dialogs { get; } = new();
        public Fixture()
        {
            Directory.CreateDirectory(_root);
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<TimeProvider>(_clock);
            services.AddApplication();
            services.AddInfrastructure(Path.Combine(_root, "test.db"));
            Services = services.BuildServiceProvider();
            using var db = Services.GetRequiredService<IDbContextFactory<ModelKitManagerDbContext>>().CreateDbContext();
            db.Database.EnsureCreated();
            db.ConsumableCategories.Add(new ConsumableCategory { Id = 1, Name = "Paint" });
            for (var id = 1; id <= 2; ++id)
                db.Consumables.Add(new Consumable
                {
                    Id = id, Name = $"Paint {id}", ConsumableCategoryId = 1,
                    TrackingMode = ConsumableTrackingMode.ExactQuantity, CurrentQuantity = 1,
                    QuantityUnit = ConsumableQuantityUnit.Milliliters, MinimumQuantity = 2,
                    TargetQuantity = 3, ApproximateLevel = ConsumableApproximateLevel.Half, PackageSize = 5
                });
            db.SaveChanges();
        }
        public async Task EditAsync(Action<Consumable> change, int id = 1)
        {
            await using var db = await Services.GetRequiredService<IDbContextFactory<ModelKitManagerDbContext>>().CreateDbContextAsync();
            change(await db.Consumables.SingleAsync(item => item.Id == id));
            await db.SaveChangesAsync();
        }
        public SqliteConnection OpenConnection()
        {
            var connection = new SqliteConnection($"Data Source={Path.Combine(_root, "test.db")};Pooling=False");
            connection.Open();
            return connection;
        }
        public IWorkshopStore Store(SqliteConnection connection) => new EfWorkshopStore(new ConnectionFactory(connection, _clock));
        public IWorkshopService Service(IWorkshopStore store) => ActivatorUtilities.CreateInstance<WorkshopService>(Services, store);
        public ConsumablesListViewModel List(IWorkshopService? workshop = null) => new(workshop ?? Workshop,
            Services.GetRequiredService<IKitLookupService>(), Services.GetRequiredService<IWorkshopLookupService>(),
            Dialogs, new ExternalLinks(), Services.GetRequiredService<CurrencyOptions>(), new LocalCurrency(), new TestTimeProvider());
        public void Dispose()
        {
            Services.Dispose();
            SqliteConnection.ClearAllPools();
            Directory.Delete(_root, recursive: true);
        }
    }

    private sealed class ConnectionFactory : IDbContextFactory<ModelKitManagerDbContext>
    {
        private readonly SqliteConnection _connection;
        private readonly TimeProvider _clock;

        public ConnectionFactory(
            SqliteConnection connection,
            TimeProvider timeProvider)
        {
            _connection = connection;
            _clock = timeProvider;
        }

        public ModelKitManagerDbContext CreateDbContext() => new(
            new DbContextOptionsBuilder<ModelKitManagerDbContext>().UseSqlite(_connection).Options, _clock);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 10, 21, 10, 0, 0, TimeSpan.Zero);
    }

    private sealed class Dialogs : IUserDialogService
    {
        public List<string> Errors { get; } = [];
        public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Cancel") => Task.FromResult(true);
        public Task ShowErrorAsync(string title, string message) { Errors.Add(message); return Task.CompletedTask; }
    }

    private sealed class ExternalLinks : IExternalLinkService
    {
        public Task<bool> OpenAsync(string? url) => Task.FromResult(true);
    }

    private sealed class LocalCurrency : ILocalCurrencySettingsService
    {
        public IReadOnlyList<LocalCurrencyOption> AvailableCurrencies => [];
        public string CurrentCurrencyCode => "UAH";
        public event EventHandler<LocalCurrencyChangedEventArgs>? LocalCurrencyChanged { add { } remove { } }
        public ModelKitManager.Desktop.Configuration.SettingsPersistenceResult ApplyLocalCurrency(string currencyCode) => ModelKitManager.Desktop.Configuration.SettingsPersistenceResult.Saved;
    }
}
