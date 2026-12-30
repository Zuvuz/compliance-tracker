namespace ComplianceTracker.UnitTests.Common;

// US-247: a fixed time in a fixed time zone, so no test follows the machine's zone
public sealed class TestClock(string timeZone = "Europe/Copenhagen", DateTime? utcNow = null) : TimeProvider
{
    public static readonly TestClock Danish = new();

    public override TimeZoneInfo LocalTimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById(timeZone);

    public override DateTimeOffset GetUtcNow()
        => new(DateTime.SpecifyKind(utcNow ?? new DateTime(2026, 11, 2, 9, 0, 0), DateTimeKind.Utc));
}
