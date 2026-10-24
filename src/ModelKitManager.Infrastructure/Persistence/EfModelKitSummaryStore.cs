using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class EfModelKitSummaryStore
    : IModelKitSummaryStore
{
    private readonly IDbContextFactory<ModelKitManagerDbContext> _dbContextFactory;

    public EfModelKitSummaryStore(IDbContextFactory<ModelKitManagerDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    public async IAsyncEnumerable<ModelKitSummaryInput> ReadAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await using var context = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var query = context.ModelKits.AsNoTracking()
            .Where(kit => kit.Status != KitStatus.Trashed)
            .Select(kit => new ModelKitSummaryInput(
                kit.Status, kit.ScaleId, kit.Scale == null ? null : kit.Scale.Name,
                kit.KitKindId, kit.KitKind == null ? null : kit.KitKind.Name,
                kit.OriginalCostAmount, kit.OriginalCostCurrency,
                kit.CostUsd, kit.CostEur, kit.CostLocal, kit.LocalCurrencyCode));
        await foreach (var input in query.AsAsyncEnumerable().WithCancellation(cancellationToken))
            yield return input;
    }
}
