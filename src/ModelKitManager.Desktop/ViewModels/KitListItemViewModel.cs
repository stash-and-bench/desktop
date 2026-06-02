using ModelKitManager.Application.ModelKits;

namespace ModelKitManager.Desktop.ViewModels;

public sealed class KitListItemViewModel
{
    public KitListItemViewModel(ModelKitListItemDto modelKit)
    {
        Id = modelKit.Id;
        Name = modelKit.Name;
        Manufacturer = modelKit.Manufacturer;
        ManufacturerCode = modelKit.ManufacturerCode ?? string.Empty;
        Scale = modelKit.Scale;
        KitKind = modelKit.KitKind;
        Status = modelKit.StatusDisplayName;
    }

    public int Id { get; }

    public string Name { get; }

    public string Manufacturer { get; }

    public string ManufacturerCode { get; }

    public string Scale { get; }

    public string KitKind { get; }

    public string Status { get; }
}
