using StashAndBench.Application.Persistence;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Enums;
using StashAndBench.Domain.Extensions;
using StashAndBench.Domain.Scales;

namespace StashAndBench.Application.Lookups;

public sealed class KitLookupService
    : IKitLookupService
{
    private readonly ILookupStore<Manufacturer> _manufacturers;
    private readonly ILookupStore<Scale> _scales;
    private readonly ILookupStore<Seller> _sellers;
    private readonly ILookupStore<KitKind> _kitKinds;

    public KitLookupService(
        ILookupStore<Manufacturer> manufacturers,
        ILookupStore<Scale> scales,
        ILookupStore<Seller> sellers,
        ILookupStore<KitKind> kitKinds)
    {
        _manufacturers = manufacturers;
        _scales = scales;
        _sellers = sellers;
        _kitKinds = kitKinds;
    }

    public Task<IReadOnlyList<LookupItemDto>> ListManufacturersAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        return ListLookupAsync(_manufacturers, activeOnly, cancellationToken);
    }

    public async Task<IReadOnlyList<LookupItemDto>> ListScalesAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        var lookups = await _scales.ListAsync(activeOnly, cancellationToken);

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
        return SellerLookupQuery.ListAsync(_sellers, activeOnly, Map, cancellationToken);
    }

    public Task<IReadOnlyList<LookupItemDto>> ListKitKindsAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        return ListLookupAsync(_kitKinds, activeOnly, cancellationToken);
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
