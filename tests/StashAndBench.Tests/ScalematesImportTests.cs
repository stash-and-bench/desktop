using System.Text;
using CsvHelper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Application;
using StashAndBench.Application.Import;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.ModelKits;
using StashAndBench.Application.Persistence;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Enums;
using StashAndBench.Infrastructure.Persistence;

namespace StashAndBench.Tests;

public sealed class ScalematesImportTests
{
    private const string Header = "Scale,Title,Brand,Number,Topic,Type,Price,Bought on,Bought at,Location,Room,Shelf,Box,Link";
    private const string Link = "https://www.scalemates.com/kits/example";

    [Fact]
    public async Task ScaleMerge_CannotDeleteCachedScaleBetweenImportValidationAndSave()
    {
        using var fixture = new Fixture();
        var service = fixture.Services.GetRequiredService<ILookupManagementService>();
        var source = (await service.CreateAsync(LookupType.Scale, "1/72")).Lookup!;
        var target = (await service.CreateAsync(LookupType.Scale, "1:72")).Lookup!;
        var paused = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Store.BeforeAdd = (_, call) =>
        {
            if (call != 2) return Task.CompletedTask;
            paused.SetResult();
            return resume.Task;
        };
        var import = fixture.ImportAsync(Csv(Row("First"), Row("Second", Link + "-2")));
        bool merged;
        try
        {
            await paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var preview = await service.PreviewScaleMergeAsync(source, target);
            merged = await service.TryMergeScalesAsync(preview!);
        }
        finally
        {
            resume.SetResult();
        }

        Assert.Equal(2, (await import).ImportedRows);
        Assert.False(merged);
        var current = await service.PreviewScaleMergeAsync(source, target);
        Assert.Equal(2, current?.KitCount);
        Assert.True(await service.TryMergeScalesAsync(current!));
        using var db = fixture.Factory.CreateDbContext();
        Assert.All(await db.ModelKits.ToListAsync(), kit => Assert.Equal(target.Id, kit.ScaleId));
    }

    [Fact]
    public async Task ScaleMerge_ImportsPreferExactThenEquivalentEvenBeforeAnyMerge()
    {
        using var fixture = new Fixture();
        using var db = fixture.Factory.CreateDbContext();
        db.Scales.AddRange(new Scale { Name = "1/72" }, new Scale { Name = "1:72" },
            new Scale { Name = "1:24", IsActive = false });
        await db.SaveChangesAsync();
        string ScaleRow(string name) => Row(name, Link + name.Replace('/', '-'), scale: name);
        var result = await fixture.ImportAsync(Csv(ScaleRow("1/72"), ScaleRow("1:72"),
            ScaleRow("1/24"), ScaleRow("1/024"), ScaleRow("1/144"), ScaleRow("1:144")));
        Assert.Equal(6, result.ImportedRows);
        var assigned = await db.ModelKits.ToDictionaryAsync(kit => kit.Name, kit => kit.ScaleId);
        var scales = await db.Scales.ToDictionaryAsync(scale => scale.Name);
        Assert.Equal(5, scales.Count);
        Assert.Equal(scales["1/72"].Id, assigned["1/72"]);
        Assert.Equal(scales["1:72"].Id, assigned["1:72"]);
        Assert.Equal(scales["1:24"].Id, assigned["1/24"]);
        Assert.False(scales["1:24"].IsActive);
        Assert.Equal(scales["1/024"].Id, assigned["1/024"]);
        Assert.Equal(scales["1/144"].Id, assigned["1:144"]);
    }

