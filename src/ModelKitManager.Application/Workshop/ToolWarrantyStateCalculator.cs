namespace ModelKitManager.Application.Workshop;

public static class ToolWarrantyStateCalculator
{
    public static ToolWarrantyState Calculate(
        DateOnly? warrantyExpirationDate,
        DateOnly today)
    {
        if (!warrantyExpirationDate.HasValue)
        {
            return ToolWarrantyState.Unknown;
        }

        return warrantyExpirationDate.Value < today
            ? ToolWarrantyState.Expired
            : ToolWarrantyState.Active;
    }
}
