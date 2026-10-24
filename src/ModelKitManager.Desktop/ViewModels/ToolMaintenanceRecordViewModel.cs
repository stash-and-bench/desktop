using System.Globalization;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Desktop.ViewModels;

public sealed class ToolMaintenanceRecordViewModel
{
    private const string EmptyValue = "-";

    public ToolMaintenanceRecordViewModel(ToolMaintenanceRecordDto record, bool isActive = false)
    {
        IsActive = isActive;
        Id = record.Id;
        ToolId = record.ToolId;
        ToolName = record.ToolName;
        MaintenanceDate = record.MaintenanceDate;
        MaintenanceDateText = FormatDate(record.MaintenanceDate);
        MaintenanceType = record.MaintenanceType.ToDisplayName();
        Description = record.Description;
        PartsReplaced = ToDisplayValue(record.PartsReplaced);
        OriginalCost = FormatOriginalCost(
            record.OriginalCostAmount,
            record.OriginalCostCurrency);
        CostUsd = FormatAmount(record.CostUsd);
        CostEur = FormatAmount(record.CostEur);
        CostLocal = FormatAmount(record.CostLocal);
        LocalCurrencyCode = ToDisplayValue(record.LocalCurrencyCode);
        PerformedBy = ToDisplayValue(record.PerformedBy);
        NextMaintenanceDate = FormatDate(record.NextMaintenanceDate);
        Notes = ToDisplayValue(record.Notes);
    }

    public int Id { get; }

    public bool IsActive { get; }

    public int ToolId { get; }

    public string ToolName { get; }

    public DateOnly MaintenanceDate { get; }

    public string MaintenanceDateText { get; }

    public string MaintenanceType { get; }

    public string Description { get; }

    public string PartsReplaced { get; }

    public string OriginalCost { get; }

    public string CostUsd { get; }

    public string CostEur { get; }

    public string CostLocal { get; }

    public string LocalCurrencyCode { get; }

    public string PerformedBy { get; }

    public string NextMaintenanceDate { get; }

    public string Notes { get; }

    public static string FormatTotalRecordedCost(
        IReadOnlyList<ToolMaintenanceRecordDto> records)
    {
        var totals = new Dictionary<string, decimal>(
            StringComparer.OrdinalIgnoreCase);
        foreach (var record in records)
        {
            var hasConvertedCost = false;
            hasConvertedCost |= AddAmount(totals, "USD", record.CostUsd);
            hasConvertedCost |= AddAmount(totals, "EUR", record.CostEur);

            if (!string.IsNullOrWhiteSpace(record.LocalCurrencyCode))
            {
                var localCurrencyCode =
                    record.LocalCurrencyCode.Trim().ToUpperInvariant();
                var duplicatesBaseCurrency =
                    localCurrencyCode == "USD" && record.CostUsd.HasValue
                    || localCurrencyCode == "EUR" && record.CostEur.HasValue;
                if (!duplicatesBaseCurrency)
                {
                    hasConvertedCost |= AddAmount(
                        totals,
                        localCurrencyCode,
                        record.CostLocal);
                }
            }

            if (!hasConvertedCost && record.OriginalCostCurrency.HasValue)
            {
                AddAmount(
                    totals,
                    record.OriginalCostCurrency.Value.Value,
                    record.OriginalCostAmount);
            }
        }

        return totals.Count == 0
            ? "No recorded maintenance costs."
            : string.Join(
                " | ",
                totals
                    .OrderBy(total => GetCurrencySortOrder(total.Key))
                    .ThenBy(total => total.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(total =>
                        $"{total.Value.ToString("0.00", CultureInfo.CurrentCulture)} "
                        + total.Key.ToUpperInvariant()));
    }

    private static bool AddAmount(
        IDictionary<string, decimal> totals,
        string currencyCode,
        decimal? amount)
    {
        if (!amount.HasValue)
        {
            return false;
        }

        totals.TryGetValue(currencyCode, out var existing);
        totals[currencyCode] = existing + amount.Value;
        return true;
    }

    private static int GetCurrencySortOrder(string currencyCode) =>
        currencyCode.ToUpperInvariant() switch
        {
            "USD" => 0,
            "EUR" => 1,
            _ => 2
        };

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