    [Theory]
    [InlineData("too,few,columns\n")]
    [InlineData("1/72,\"unterminated title,Maker,12,,Full kits,,,,,,,,https://example.com/broken\n")]
    public async Task MalformedCsv_AfterCommits_PreservesCountsErrorsAndRetryAccounting(string malformed)
    {
        using var fixture = new Fixture();
        var prefix = Csv(Row("", Link), Row("Copy one", topic: "First line\r\nSecond line"), "", Row("Copy two"));
        var result = await fixture.ImportAsync(prefix + malformed);

        Assert.Equal(ScalematesImportOutcome.Failed, result.Outcome);
        Assert.Equal(4, result.TotalRows);
        Assert.Equal(2, result.ImportedRows);
        Assert.Equal(2, result.InvalidRows);
        Assert.Equal([2, 6], result.Errors.Select(error => error.RowNumber));
        Assert.Equal(ScalematesImportErrorKind.Parsing, result.Errors.Last().Kind);
        Assert.Equal(2, (await fixture.Store.ListAsync()).Count);
        Assert.True(result.HasChanges);

        var retry = await fixture.ImportAsync(Csv(Row("", Link), Row("Copy one"), Row("Copy two"), Row("Third copy")));
        Assert.Equal(ScalematesImportOutcome.Completed, retry.Outcome);
        Assert.Equal(1, retry.ImportedRows);
        Assert.Equal(2, retry.SkippedExistingRows);
        var repeated = await fixture.ImportAsync(Csv(Row("Copy one"), Row("Copy two"), Row("Third copy")));
        Assert.Equal(0, repeated.ImportedRows);
        Assert.Equal(3, repeated.SkippedExistingRows);
        Assert.Equal(3, (await fixture.Store.ListAsync()).Count);
    }

    [Fact]
    public async Task StorageFailure_StopsAtCurrentRow_PreservesEarlierValidationErrorsAndCommits()
    {
        using var fixture = new Fixture();
        fixture.Store.BeforeAdd = (_, call) => call == 2 ? throw new IOException("disk failure") : Task.CompletedTask;
        var source = Csv(Row("", Link), Row("First copy"), Row("Second copy"), Row("Third copy"));
        var result = await fixture.ImportAsync(source);

        Assert.Equal(ScalematesImportOutcome.Failed, result.Outcome);
        Assert.Equal(3, result.TotalRows);
        Assert.Equal(1, result.ImportedRows);
        Assert.Equal(1, result.InvalidRows);
        Assert.Equal([2, 4], result.Errors.Select(error => error.RowNumber));
        Assert.Equal(ScalematesImportErrorKind.Storage, result.Errors.Last().Kind);
        Assert.DoesNotContain("disk failure", result.Errors.Last().Message);
        Assert.IsType<IOException>(result.Failure);
        Assert.Single(await fixture.Store.ListAsync());

        fixture.Store.BeforeAdd = null;
        var retry = await fixture.ImportAsync(source);
        Assert.Equal(2, retry.ImportedRows);
        Assert.Equal(1, retry.SkippedExistingRows);
        Assert.Equal(3, (await fixture.Store.ListAsync()).Count);
        var repeated = await fixture.ImportAsync(source);
        Assert.Equal(0, repeated.ImportedRows);
        Assert.Equal(3, repeated.SkippedExistingRows);
    }

    [Fact]
    public async Task Cancellation_AfterCommit_CountsThatKitAndRetainsErrors_RetryAddsOnlyRemainingCopies()
    {
        using var fixture = new Fixture();
        using var cancellation = new CancellationTokenSource();
        fixture.Store.AfterAdd = (_, call) => { if (call == 2) cancellation.Cancel(); };
        var source = Csv(Row("", Link), Row("First"), Row("Second"), Row("Third"));
        var result = await fixture.ImportAsync(source, cancellation.Token);

        Assert.Equal(ScalematesImportOutcome.Canceled, result.Outcome);
        Assert.Equal(3, result.TotalRows);
        Assert.Equal(2, result.ImportedRows);
        Assert.Equal(1, result.InvalidRows);
        Assert.Equal(ScalematesImportErrorKind.Validation, result.Errors.First().Kind);
        Assert.Equal(ScalematesImportErrorKind.Cancellation, result.Errors.Last().Kind);
        Assert.Equal(5, result.Errors.Last().RowNumber);
        Assert.Equal(2, (await fixture.Store.ListAsync()).Count);
        fixture.Store.AfterAdd = null;
        var retry = await fixture.ImportAsync(source);
        Assert.Equal(1, retry.ImportedRows);
        Assert.Equal(2, retry.SkippedExistingRows);
    }

