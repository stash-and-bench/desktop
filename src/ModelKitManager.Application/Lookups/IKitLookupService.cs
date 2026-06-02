namespace ModelKitManager.Application.Lookups;

public interface IKitLookupService
{
    Task<IReadOnlyList<LookupItemDto>> ListManufacturersAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LookupItemDto>> ListScalesAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LookupItemDto>> ListSellersAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LookupItemDto>> ListKitKindsAsync(
        bool activeOnly = true,
        CancellationToken cancellationToken = default);

    IReadOnlyList<KitStatusLookupItemDto> ListKitStatuses();
}
