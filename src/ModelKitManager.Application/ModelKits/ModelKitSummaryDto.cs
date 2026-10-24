using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.ModelKits;

/// <summary>The whole catalog outside trash, independent of catalog filters.</summary>
public sealed record ModelKitSummaryDto
{
    public int TotalKits { get; init; }
    public int KitsWithRecordedCost { get; init; }
    public decimal? TotalUsd { get; init; }
    public decimal? TotalEur { get; init; }
    public int UsdValuedKits { get; init; }
    public int EurValuedKits { get; init; }
    public IReadOnlyList<ModelKitStatusCount> Statuses { get; init; } = [];
    public IReadOnlyList<ModelKitLookupCount> Scales { get; init; } = [];
    public IReadOnlyList<ModelKitLookupCount> KitKinds { get; init; } = [];
    public IReadOnlyList<ModelKitCostTotal> OriginalCosts { get; init; } = [];
    public IReadOnlyList<ModelKitCostTotal> LocalCosts { get; init; } = [];
}

public sealed record ModelKitStatusCount(KitStatus Status, int Count);
public sealed record ModelKitLookupCount(int? Id, string? Name, int Count);
public sealed record ModelKitCostTotal(string CurrencyCode, decimal Amount, int KitCount);
