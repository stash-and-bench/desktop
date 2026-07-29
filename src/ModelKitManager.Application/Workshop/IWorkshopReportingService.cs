using ModelKitManager.Application.Export;

namespace ModelKitManager.Application.Workshop;

public interface IWorkshopReportingService
{
    Task<WorkshopSummaryDto> GetSummaryAsync(
        CancellationToken cancellationToken = default);

    Task<WorkshopExportData> GetExportDataAsync(
        CancellationToken cancellationToken = default);
}
