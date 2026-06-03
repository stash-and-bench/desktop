using ModelKitManager.Application.ModelKits;
using ModelKitManager.Domain.Entities;

namespace ModelKitManager.Application.Persistence;

public interface IModelKitStore
{
    Task<IReadOnlyList<ModelKit>> ListAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ModelKit>> ListAsync(
        ModelKitListQuery query,
        CancellationToken cancellationToken = default);

    Task<ModelKit?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default);

    Task<ModelKit> AddAsync(ModelKit modelKit, CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(ModelKit modelKit, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}
