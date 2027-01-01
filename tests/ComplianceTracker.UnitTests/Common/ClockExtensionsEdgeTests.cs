using System.Globalization;
using ComplianceTracker.Application.Common;
using ComplianceTracker.Domain.Common;
using ComplianceTracker.Domain.Security;

namespace ComplianceTracker.UnitTests.Common;

// US-247 R2-R4, R7: the limits of the time rule that ClockExtensionsTests leaves out. Expected times are written out.
public class ClockExtensionsEdgeTests
{
    private static DateTime At(string time) => DateTime.Parse(time, CultureInfo.InvariantCulture);

    private static DateTime Utc(string time) => DateTime.SpecifyKind(At(time), DateTimeKind.Utc);

    private static DateOnly Day(string day) => DateOnly.Parse(day, CultureInfo.InvariantCulture);

    // ---------------------------------------------------------- R3: a typed time as it is stored

    [Theory]
    [InlineData("Europe/Copenhagen", "2027-01-01 00:00", "2026-12-31 23:00")] // New Year
    [InlineData("Europe/Copenhagen", "2028-02-29 00:30", "2028-02-28 23:30")] // leap day
    [InlineData("Europe/Copenhagen", "2028-03-01 00:00", "2028-02-29 23:00")]
    [InlineData("America/New_York", "2026-12-31 20:00", "2027-01-01 01:00")] // behind UTC: stored on the next day
    [InlineData("America/New_York", "2026-11-01 01:30", "2026-11-01 05:30")] // twice, behind UTC: the first
    [InlineData("America/Santiago", "2026-09-05 23:59", "2026-09-06 03:59")] // around the skipped midnight
    [InlineData("America/Santiago", "2026-09-06 01:00", "2026-09-06 04:00")]
    [InlineData("Australia/Lord_Howe", "2027-04-04 01:45", "2027-04-03 14:45")] // a change of half an hour: the first
    public void A_typed_time_is_stored_in_utc(string zone, string typed, string stored)
        => Assert.Equal(Utc(stored), new TestClock(zone).Utc(At(typed)));

    [Theory]
    [InlineData("2026-09-06 00:00")]
    [InlineData("2026-09-06 00:59")]
    public void A_skipped_midnight_is_refused_as_a_typed_time(string typed)
        => Assert.Throws<DomainException>(() => new TestClock("America/Santiago").Utc(At(typed)));

    // The form's value has no kind, but a kind must never bring the machine's zone back
    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Unspecified)]
    public void The_kind_of_a_time_does_not_change_it(DateTimeKind kind)
    {
        Assert.Equal(Utc("2026-12-30 09:00"), TestClock.Danish.Utc(DateTime.SpecifyKind(At("2026-12-30 10:00"), kind)));
        Assert.Equal(At("2026-12-30 10:00"), TestClock.Danish.Local(DateTime.SpecifyKind(At("2026-12-30 09:00"), kind)));
    }

    // ---------------------------------------------------------- R3: just now, and the future

    [Theory]
    [InlineData("Europe/Copenhagen", "2026-12-30 10:05")]
    [InlineData("America/New_York", "2026-12-30 04:05")]
    public void Exactly_now_is_accepted_and_a_minute_ahead_is_refused(string zone, string now)
    {
        var clock = new TestClock(zone, At("2026-12-30 09:05"));

        var securityEvent = Record(clock, At(now));

        Assert.Equal(Utc("2026-12-30 09:05"), securityEvent.AwareAt);
        Assert.Throws<DomainException>(() => Record(clock, At(now).AddMinutes(1)));
    }

    private static SecurityEvent Record(TestClock clock, DateTime typed)
        => SecurityEvent.Record(Guid.NewGuid(), SecurityEventKind.SevereIncident, "Ransomware", null, clock.Utc(typed), Guid.NewGuid(), null,
            clock.GetUtcNow().UtcDateTime);

    // ---------------------------------------------------------- R7: whole days

    [Theory]
    [InlineData("America/New_York", "2026-12-02", "2026-12-02 05:00", 24)] // behind UTC
    [InlineData("America/Santiago", "2027-04-03", "2027-04-03 03:00", 25)] // goes back at the midnight that ends the day
    [InlineData("America/Santiago", "2027-04-04", "2027-04-04 04:00", 24)]
    [InlineData("America/Havana", "2024-11-03", "2024-11-03 04:00", 25)] // midnight occurs twice: the first begins the day (a past year: zone data differ on 2026)
    [InlineData("Australia/Lord_Howe", "2027-04-04", "2027-04-03 13:00", 24.5)]
    [InlineData("Europe/Copenhagen", "2027-01-01", "2026-12-31 23:00", 24)]
    [InlineData("Europe/Copenhagen", "2028-02-29", "2028-02-28 23:00", 24)]
    public void A_day_begins_at_its_first_moment_and_ends_where_the_next_begins(string zone, string date, string begins, double hours)
    {
        var clock = new TestClock(zone);

        Assert.Equal(Utc(begins), clock.StartOfDay(Day(date)));
        Assert.Equal(TimeSpan.FromHours(hours), clock.StartOfDay(Day(date).AddDays(1)) - clock.StartOfDay(Day(date)));
    }

    // A date in a filter's address can be any date
    [Theory]
    [InlineData("Europe/Copenhagen")]
    [InlineData("America/New_York")]
    public void The_first_and_the_last_day_there_is_do_not_fail(string zone)
    {
        var clock = new TestClock(zone);

        Assert.True(clock.StartOfDay(DateOnly.MinValue) < Utc("0001-01-02 00:00"));
        Assert.True(clock.StartOfDay(DateOnly.MaxValue) > Utc("9999-12-30 00:00"));
    }

    [Theory]
    [InlineData("Europe/Copenhagen", "2027-07-01 21:59", "2027-07-01")] // summer
    [InlineData("Europe/Copenhagen", "2027-07-01 22:00", "2027-07-02")]
    [InlineData("Europe/Copenhagen", "2028-02-28 23:00", "2028-02-29")]
    [InlineData("America/New_York", "2027-01-01 04:59", "2026-12-31")] // behind UTC
    [InlineData("America/New_York", "2027-01-01 05:00", "2027-01-01")]
    public void Today_changes_at_midnight_in_the_zone(string zone, string now, string today)
        => Assert.Equal(Day(today), new TestClock(zone, At(now)).Today());
}
