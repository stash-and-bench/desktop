namespace ModelKitManager.Desktop.ViewModels;

public static class WorkshopRelationshipDeletionMessages
{
    public static string ForTool(string toolName, int relatedConsumableCount)
    {
        var warning = relatedConsumableCount > 0
            ? $" It is linked to {relatedConsumableCount} "
                + $"{(relatedConsumableCount == 1 ? "consumable" : "consumables")}; "
                + "those relationship rows will be removed, but the consumables "
                + "will be kept."
            : string.Empty;

        return $"Delete \"{toolName}\" and its maintenance history?"
            + warning
            + " This cannot be undone.";
    }

    public static string ForConsumable(
        string consumableName,
        int relatedToolCount)
    {
        var warning = relatedToolCount > 0
            ? $" It is linked to {relatedToolCount} "
                + $"{(relatedToolCount == 1 ? "tool" : "tools")}; "
                + "those relationship rows will be removed, but the tools "
                + "will be kept."
            : string.Empty;

        return $"Delete \"{consumableName}\"?"
            + warning
            + " This cannot be undone.";
    }
}