    [Fact]
    public async Task CancellationAfterLookupCommit_ReportsChangesEvenWithoutACommittedKit()
    {
        using var cancellation = new CancellationTokenSource();
        var interceptor = new CancelAfterSaveInterceptor(cancellation);
        using var fixture = new Fixture(interceptor);
        interceptor.Enabled = true;
        var result = await fixture.ImportAsync(Csv(Row("Kit")), cancellation.Token);

        Assert.Equal(ScalematesImportOutcome.Canceled, result.Outcome);
        Assert.Equal(0, result.ImportedRows);
        Assert.Empty(await fixture.Store.ListAsync());
        // The first lookup was committed before cancellation. Its kit was never saved.
        Assert.Equal(1, result.CreatedLookupRows);
        Assert.True(result.HasChanges);

        interceptor.Enabled = false;
        var retry = await fixture.ImportAsync(Csv(Row("Kit")));
        Assert.Equal(1, retry.ImportedRows);
        Assert.Single(await fixture.Store.ListAsync());
    }

    [Fact]
    public async Task CancellationAfterKitSave_BeforeDetailsRead_RollsBackTheUnconfirmedKit()
    {
        using var cancellation = new CancellationTokenSource();
        var interceptor = new CancelAfterSaveInterceptor(cancellation) { KitsOnly = true };
        using var fixture = new Fixture(interceptor);
        interceptor.Enabled = true;
        var result = await fixture.ImportAsync(Csv(Row("Kit")), cancellation.Token);

        Assert.Equal(ScalematesImportOutcome.Canceled, result.Outcome);
        Assert.Equal(0, result.ImportedRows);
        Assert.Equal(3, result.CreatedLookupRows);
        Assert.Empty(await fixture.Store.ListAsync());
        interceptor.Enabled = false;
        Assert.Equal(1, (await fixture.ImportAsync(Csv(Row("Kit")))).ImportedRows);
    }

    [Fact]
    public async Task Validation_IsReadOnly_ReportsReadyExistingInvalidAndUnlinkedRows()
    {
        using var fixture = new Fixture();
        await fixture.ImportAsync(Csv(Row("Existing")));
        var count = await fixture.LookupCountAsync();
        var source = Csv(Row("Existing"), Row("Extra copy", Link.ToUpperInvariant()),
            Row("New maker", "https://example.com/other", brand: "New Maker"), Row("No link", ""), Row("Invalid", price: "bad"));
        using var stream = Stream(source);
        var result = await fixture.Importer.ValidateAsync(stream);

        Assert.Equal(ScalematesImportOutcome.Completed, result.Outcome);
        Assert.Equal(5, result.TotalRows);
        Assert.Equal(2, result.ReadyRows);
        Assert.Equal(1, result.SkippedExistingRows);
        Assert.Equal(1, result.SkippedMissingLinkRows);
        Assert.Equal(1, result.InvalidRows);
        Assert.Equal(1, result.MissingLinkRows);
        Assert.False(result.HasChanges);
        Assert.Single(await fixture.Store.ListAsync());
        Assert.Equal(count, await fixture.LookupCountAsync());

        // A validation snapshot must not cause duplicates if the catalog changes before import.
        await fixture.ImportAsync(Csv(Row("Existing"), Row("Another copy")));
        var imported = await fixture.ImportAsync(source);
        Assert.Equal(2, imported.SkippedExistingRows);
        Assert.Equal(1, imported.ImportedRows);
    }

