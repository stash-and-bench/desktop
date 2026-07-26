using ModelKitManager.Application.Persistence;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.Extensions;
using ModelKitManager.Domain.Scales;

namespace ModelKitManager.Application.Lookups;

public sealed class KitLookupService(
    ILookupStore<Manufacturer> manufacturers,
    ILookupStore<Scale> scales,
    ILookupStore<Seller> sellers,
    ILookupStore<KitKind> kitKinds)
    : IKitLookupService
{
    public Task<IReadOnlyList<LookupItemDto>> ListManufacturersAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        return ListLookupAsync(manufacturers, activeOnly, cancellationToken);
    }

    public async Task<IReadOnlyList<LookupItemDto>> ListScalesAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        var lookups = await scales.ListAsync(activeOnly, cancellationToken);

        return lookups
            .OrderBy(lookup => lookup.Name, ModelScaleComparer.Instance)
            .ThenBy(lookup => lookup.Id)
            .Select(Map)
            .ToArray();
    }

    public Task<IReadOnlyList<LookupItemDto>> ListSellersAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        return ListLookupAsync(sellers, activeOnly, cancellationToken);
    }

    public Task<IReadOnlyList<LookupItemDto>> ListKitKindsAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        return ListLookupAsync(kitKinds, activeOnly, cancellationToken);
    }

    public IReadOnlyList<KitStatusLookupItemDto> ListKitStatuses()
    {
        return Enum.GetValues<KitStatus>()
            .OrderBy(status => status == KitStatus.Owned ? 0 : 1)
            .ThenBy(status => status)
            .Select(status => new KitStatusLookupItemDto(status, status.ToDisplayName()))
            .ToArray();
    }

    private static async Task<IReadOnlyList<LookupItemDto>> ListLookupAsync<TLookup>(
        ILookupStore<TLookup> store,
        bool activeOnly,
        CancellationToken cancellationToken)
        where TLookup : LookupEntity
    {
        var lookups = await store.ListAsync(activeOnly, cancellationToken);

        return lookups
            .Select(Map)
            .ToArray();
    }

    private static LookupItemDto Map(LookupEntity lookup)
    {
        return new LookupItemDto(lookup.Id, lookup.Name, lookup.IsActive);
    }
}
