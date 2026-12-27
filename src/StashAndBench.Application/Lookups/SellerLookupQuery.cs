using StashAndBench.Application.Persistence;
using StashAndBench.Domain.Entities;

namespace StashAndBench.Application.Lookups;

internal static class SellerLookupQuery
{
    public static async Task<IReadOnlyList<TResult>> ListAsync<TResult>(
        ILookupStore<Seller> store,
        bool activeOnly,
        Func<Seller, TResult> map,
        CancellationToken cancellationToken)
    {
        var sellers = await store.ListAsync(activeOnly, cancellationToken);

        return sellers
            .OrderByDescending(seller => seller.IsActive)
            .ThenBy(seller => seller.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(seller => seller.Name, StringComparer.Ordinal)
            .ThenBy(seller => seller.Id)
            .Select(map)
            .ToArray();
    }
}
