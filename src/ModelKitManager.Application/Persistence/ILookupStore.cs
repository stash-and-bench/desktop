using ModelKitManager.Domain.Entities;

namespace ModelKitManager.Application.Persistence;

public interface ILookupStore<TLookup>
    where TLookup : LookupEntity
{
    Task<IReadOnlyList<TLookup>> ListAsync(
        bool activeOnly = false,
        CancellationToken cancellationToken = default);

    Task<TLookup?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<bool> NameExistsAsync(
        string name,
        int? excludingId = null,
        CancellationToken cancellationToken = default);

    Task<TLookup> AddAsync(TLookup lookup, CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(TLookup lookup, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}
