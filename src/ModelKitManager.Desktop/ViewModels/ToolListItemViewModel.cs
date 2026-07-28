using System.Globalization;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Desktop.ViewModels;

public sealed class ToolListItemViewModel
{
    private const string EmptyValue = "-";

    public ToolListItemViewModel(ToolListItemDto tool)
    {
        Id = tool.Id;
        Name = tool.Name;
        Category = tool.Category;
        Manufacturer = ToDisplayValue(tool.Manufacturer);
        ProductCode = ToDisplayValue(tool.ProductCode);
        Quantity = tool.Quantity;
        StatusValue = tool.Status;
        Status = tool.Status.ToDisplayName();
        ConditionValue = tool.Condition;
        Condition = tool.Condition.ToDisplayName();
        StorageLocation = ToDisplayValue(tool.StorageLocation);
        PurchaseDate = tool.PurchaseDate;
        NextMaintenanceDate = tool.NextMaintenanceDate;
        NextMaintenanceDateText = tool.NextMaintenanceDate?.ToString(
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture) ?? EmptyValue;
        IsFavorite = tool.IsFavorite;
        FavoriteIndicator = tool.IsFavorite ? "★" : string.Empty;
        MaintenanceState = tool.MaintenanceState;
        MaintenanceStateText = tool.MaintenanceState.ToDisplayName();
    }

    public int Id { get; }

    public string Name { get; }

    public string Category { get; }

    public string Manufacturer { get; }

    public string ProductCode { get; }

    public int Quantity { get; }

    public string Status { get; }

    public ToolStatus StatusValue { get; }

    public string Condition { get; }

    public ToolCondition ConditionValue { get; }

    public string StorageLocation { get; }

    public DateOnly? PurchaseDate { get; }

    public DateOnly? NextMaintenanceDate { get; }

    public string NextMaintenanceDateText { get; }

    public bool IsFavorite { get; }

    public string FavoriteIndicator { get; }

    public ToolMaintenanceState MaintenanceState { get; }

    public string MaintenanceStateText { get; }

    private static string ToDisplayValue(string? value) =>
        string.IsNullOrWhiteSpace(value) ? EmptyValue : value;
}
