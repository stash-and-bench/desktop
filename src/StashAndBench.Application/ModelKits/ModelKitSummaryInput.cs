using StashAndBench.Domain.Enums;
using StashAndBench.Domain.ValueObjects;

namespace StashAndBench.Application.ModelKits;

/// <summary>Only the scalar inputs needed for collection counts and exact decimal totals.</summary>
public readonly record struct ModelKitSummaryInput(
    KitStatus Status,
    int? ScaleId,
    string? ScaleName,
    int? KitKindId,
    string? KitKindName,
    decimal? OriginalCostAmount,
    CurrencyCode? OriginalCostCurrency,
    decimal? CostUsd,
    decimal? CostEur,
    decimal? CostLocal,
    string? LocalCurrencyCode);
