using System.Globalization;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Desktop.ViewModels;

public sealed class MaintenanceDueItemViewModel
{
    public MaintenanceDueItemViewModel(MaintenanceDueItemDto item)
    {
        ToolId = item.ToolId;
        ToolName = item.ToolName;
        Category = item.Category;
        ToolStatus = item.ToolStatus.ToDisplayName();
        LastMaintenanceDate = item.LastMaintenanceDate.ToString(
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture);
        LastMaintenanceType = item.LastMaintenanceType.ToDisplayName();
        NextMaintenanceDate = item.NextMaintenanceDate.ToString(
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture);
        MaintenanceStateValue = item.MaintenanceState;
        MaintenanceState = item.MaintenanceState.ToDisplayName();
        DaysUntilDue = item.DaysUntilDue;
        Timing = item.DaysUntilDue switch
        {
            < -1 => $"{Math.Abs(item.DaysUntilDue)} days overdue",
            -1 => "1 day overdue",
            0 => "Due today",
            1 => "1 day remaining",
            _ => $"{item.DaysUntilDue} days remaining"
        };
    }

    public int ToolId { get; }

    public string ToolName { get; }

    public string Category { get; }

    public string ToolStatus { get; }

    public string LastMaintenanceDate { get; }

    public string LastMaintenanceType { get; }

    public string NextMaintenanceDate { get; }

    public ToolMaintenanceState MaintenanceStateValue { get; }

    public string MaintenanceState { get; }

    public int DaysUntilDue { get; }

    public string Timing { get; }
}

public sealed record MaintenanceStateOption(
    string DisplayName,
    ToolMaintenanceState MaintenanceState);

public sealed record MaintenanceTypeOption(
    string DisplayName,
    MaintenanceType MaintenanceType);
