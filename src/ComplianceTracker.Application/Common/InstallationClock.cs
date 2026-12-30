namespace ComplianceTracker.Application.Common
{
    // US-247 R1: the real time in the installation's time zone, whatever zone the server or the container is in
    public sealed class InstallationClock(TimeZoneInfo zone) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone { get; } = zone;
    }
}
