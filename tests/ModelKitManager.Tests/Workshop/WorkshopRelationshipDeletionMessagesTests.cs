using ModelKitManager.Desktop.ViewModels;

namespace ModelKitManager.Tests.Workshop;

public sealed class WorkshopRelationshipDeletionMessagesTests
{
    [Fact]
    public void ToolWarning_ReportsDistinctAffectedConsumablesAndPreservation()
    {
        var message = WorkshopRelationshipDeletionMessages.ForTool(
            "Airbrush",
            2);

        Assert.Contains("2 consumables", message, StringComparison.Ordinal);
        Assert.Contains(
            "relationship rows will be removed",
            message,
            StringComparison.Ordinal);
        Assert.Contains(
            "consumables will be kept",
            message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void ConsumableWarning_ReportsAffectedToolAndPreservation()
    {
        var message = WorkshopRelationshipDeletionMessages.ForConsumable(
            "Filter",
            1);

        Assert.Contains("1 tool", message, StringComparison.Ordinal);
        Assert.Contains(
            "relationship rows will be removed",
            message,
            StringComparison.Ordinal);
        Assert.Contains(
            "tools will be kept",
            message,
            StringComparison.Ordinal);
    }
}
