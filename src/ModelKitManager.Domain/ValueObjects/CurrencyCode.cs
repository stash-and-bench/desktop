namespace ModelKitManager.Domain.ValueObjects;

public readonly record struct CurrencyCode
{
    public CurrencyCode(string value)
    {
        Value = Normalize(value);
    }

    public string Value { get; }

    public static CurrencyCode Usd { get; } = new("USD");

    public static CurrencyCode Eur { get; } = new("EUR");

    public static bool TryCreate(string? value, out CurrencyCode currencyCode)
    {
        currencyCode = default;

        if (!TryNormalize(value, out var normalized))
        {
            return false;
        }

        currencyCode = new CurrencyCode(normalized);
        return true;
    }

    public static CurrencyCode Parse(string value)
    {
        return new CurrencyCode(value);
    }

    public override string ToString()
    {
        return Value;
    }

    private static string Normalize(string? value)
    {
        if (!TryNormalize(value, out var normalized))
        {
            throw new ArgumentException("Currency code must be a three-letter ISO 4217 code.", nameof(value));
        }

        return normalized;
    }

    private static bool TryNormalize(string? value, out string normalized)
    {
        normalized = string.Empty;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        if (trimmed.Length != 3 || !trimmed.All(char.IsAsciiLetter))
        {
            return false;
        }

        normalized = trimmed.ToUpperInvariant();
        return true;
    }
}
