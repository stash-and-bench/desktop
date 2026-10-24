using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Desktop.ViewModels;

public sealed class ToolDetailsSummaryViewModel : ObservableObject
{
    private const string EmptyValue = "-";
    private readonly CurrencyOptions _currencyOptions;

    public ToolDetailsSummaryViewModel(ToolDetailsDto tool, CurrencyOptions currencyOptions)
    {
        _currencyOptions = currencyOptions;
        CurrencyOptionsValidator.ValidateAndNormalize(currencyOptions);

        Id = tool.Id;
        Name = tool.Name;
        Category = tool.Category;
        Manufacturer = ToDisplayValue(tool.Manufacturer);
        ProductCode = ToDisplayValue(tool.ProductCode);
        Description = ToDisplayValue(tool.Description);
        Quantity = tool.Quantity.ToString(CultureInfo.CurrentCulture);
        Status = tool.Status.ToDisplayName();
        NeedsStatusAttention = tool.Status is ToolStatus.Broken or ToolStatus.UnderMaintenance;
        Condition = tool.Condition.ToDisplayName();
        StorageLocation = ToDisplayValue(tool.StorageLocation);
        Favorite = tool.IsFavorite ? "Yes" : "No";
        Notes = tool.Notes;
        PurchaseDate = FormatDate(tool.PurchaseDate);
        Seller = ToDisplayValue(tool.Seller);
        OriginalCost = FormatOriginalCost(
            tool.OriginalCostAmount,
            tool.OriginalCostCurrency);
        CostUsd = FormatAmount(tool.CostUsd);
        CostEur = FormatAmount(tool.CostEur);
        CostLocal = FormatAmount(tool.CostLocal);
        LocalCurrencyLabel = string.IsNullOrWhiteSpace(tool.LocalCurrencyCode)
            ? "Currency unspecified" : tool.LocalCurrencyCode;
        ExchangeRateUpdatedAt = tool.ExchangeRateUpdatedAt?.ToString(
            "yyyy-MM-dd",
            CultureInfo.CurrentCulture) ?? EmptyValue;
        ProductUrl = tool.ProductUrl;
        HasProductUrl = !string.IsNullOrWhiteSpace(tool.ProductUrl);
        SerialNumber = ToDisplayValue(tool.SerialNumber);
        WarrantyExpirationDate = FormatDate(tool.WarrantyExpirationDate);
        WarrantyState = tool.WarrantyState.ToDisplayName();
        IsMaintenanceTrackingEnabled = tool.IsMaintenanceTrackingEnabled;
        MaintenanceTracking = tool.IsMaintenanceTrackingEnabled ? "Enabled" : "Disabled";
        LastMaintenanceDate = FormatDate(tool.LastMaintenanceDate);
        LastMaintenanceType = tool.LastMaintenanceType?.ToDisplayName() ?? EmptyValue;
        NextMaintenanceDate = tool.MaintenanceState switch
        {
            ToolMaintenanceState.NotTracked => "Tracking Disabled",
            ToolMaintenanceState.NoSchedule => "No Schedule",
            _ => FormatDate(tool.NextMaintenanceDate)
        };
        MaintenanceState = tool.MaintenanceState.ToDisplayName();
        MaintenanceExplanation = tool.MaintenanceState switch
        {
            ToolMaintenanceState.NotTracked =>
                "Enable Track maintenance in Edit tool to include this tool in Maintenance Due. History is kept while tracking is disabled.",
            ToolMaintenanceState.NoSchedule =>
                "Tracking is enabled, but there is no next date on the active record. Add or edit maintenance to set a next date.",
            _ => "The active record supplies the next due date."
        };
        NeedsMaintenanceAttention = tool.MaintenanceState is
            ToolMaintenanceState.Overdue or ToolMaintenanceState.DueToday;
        UpdatedAt = tool.UpdatedAt.ToString("g", CultureInfo.CurrentCulture);
    }

    public int Id { get; }

    public string Name { get; }

    public string Category { get; }

    public string Manufacturer { get; }

    public string ProductCode { get; }

    public string Description { get; }

    public string Quantity { get; }

    public string Status { get; }

    public bool NeedsStatusAttention { get; }

    public string Condition { get; }

    public string StorageLocation { get; }

    public string Favorite { get; }

    public string? Notes { get; }

    public string PurchaseDate { get; }

    public string Seller { get; }

    public string OriginalCost { get; }

    public string CostUsd { get; }

    public string CostEur { get; }

    public string CostLocal { get; }

    public string LocalCurrencyLabel { get; }

    public string ExchangeRateUpdatedAt { get; }

    public string? ProductUrl { get; }

    public bool HasProductUrl { get; }

    public string SerialNumber { get; }

    public string WarrantyExpirationDate { get; }

    public string WarrantyState { get; }

    public bool IsMaintenanceTrackingEnabled { get; }

    public string MaintenanceTracking { get; }

    public string LastMaintenanceDate { get; }

    public string LastMaintenanceType { get; }

    public string NextMaintenanceDate { get; }

    public string MaintenanceState { get; }

    public string MaintenanceExplanation { get; }

    public bool NeedsMaintenanceAttention { get; }

    public string UpdatedAt { get; }

    public void NotifyLocalCurrencyChanged()
    {
        OnPropertyChanged(nameof(LocalCurrencyLabel));
    }

    private static string ToDisplayValue(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyValue : value;

    private static string FormatDate(DateOnly? date) =>
        date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? EmptyValue;

    private static string FormatOriginalCost(decimal? amount, CurrencyCode? currency)
    {
        if (!amount.HasValue)
        {
            return EmptyValue;
        }

        var formatted = FormatAmount(amount);
        return currency.HasValue ? $"{formatted} {currency.Value}" : formatted;
    }

    private static string FormatAmount(decimal? amount) =>
        amount?.ToString("0.00", CultureInfo.CurrentCulture) ?? EmptyValue;
}
