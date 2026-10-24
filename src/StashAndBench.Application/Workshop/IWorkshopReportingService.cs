using StashAndBench.Application.Export;

namespace StashAndBench.Application.Workshop;

public interface IWorkshopReportingService
{
    Task<WorkshopSummaryDto> GetSummaryAsync(
        CancellationToken cancellationToken = default);

    Task<WorkshopExportData> GetExportDataAsync(
        CancellationToken cancellationToken = default);
}
