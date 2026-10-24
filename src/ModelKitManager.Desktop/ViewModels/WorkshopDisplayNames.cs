using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Desktop.ViewModels;

internal static class WorkshopDisplayNames
{
    public static string ToDisplayName(this ToolStatus value)
    {
        return value switch
        {
            ToolStatus.InUse => "In use",
            ToolStatus.UnderMaintenance => "Under maintenance",
            _ => SplitPascalCase(value.ToString())
        };
    }

    public static string ToDisplayName(this ToolCondition value) =>
        SplitPascalCase(value.ToString());

    public static string ToDisplayName(this MaintenanceType value) =>
        SplitPascalCase(value.ToString());

    public static string ToDisplayName(this ConsumableTrackingMode value) =>
        value switch
        {
            ConsumableTrackingMode.ExactQuantity => "Exact quantity",
            ConsumableTrackingMode.ApproximateLevel => "Approximate level",
            ConsumableTrackingMode.NotTracked => "Not tracked",
            _ => SplitPascalCase(value.ToString())
        };

    public static string ToDisplayName(this ConsumableStockState value) =>
        value switch
        {
            ConsumableStockState.NotTracked => "Not tracked",
            ConsumableStockState.InStock => "In stock",
            ConsumableStockState.LowStock => "Low stock",
            ConsumableStockState.OutOfStock => "Out of stock",
            _ => SplitPascalCase(value.ToString())
        };

    public static string ToDisplayName(this ConsumableExpirationState value) =>
        value switch
        {
            ConsumableExpirationState.NoExpirationDate => "No expiration date",
            ConsumableExpirationState.ExpiringSoon => "Expiring soon",
            _ => SplitPascalCase(value.ToString())
        };

    public static string ToDisplayName(this ConsumableQuantityUnit value) =>
        SplitPascalCase(value.ToString());

    public static string ToDisplayName(this ConsumableApproximateLevel value) =>
        SplitPascalCase(value.ToString());

    public static string ToDisplayName(
        this ToolConsumableRelationshipType value) =>
        value switch
        {
            ToolConsumableRelationshipType.ReplacementPart =>
                "Replacement part",
            _ => SplitPascalCase(value.ToString())
        };

    public static string ToDisplayName(this ToolMaintenanceState value)
    {
        return value switch
        {
            ToolMaintenanceState.NotTracked => "Tracking Disabled",
            ToolMaintenanceState.NoSchedule => "No Schedule",
            ToolMaintenanceState.DueToday => "Due today",
            _ => SplitPascalCase(value.ToString())
        };
    }

    public static string ToDisplayName(this ToolWarrantyState value) =>
        SplitPascalCase(value.ToString());

    private static string SplitPascalCase(string value)
    {
        if (value.Length == 0)
        {
            return value;
        }

        var characters = new List<char>(value.Length + 4) { value[0] };
        for (var index = 1; index < value.Length; index++)
        {
            if (char.IsUpper(value[index]) && !char.IsUpper(value[index - 1]))
            {
                characters.Add(' ');
            }

            characters.Add(char.ToLowerInvariant(value[index]));
        }

        return new string(characters.ToArray());
    }
}
