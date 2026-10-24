using StashAndBench.Application.Export;
using StashAndBench.Application.Workshop;

namespace StashAndBench.Application.Persistence;

public interface IWorkshopReportingStore
{
    Task<WorkshopSummarySnapshot> GetSummarySnapshotAsync(
        CancellationToken cancellationToken = default);

    Task<WorkshopExportData> GetExportDataAsync(
        CancellationToken cancellationToken = default);
}
