namespace ModelKitManager.Application.ModelKits;

public interface IModelKitSummaryService
{
    Task<ModelKitSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);
}
