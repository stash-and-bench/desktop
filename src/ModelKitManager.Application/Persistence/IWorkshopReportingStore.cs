using ModelKitManager.Application.Export;
using ModelKitManager.Application.Workshop;

namespace ModelKitManager.Application.Persistence;

public interface IWorkshopReportingStore
{
    Task<WorkshopSummarySnapshot> GetSummarySnapshotAsync(
        CancellationToken cancellationToken = default);

    Task<WorkshopExportData> GetExportDataAsync(
        CancellationToken cancellationToken = default);
}
