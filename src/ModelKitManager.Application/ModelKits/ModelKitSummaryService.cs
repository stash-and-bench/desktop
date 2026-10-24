using ModelKitManager.Application.Persistence;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.Scales;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Application.ModelKits;

public sealed class ModelKitSummaryService : IModelKitSummaryService
{
    private readonly IModelKitSummaryStore _store;

    public ModelKitSummaryService(IModelKitSummaryStore store)
    {
        _store = store;
    }

    public async Task<ModelKitSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var total = 0;
        var withCost = 0;
        var usdCount = 0;
        var eurCount = 0;
        decimal? usd = null, eur = null;
        var statuses = new Dictionary<KitStatus, int>();
        var scales = new Dictionary<(int? Id, string? Name), int>();
        var kinds = new Dictionary<(int? Id, string? Name), int>();
        var original = new Dictionary<string, (decimal Amount, int Count)>();
        var local = new Dictionary<string, (decimal Amount, int Count)>();

        // SQLite stores these decimals as TEXT. Sum decoded decimals in C# without
        // floating-point casts, retaining only aggregates rather than a row collection.
        await foreach (var kit in _store.ReadAsync(cancellationToken).WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            total++;
            statuses[kit.Status] = statuses.GetValueOrDefault(kit.Status) + 1;
            var scale = (kit.ScaleId, kit.ScaleName);
            scales[scale] = scales.GetValueOrDefault(scale) + 1;
            var kind = (kit.KitKindId, kit.KitKindName);
            kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
            if (kit.OriginalCostAmount.HasValue || kit.CostUsd.HasValue
                || kit.CostEur.HasValue || kit.CostLocal.HasValue)
            {
                withCost++;
            }
            if (kit.CostUsd is { } usdValue)
            {
                usd = (usd ?? 0m) + usdValue;
                usdCount++;
            }
            if (kit.CostEur is { } eurValue)
            {
                eur = (eur ?? 0m) + eurValue;
                eurCount++;
            }
            AddCost(original, kit.OriginalCostAmount, kit.OriginalCostCurrency?.Value);
            AddCost(local, kit.CostLocal, kit.LocalCurrencyCode);
        }
        cancellationToken.ThrowIfCancellationRequested();

        return new ModelKitSummaryDto
        {
            TotalKits = total,
            KitsWithRecordedCost = withCost,
            TotalUsd = usd,
            TotalEur = eur,
            UsdValuedKits = usdCount,
            EurValuedKits = eurCount,
            Statuses = statuses.OrderBy(pair => pair.Key)
                .Select(pair => new ModelKitStatusCount(pair.Key, pair.Value)).ToArray(),
            Scales = scales.OrderBy(pair => pair.Key.Name, ModelScaleComparer.Instance)
                .ThenBy(pair => pair.Key.Id)
                .Select(pair => new ModelKitLookupCount(pair.Key.Id, pair.Key.Name, pair.Value)).ToArray(),
            KitKinds = kinds.OrderByDescending(pair => pair.Value)
                .ThenBy(pair => pair.Key.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(pair => pair.Key.Id)
                .Select(pair => new ModelKitLookupCount(pair.Key.Id, pair.Key.Name, pair.Value)).ToArray(),
            OriginalCosts = CostTotals(original),
            LocalCosts = CostTotals(local)
        };
    }

    private static void AddCost(Dictionary<string, (decimal Amount, int Count)> totals, decimal? amount, string? savedCode)
    {
        if (amount is not { } value) return;
        var code = CurrencyCode.TryCreate(savedCode, out var currency) ? currency.Value : "Currency unspecified";
        var previous = totals.GetValueOrDefault(code);
        totals[code] = (previous.Amount + value, previous.Count + 1);
    }

    private static ModelKitCostTotal[] CostTotals(Dictionary<string, (decimal Amount, int Count)> totals) =>
        totals.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new ModelKitCostTotal(pair.Key, pair.Value.Amount, pair.Value.Count)).ToArray();
}
