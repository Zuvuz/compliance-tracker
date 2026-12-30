using ComplianceTracker.Domain.Common;
using System.Globalization;

namespace ComplianceTracker.Application.Common
{
    // The one time rule (US-247): the clock carries the installation's time zone (InstallationClock), so everything that
    // shows, reads or compares a local time asks the clock and never the machine. Stored times stay in UTC.
    public static class ClockExtensions
    {
        // "Today" for rules that follow the calendar, e.g. the day a framework version starts to apply (US-035)
        public static DateOnly Today(this TimeProvider clock) => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

        // R2: a stored time as it is shown, with the summer or winter time that applied at that moment
        public static DateTime Local(this TimeProvider clock, DateTime utc)
            => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), clock.LocalTimeZone);

        public static DateTime? Local(this TimeProvider clock, DateTime? utc) => utc is { } time ? clock.Local(time) : null;

        // R3: a typed time as it is stored. A time the clock skips is refused; one that occurs twice counts as the first, so
        // a deadline is never too late (ConvertTimeToUtc takes the second).
        public static DateTime Utc(this TimeProvider clock, DateTime typed)
        {
            var zone = clock.LocalTimeZone;
            var local = DateTime.SpecifyKind(typed, DateTimeKind.Unspecified);
            if (zone.IsInvalidTime(local))
            {
                throw new DomainException($"The time {local.ToString("dd-MM-yyyy HH:mm", CultureInfo.InvariantCulture)} does not exist, "
                    + "because the clock goes forward then. Give a time before or after the change");
            }

            return ToUtc(local, zone);
        }

        // R7: the moment a day begins, for periods of whole days; the day ends where the next one begins, so a day with 23 or
        // 25 hours is whole. In a zone that skips midnight that day, it begins at the first time that exists.
        public static DateTime StartOfDay(this TimeProvider clock, DateOnly day)
        {
            var zone = clock.LocalTimeZone;
            var local = day.ToDateTime(TimeOnly.MinValue);
            while (zone.IsInvalidTime(local))
            {
                local = local.AddMinutes(1);
            }

            return ToUtc(local, zone);
        }

        private static DateTime ToUtc(DateTime local, TimeZoneInfo zone)
        {
            var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
            // Year 0001 or 9999 may be typed; the offset must not take it out of range
            var ticks = Math.Clamp(local.Ticks - offset.Ticks, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks);
            return new DateTime(ticks, DateTimeKind.Utc);
        }
    }
}
