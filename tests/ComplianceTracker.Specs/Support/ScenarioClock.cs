namespace ComplianceTracker.Specs.Support
{
    // The clock for one scenario (US-016 R2). It tells the real time until a step says
    // "Given the time is ...", and from then on the fixed time, so a test can check the exact log time.
    // Shared by all step classes in the scenario through Reqnroll's context injection,
    // and given to the services (in-memory tests) and to the web app (integration tests).
    public sealed class ScenarioClock : TimeProvider
    {
        private DateTimeOffset? _fixedTime;
        private TimeZoneInfo _timeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Copenhagen");

        public void SetUtcNow(DateTimeOffset time) => _fixedTime = time;

        public override DateTimeOffset GetUtcNow() => _fixedTime ?? base.GetUtcNow();

        // US-247 R1: the installation's time zone, Danish time until a step sets another; never the machine's
        public void SetLocalTimeZone(TimeZoneInfo zone) => _timeZone = zone;

        public override TimeZoneInfo LocalTimeZone => _timeZone;

        // What a page shows for a stored time. Converted here and not with the app's own rule (ClockExtensions), so the
        // scenarios do not check the rule with itself.
        public DateTime Shown(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, _timeZone).DateTime;
    }
}
