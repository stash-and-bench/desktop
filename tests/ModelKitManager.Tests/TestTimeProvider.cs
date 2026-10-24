using Microsoft.Extensions.Time.Testing;

namespace ModelKitManager.Tests;

internal sealed class TestTimeProvider : FakeTimeProvider
{
    internal TestTimeProvider(int offsetHours = 0)
        : base(new DateTimeOffset(2026, 10, 24, 9, 0, 0, TimeSpan.Zero))
    {
        SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone(
            "Test zone", TimeSpan.FromHours(offsetHours), "Test zone", "Test zone"));
    }
}
