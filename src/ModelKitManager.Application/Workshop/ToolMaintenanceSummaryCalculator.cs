namespace ModelKitManager.Application.Workshop;

public static class ToolMaintenanceSummaryCalculator
{
    public static ToolMaintenanceState Calculate(
        bool isTrackingEnabled,
        DateOnly? nextMaintenanceDate,
        DateOnly today)
    {
        if (!isTrackingEnabled)
        {
            return ToolMaintenanceState.NotTracked;
        }

        if (!nextMaintenanceDate.HasValue)
        {
            return ToolMaintenanceState.NoSchedule;
        }

        return nextMaintenanceDate.Value.CompareTo(today) switch
        {
            < 0 => ToolMaintenanceState.Overdue,
            0 => ToolMaintenanceState.DueToday,
            _ => ToolMaintenanceState.Scheduled
        };
    }
}