    [Fact]
    public async Task MissingLinks_AreSkippedOnRetries_ExplicitOptInPreservesMultipleCopies()
    {
        using var fixture = new Fixture();
        var source = Csv(Row("Without link", ""), Row("Without link", ""));
        foreach (var attempt in Enumerable.Range(0, 2))
        {
            var result = await fixture.ImportAsync(source);
            Assert.Equal(0, result.ImportedRows);
            Assert.Equal(2, result.SkippedMissingLinkRows);
            Assert.Equal(0, result.InvalidRows);
            Assert.All(result.Errors, error => Assert.Equal(ScalematesImportErrorKind.MissingLink, error.Kind));
        }
        var optedIn = await fixture.ImportAsync(source, includeMissing: true);
        Assert.Equal(2, optedIn.ImportedRows);
        Assert.Equal(2, (await fixture.Store.ListAsync()).Count);
        Assert.Equal(2, (await fixture.ImportAsync(source)).SkippedMissingLinkRows);
        Assert.Equal(2, (await fixture.Store.ListAsync()).Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Title,Link\nKit,https://example.com\n")]
    public async Task InvalidHeader_ReturnsAFileErrorWithoutWriting(string source)
    {
        using var fixture = new Fixture();
        var result = await fixture.ImportAsync(source);
        Assert.Equal(ScalematesImportOutcome.Failed, result.Outcome);
        Assert.Equal(0, result.TotalRows);
        Assert.Equal(0, Assert.Single(result.Errors).RowNumber);
        Assert.False(result.HasChanges);
    }

    [Fact]
    public async Task CaseInsensitiveHeaders_AndMultilineNotes_RemainSupported()
    {
        using var fixture = new Fixture();
        var source = Header.ToLowerInvariant() + "\n" + Row("Kit", topic: "First line\nSecond line") + "\n";
        var result = await fixture.ImportAsync(source);
        Assert.Equal(1, result.ImportedRows);
        Assert.Contains("First line\nSecond line", (await fixture.Store.ListAsync()).Single().Notes);
    }

    [Fact]
    public async Task ErrorReport_ContainsPartialCountsRowKindsAndQuotedMessages()
    {
        var result = new ScalematesImportResult(4, 2, 1,
            [new(5, "Invalid \"date\", correct it.\nTry again."), new(6, "Storage stopped", ScalematesImportErrorKind.Storage)])
        { Outcome = ScalematesImportOutcome.Failed, CreatedLookupRows = 3 };
        var bytes = await ScalematesImportErrorReport.CreateAsync("my,stash.csv", false, result);
        using var csv = CsvReader.Create(bytes);
        Assert.True(await csv.ReadAsync());
        Assert.Equal("my,stash.csv", csv.GetString("File"));
        Assert.Equal("2", csv.GetString("Imported"));
        Assert.Equal("Failed", csv.GetString("Outcome"));
        Assert.Equal(result.Errors[0].Message, csv.GetString("Reason"));
        Assert.True(await csv.ReadAsync());
        Assert.Equal("Storage", csv.GetString("Kind"));
        Assert.False(await csv.ReadAsync());
    }

    internal static string Csv(params string[] rows) => Header + "\n" + string.Join("\n", rows) + "\n";
    internal static string Row(string title, string link = Link, string price = "", string brand = "Maker", string topic = "", string scale = "1/72") =>
        string.Join(",", new[] { scale, title, brand, "12", topic, "Full kits", price, "0000-00-00", "", "", "", "", "", link }
            .Select(value => "\"" + value.Replace("\"", "\"\"") + "\""));
    internal static MemoryStream Stream(string source) => new(Encoding.UTF8.GetBytes(source));

    internal sealed class Fixture : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "StashAndBench.Tests", Guid.NewGuid().ToString("N"));
        public ServiceProvider Services { get; }
        public TestFactory Factory { get; }
        public FaultingKitStore Store { get; }
        public IScalematesCsvImporter Importer => Services.GetRequiredService<IScalematesCsvImporter>();
        public Fixture(IInterceptor? interceptor = null)
        {
            Directory.CreateDirectory(_directory);
            var options = new DbContextOptionsBuilder<StashAndBenchDbContext>()
                .UseSqlite($"Data Source={Path.Combine(_directory, "import.db")};Pooling=False");
            if (interceptor is not null) options.AddInterceptors(interceptor);
            Factory = new(options.Options);
            using (var db = Factory.CreateDbContext()) db.Database.EnsureCreated();
            Store = new(new EfModelKitStore(Factory));
            var services = new ServiceCollection();
            services.AddApplication();
            services.AddSingleton<IDbContextFactory<StashAndBenchDbContext>>(Factory);
            services.AddSingleton(typeof(ILookupStore<>), typeof(EfLookupStore<>));
            services.AddSingleton<IScaleMergeStore, EfScaleMergeStore>();
            services.AddSingleton<IModelKitStore>(Store);
            Services = services.BuildServiceProvider();
        }
        public async Task<ScalematesImportResult> ImportAsync(string source, CancellationToken cancellationToken = default, bool includeMissing = false)
        {
            using var stream = Stream(source);
            return await Importer.ImportAsync(stream, KitStatus.Backlog, cancellationToken, options: new(includeMissing));
        }
        public async Task<int> LookupCountAsync()
        {
            using var db = Factory.CreateDbContext();
            return await db.Manufacturers.CountAsync() + await db.Scales.CountAsync() + await db.KitKinds.CountAsync();
        }
        public void Dispose()
        {
            Services.Dispose();
            Directory.Delete(_directory, true);
        }
    }

