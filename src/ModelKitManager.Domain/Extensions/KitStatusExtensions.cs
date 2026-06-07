namespace ModelKitManager.Domain.Extensions;

using ModelKitManager.Domain.Enums;

public static class KitStatusExtensions
{
    public static string ToDisplayName(this KitStatus status)
    {
        return status switch
        {
            KitStatus.Owned => "Stash",
            KitStatus.InTransit => "In Transit",
            KitStatus.OnHold => "On Hold",
            KitStatus.ForSale => "For Sale",
            KitStatus.ReservedForKitbash => "Reserved for Kitbash",
            _ => status.ToString()
        };
    }
}
