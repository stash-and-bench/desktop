using StashAndBench.Domain.Enums;

namespace StashAndBench.Application.Workshop;

public sealed class MaintenanceDueQuery
{
    public ToolMaintenanceState? MaintenanceState { get; init; }

    public int? CategoryId { get; init; }

    public MaintenanceType? MaintenanceType { get; init; }
}
