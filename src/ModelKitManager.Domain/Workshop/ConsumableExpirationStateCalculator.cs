using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Domain.Workshop;

public static class ConsumableExpirationStateCalculator
{
    public static ConsumableExpirationState Calculate(
        DateOnly? expirationDate,
        DateOnly today,
        int expiringSoonWindowDays = 30)
    {
        if (expiringSoonWindowDays < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expiringSoonWindowDays));
        }

        if (!expirationDate.HasValue)
        {
            return ConsumableExpirationState.NoExpirationDate;
        }

        if (expirationDate.Value < today)
        {
            return ConsumableExpirationState.Expired;
        }

        return expirationDate.Value <= today.AddDays(expiringSoonWindowDays)
            ? ConsumableExpirationState.ExpiringSoon
            : ConsumableExpirationState.Valid;
    }
}
