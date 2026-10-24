using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Export;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Tests;

internal sealed class FakeLookupStore<TLookup> : ILookupStore<TLookup>
    where TLookup : LookupEntity
{
    public FakeLookupStore(IEnumerable<TLookup>? values = null)
    {
        Values = values?.ToList() ?? [];
    }

    public List<TLookup> Values { get; }

    public Task<IReadOnlyList<TLookup>> ListAsync(
        bool activeOnly = false,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<TLookup> values = Values
            .Where(value => !activeOnly || value.IsActive)
            .ToArray();
        return Task.FromResult(values);
    }

    public Task<TLookup?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Values.FirstOrDefault(value => value.Id == id));
    }

    public Task<bool> NameExistsAsync(
        string name,
        int? excludingId = null,
        CancellationToken cancellationToken = default)
    {
        var exists = Values.Any(
            value => value.Id != excludingId
                && string.Equals(value.Name, name, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(exists);
    }

    public Task<TLookup> AddAsync(TLookup lookup, CancellationToken cancellationToken = default)
    {
        Values.Add(lookup);
        return Task.FromResult(lookup);
    }

    public Task<bool> UpdateAsync(TLookup lookup, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }

    public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }
}

internal sealed class FakeModelKitStore : IModelKitStore
{
    public FakeModelKitStore(IEnumerable<ModelKit>? values = null)
    {
        Values = values?.ToList() ?? [];
    }

    public List<ModelKit> Values { get; }

    public Task<IReadOnlyList<ModelKitListItemDto>> ListItemsAsync(ModelKitListQuery query, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ModelKitListItemDto>>(Values.Select(kit => new ModelKitListItemDto
        {
            Id = kit.Id, Name = kit.Name, Manufacturer = kit.Manufacturer?.Name,
            Scale = kit.Scale?.Name, KitKind = kit.KitKind?.Name,
            Status = kit.Status, Seller = kit.Seller?.Name, BoughtDate = kit.BoughtDate,
            OriginalCostAmount = kit.OriginalCostAmount, UpdatedAt = kit.UpdatedAt
        }).ToArray());

    public Task<bool> HasAnyAsync(CancellationToken cancellationToken = default) => Task.FromResult(Values.Count > 0);

    public Task<bool> SetStatusAsync(int id, KitStatus status, KitStatus? requiredStatus, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<IReadOnlyList<ModelKit>> ListAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<ModelKit>>(Values.ToArray());
    }

    public Task<IReadOnlyList<ModelKit>> ListAsync(
        ModelKitListQuery query,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<ModelKit>>(Values.ToArray());
    }

    public Task<ModelKit?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Values.FirstOrDefault(value => value.Id == id));
    }

    public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Values.Any(value => value.Id == id));
    }

    public Task<ModelKit> AddAsync(ModelKit modelKit, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }

    public Task<bool> UpdateAsync(ModelKit modelKit, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }

    public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }
}

internal sealed class MutableKitLookupService : IKitLookupService
{
    public IReadOnlyList<LookupItemDto> Manufacturers { get; set; } = [];

    public IReadOnlyList<LookupItemDto> Scales { get; set; } = [];

    public IReadOnlyList<LookupItemDto> Sellers { get; set; } = [];

    public IReadOnlyList<LookupItemDto> KitKinds { get; set; } = [];

    public Task<IReadOnlyList<LookupItemDto>> ListManufacturersAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Manufacturers);
    }

    public Task<IReadOnlyList<LookupItemDto>> ListScalesAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Scales);
    }

    public Task<IReadOnlyList<LookupItemDto>> ListSellersAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Sellers);
    }

    public Task<IReadOnlyList<LookupItemDto>> ListKitKindsAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(KitKinds);
    }

    public IReadOnlyList<KitStatusLookupItemDto> ListKitStatuses()
    {
        return Enum.GetValues<KitStatus>()
            .Select(status => new KitStatusLookupItemDto(status, status.ToString()))
            .ToArray();
    }
}

internal sealed class StubModelKitService : IModelKitService
{
    public Task<bool> HasAnyAsync(CancellationToken cancellationToken = default) => Task.FromResult(ListResult.Count > 0);

    public Task<bool> RestoreAsync(int id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public ModelKitDetailsDto? Details { get; set; }

    public IReadOnlyList<ModelKitListItemDto> ListResult { get; set; } = [];

    public Task<IReadOnlyList<ModelKitListItemDto>> ListAsync(
        ModelKitListQuery? query = null,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(ListResult);
    }

    public Task<ModelKitDetailsDto?> GetDetailsAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Details);
    }

    public Task<SaveModelKitResult> CreateAsync(
        ModelKitSaveDto modelKit,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }

    public Task<SaveModelKitResult> UpdateAsync(
        int id,
        ModelKitSaveDto modelKit,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }

    public Task<DeleteModelKitResult> DeleteAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        throw new NotSupportedException();
    }
}

internal sealed class StubWorkshopReportingService : IWorkshopReportingService
{
    public WorkshopSummaryDto Summary { get; set; } = new();

    public WorkshopExportData ExportData { get; set; } = new();

    public Task<WorkshopSummaryDto> GetSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Summary);
    }

    public Task<WorkshopExportData> GetExportDataAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(ExportData);
    }
}

internal sealed class StubDialogService : IUserDialogService
{
    public Task<UnsavedChangesChoice> UnsavedChangesAsync(string action) =>
        Task.FromResult(UnsavedChangesChoice.Discard);

    public Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmText,
        string cancelText = "Cancel")
    {
        return Task.FromResult(false);
    }

    public Task ShowErrorAsync(string title, string message)
    {
        throw new Xunit.Sdk.XunitException($"Unexpected dialog: {title}: {message}");
    }
}

internal sealed class StubCurrencyConversionService : ICurrencyConversionService
{
    public Task<CurrencyConversionResult> ConvertAsync(
        decimal amount,
        string sourceCurrencyCode,
        CancellationToken cancellationToken)
    {
        return Task.FromResult(new CurrencyConversionResult());
    }
}

internal sealed class StubLocalCurrencySettingsService : ILocalCurrencySettingsService
{
    public IReadOnlyList<LocalCurrencyOption> AvailableCurrencies { get; } =
        [new("UAH", "Ukrainian hryvnia")];

    public string CurrentCurrencyCode => "UAH";

    public event EventHandler<LocalCurrencyChangedEventArgs>? LocalCurrencyChanged;

    public ModelKitManager.Desktop.Configuration.SettingsPersistenceResult ApplyLocalCurrency(string currencyCode)
    {
        LocalCurrencyChanged?.Invoke(
            this,
            new LocalCurrencyChangedEventArgs(CurrentCurrencyCode, currencyCode));
        return ModelKitManager.Desktop.Configuration.SettingsPersistenceResult.Saved;
    }
}

internal sealed class StubExternalLinkService : IExternalLinkService
{
    public Task<bool> OpenAsync(string url)
    {
        return Task.FromResult(false);
    }
}
