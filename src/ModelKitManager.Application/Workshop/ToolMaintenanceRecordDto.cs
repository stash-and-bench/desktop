using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Application.Workshop;

public sealed record ToolMaintenanceRecordDto(
    int Id,
    int ToolId,
    string ToolName,
    DateOnly MaintenanceDate,
    MaintenanceType MaintenanceType,
    string Description,
    string? PartsReplaced,
    decimal? OriginalCostAmount,
    CurrencyCode? OriginalCostCurrency,
    decimal? CostUsd,
    decimal? CostEur,
    decimal? CostLocal,
    string? LocalCurrencyCode,
    DateTimeOffset? ExchangeRateUpdatedAt,
    string? PerformedBy,
    DateOnly? NextMaintenanceDate,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
