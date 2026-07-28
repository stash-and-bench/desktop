namespace ModelKitManager.Application.Workshop;

public sealed record WorkshopLookupSaveDto
{
    public string Name { get; init; } = string.Empty;

    public string? Description { get; init; }

    public int SortOrder { get; init; }

    public bool IsActive { get; init; } = true;
}
