using System.Globalization;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.ViewModels;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Tests.Workshop;

public sealed class MaintenanceDisplayViewModelTests
{
    [Fact]
    public void TotalRecordedCost_GroupsCurrenciesWithoutDoubleCountingLocalBaseCurrency()
    {
        var records = new[]
        {
            CreateRecord(
                originalCostAmount: 10,
                originalCostCurrency: CurrencyCode.Usd,
                costUsd: 10,
                costEur: 9,
                costLocal: 400,
                localCurrencyCode: "UAH"),
            CreateRecord(
                originalCostAmount: 5,
                originalCostCurrency: CurrencyCode.Usd),
            CreateRecord(
                costUsd: 2,
                costLocal: 2,
                localCurrencyCode: "USD")
        };

        var actual = ToolMaintenanceRecordViewModel.FormatTotalRecordedCost(records);

        Assert.Equal(
            $"{FormatAmount(17)} USD | {FormatAmount(9)} EUR | "
                + $"{FormatAmount(400)} UAH",
            actual);
    }

    [Theory]
    [InlineData(-2, "2 days overdue")]
    [InlineData(-1, "1 day overdue")]
    [InlineData(0, "Due today")]
    [InlineData(1, "1 day remaining")]
    [InlineData(2, "2 days remaining")]
    public void DueItem_FormatsTiming(int daysUntilDue, string expected)
    {
        var item = new MaintenanceDueItemViewModel(
            new MaintenanceDueItemDto(
                1,
                "Airbrush",
                "Airbrushes",
                ToolStatus.InUse,
                new DateOnly(2026, 7, 1),
                MaintenanceType.Cleaning,
                new DateOnly(2026, 7, 29).AddDays(daysUntilDue),
                ToolMaintenanceState.Upcoming,
                daysUntilDue));

        Assert.Equal(expected, item.Timing);
    }

    private static ToolMaintenanceRecordDto CreateRecord(
        decimal? originalCostAmount = null,
        CurrencyCode? originalCostCurrency = null,
        decimal? costUsd = null,
        decimal? costEur = null,
        decimal? costLocal = null,
        string? localCurrencyCode = null)
    {
        return new ToolMaintenanceRecordDto(
            1,
            1,
            "Airbrush",
            new DateOnly(2026, 7, 1),
            MaintenanceType.Cleaning,
            "Cleaned",
            null,
            originalCostAmount,
            originalCostCurrency,
            costUsd,
            costEur,
            costLocal,
            localCurrencyCode,
            null,
            null,
            null,
            null,
            default,
            default);
    }

    private static string FormatAmount(decimal amount) =>
        amount.ToString("0.00", CultureInfo.CurrentCulture);
}
