using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.Workshop;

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
