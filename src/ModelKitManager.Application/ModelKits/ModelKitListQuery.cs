using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.ModelKits;

public sealed record ModelKitListQuery
{
    public string? SearchText { get; init; }

    public int? ManufacturerId { get; init; }

    public int? ScaleId { get; init; }

    public bool OnlyWithoutScale { get; init; }

    public int? SellerId { get; init; }

    public int? KitKindId { get; init; }

    public bool OnlyWithoutKitKind { get; init; }

    public KitStatus? Status { get; init; }

    public bool? HasExternalUrl { get; init; }

    public bool IncludeTrashed { get; init; }

    public ModelKitSortField SortBy { get; init; } = ModelKitSortField.Name;

    public SortDirection SortDirection { get; init; } = SortDirection.Ascending;
}