    internal sealed class TestFactory : IDbContextFactory<StashAndBenchDbContext>
    {
        private readonly DbContextOptions<StashAndBenchDbContext> _options;

        public TestFactory(DbContextOptions<StashAndBenchDbContext> options)
        {
            _options = options;
        }

        public StashAndBenchDbContext CreateDbContext() => new(_options, new TestTimeProvider());
        public Task<StashAndBenchDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }

    internal sealed class FaultingKitStore : IModelKitStore
    {
        private readonly IModelKitStore _inner;

        public FaultingKitStore(IModelKitStore inner)
        {
            _inner = inner;
        }

        public Task<IReadOnlyList<ModelKitListItemDto>> ListItemsAsync(ModelKitListQuery query, CancellationToken cancellationToken = default) => _inner.ListItemsAsync(query, cancellationToken);
        public Task<bool> HasAnyAsync(CancellationToken cancellationToken = default) => _inner.HasAnyAsync(cancellationToken);
        public Task<bool> SetStatusAsync(int id, KitStatus status, KitStatus? requiredStatus, CancellationToken cancellationToken = default) => _inner.SetStatusAsync(id, status, requiredStatus, cancellationToken);
        private int _adds;
        public Func<ModelKit, int, Task>? BeforeAdd { get; set; }
        public Action<ModelKit, int>? AfterAdd { get; set; }
        public Task<IReadOnlyList<ModelKit>> ListAsync(CancellationToken cancellationToken = default) => _inner.ListAsync(cancellationToken);
        public Task<IReadOnlyList<ModelKit>> ListAsync(ModelKitListQuery query, CancellationToken cancellationToken = default) => _inner.ListAsync(query, cancellationToken);
        public Task<ModelKit?> GetByIdAsync(int id, CancellationToken cancellationToken = default) => _inner.GetByIdAsync(id, cancellationToken);
        public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default) => _inner.ExistsAsync(id, cancellationToken);
        public async Task<ModelKit> AddAsync(ModelKit modelKit, CancellationToken cancellationToken = default)
        {
            var call = ++_adds;
            if (BeforeAdd is not null) await BeforeAdd(modelKit, call);
            var saved = await _inner.AddAsync(modelKit, cancellationToken);
            AfterAdd?.Invoke(saved, call);
            return saved;
        }
        public Task<bool> UpdateAsync(ModelKit modelKit, CancellationToken cancellationToken = default) => _inner.UpdateAsync(modelKit, cancellationToken);
        public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default) => _inner.DeleteAsync(id, cancellationToken);
    }

    private sealed class CancelAfterSaveInterceptor : SaveChangesInterceptor
    {
        private readonly CancellationTokenSource _cancellation;

        public CancelAfterSaveInterceptor(CancellationTokenSource cancellation)
        {
            _cancellation = cancellation;
        }

        public bool Enabled { get; set; }
        public bool KitsOnly { get; init; }
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            if (Enabled && (!KitsOnly || eventData.Context!.ChangeTracker.Entries<ModelKit>().Any())) _cancellation.Cancel();
            return ValueTask.FromResult(result);
        }
    }
}
