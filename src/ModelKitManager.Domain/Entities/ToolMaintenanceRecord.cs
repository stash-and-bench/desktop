using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Domain.Entities;

public sealed class ToolMaintenanceRecord
{
    public int Id { get; set; }

    public int ToolId { get; set; }

    public Tool? Tool { get; set; }

    public DateOnly MaintenanceDate { get; set; }

    public MaintenanceType MaintenanceType { get; set; }

    public string Description { get; set; } = string.Empty;

    public string? PartsReplaced { get; set; }

    public decimal? OriginalCostAmount { get; set; }

    public CurrencyCode? OriginalCostCurrency { get; set; }

    public decimal? CostUsd { get; set; }

    public decimal? CostEur { get; set; }

    public decimal? CostLocal { get; set; }

    public string? LocalCurrencyCode { get; set; }

    public DateTimeOffset? ExchangeRateUpdatedAt { get; set; }

    public string? PerformedBy { get; set; }

    public DateOnly? NextMaintenanceDate { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
