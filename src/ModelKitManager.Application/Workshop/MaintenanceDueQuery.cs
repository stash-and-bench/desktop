using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.Workshop;

public sealed class MaintenanceDueQuery
{
    public ToolMaintenanceState? MaintenanceState { get; init; }

    public int? CategoryId { get; init; }

    public MaintenanceType? MaintenanceType { get; init; }
}
