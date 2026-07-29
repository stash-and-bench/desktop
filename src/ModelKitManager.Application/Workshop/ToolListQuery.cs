using ModelKitManager.Application.ModelKits;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.Workshop;

public sealed class ToolListQuery
{
    public string? SearchText { get; init; }

    public int? CategoryId { get; init; }

    public int? ManufacturerId { get; init; }

    public ToolStatus? Status { get; init; }

    public ToolCondition? Condition { get; init; }

    public int? StorageLocationId { get; init; }

    public bool FavoritesOnly { get; init; }

    public bool ActiveOnly { get; init; }

    public ToolSortField SortBy { get; init; } = ToolSortField.Name;

    public SortDirection SortDirection { get; init; } = SortDirection.Ascending;
}
