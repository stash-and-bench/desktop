using StashAndBench.Domain.Enums;

namespace StashAndBench.Application.Workshop;

public sealed record MaintenanceDueItemDto(
    int ToolId,
    string ToolName,
    string Category,
    ToolStatus ToolStatus,
    DateOnly LastMaintenanceDate,
    MaintenanceType LastMaintenanceType,
    DateOnly NextMaintenanceDate,
    ToolMaintenanceState MaintenanceState,
    int DaysUntilDue);
