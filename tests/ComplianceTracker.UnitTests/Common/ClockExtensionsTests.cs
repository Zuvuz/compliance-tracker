using ComplianceTracker.Application.Common;
using ComplianceTracker.Domain.Common;

namespace ComplianceTracker.UnitTests.Common;

// US-247 R2-R4, R7: the time rule. Expected times are written out, never calculated. Arrange / Act / Assert.
public class ClockExtensionsTests
{
    private static readonly TestClock Danish = TestClock.Danish;

    // "2026-12-30 09:00" without a zone; the kind says which clock it is on
    private static DateTime At(string time, DateTimeKind kind = DateTimeKind.Unspecified)
        => DateTime.SpecifyKind(DateTime.Parse(time, System.Globalization.CultureInfo.InvariantCulture), kind);

    private static DateTime Utc(string time) => At(time, DateTimeKind.Utc);

    // ---------------------------------------------------------- R2: a stored time as it is shown

    [Theory]
    [InlineData("2026-12-30 09:00", "2026-12-30 10:00")] // winter
    [InlineData("2027-07-01 09:00", "2027-07-01 11:00")] // summer
    [InlineData("2026-12-30 22:59", "2026-12-30 23:59")] // midnight in winter
    [InlineData("2026-12-30 23:00", "2026-12-31 00:00")]
    [InlineData("2026-12-30 23:01", "2026-12-31 00:01")]
    [InlineData("2027-07-01 21:59", "2027-07-01 23:59")] // midnight in summer
    [InlineData("2027-07-01 22:00", "2027-07-02 00:00")]
    [InlineData("2027-07-01 22:01", "2027-07-02 00:01")]
    [InlineData("2026-12-31 23:00", "2027-01-01 00:00")] // New Year
    [InlineData("2028-02-28 23:30", "2028-02-29 00:30")] // leap day
    [InlineData("2026-10-25 00:30", "2026-10-25 02:30")] // the hour that occurs twice
    [InlineData("2026-10-25 01:30", "2026-10-25 02:30")]
    [InlineData("2027-03-28 00:59", "2027-03-28 01:59")] // the hour that is skipped
    [InlineData("2027-03-28 01:00", "2027-03-28 03:00")]
    public void A_stored_time_is_shown_in_the_zone(string stored, string shown)
        => Assert.Equal(At(shown), Danish.Local(Utc(stored)));

    [Fact]
    public void A_time_without_a_kind_is_utc_as_everything_stored()
        => Assert.Equal(At("2026-12-30 10:00"), Danish.Local(At("2026-12-30 09:00")));

    [Fact]
    public void No_time_stays_no_time()
        => Assert.Null(Danish.Local((DateTime?)null));

    [Theory]
    [InlineData("Pacific/Auckland", "2026-12-30 22:00")]
    [InlineData("America/New_York", "2026-12-30 04:00")]
    [InlineData("UTC", "2026-12-30 09:00")]
    public void Another_zone_shows_its_own_time(string zone, string shown)
        => Assert.Equal(At(shown), new TestClock(zone).Local(Utc("2026-12-30 09:00")));

    [Theory]
    [InlineData("2026-12-30 22:59", "2026-12-30")]
    [InlineData("2026-12-30 23:00", "2026-12-31")]
    public void Today_changes_at_midnight_in_the_zone(string now, string today)
        => Assert.Equal(DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture), new TestClock(utcNow: At(now)).Today());

    // ---------------------------------------------------------- R3: a typed time as it is stored

    [Theory]
    [InlineData("2026-12-30 10:00", "2026-12-30 09:00")]
    [InlineData("2027-07-01 10:00", "2027-07-01 08:00")]
    [InlineData("2027-03-28 01:59", "2027-03-28 00:59")]
    [InlineData("2027-03-28 03:00", "2027-03-28 01:00")]
    [InlineData("2026-10-25 01:59", "2026-10-24 23:59")]
    [InlineData("2026-10-25 02:00", "2026-10-25 00:00")] // occurs twice: the first
    [InlineData("2026-10-25 02:30", "2026-10-25 00:30")]
    [InlineData("2026-10-25 02:59", "2026-10-25 00:59")]
    [InlineData("2026-10-25 03:00", "2026-10-25 02:00")]
    public void A_typed_time_is_stored_in_utc(string typed, string stored)
    {
        var utc = Danish.Utc(At(typed));

        Assert.Equal(Utc(stored), utc);
        Assert.Equal(DateTimeKind.Utc, utc.Kind);
    }

    [Theory]
    [InlineData("2027-03-28 02:00")]
    [InlineData("2027-03-28 02:30")]
    [InlineData("2027-03-28 02:59")]
    public void A_time_the_clock_skips_is_refused_with_the_reason(string typed)
    {
        var error = Assert.Throws<DomainException>(() => Danish.Utc(At(typed)));

        Assert.Contains(At(typed).ToString("dd-MM-yyyy HH:mm"), error.Message);
        Assert.Contains("the clock goes forward", error.Message);
    }

    [Theory]
    [InlineData("Europe/Copenhagen")]
    [InlineData("Pacific/Auckland")]
    [InlineData("America/New_York")]
    public void The_first_and_the_last_time_there_is_do_not_fail(string zone)
    {
        var clock = new TestClock(zone);

        Assert.True(clock.Utc(DateTime.MinValue) < Utc("0001-01-02 00:00"));
        Assert.True(clock.Utc(DateTime.MaxValue) > Utc("9999-12-30 00:00"));
        Assert.True(clock.Local(DateTime.MinValue) < At("0001-01-02 00:00"));
        Assert.True(clock.Local(DateTime.MaxValue) > At("9999-12-30 00:00"));
    }

    // ---------------------------------------------------------- R7: whole days

    [Theory]
    [InlineData("Europe/Copenhagen", "2026-12-02", "2026-12-01 23:00", 24)]
    [InlineData("Europe/Copenhagen", "2027-03-28", "2027-03-27 23:00", 23)]
    [InlineData("Europe/Copenhagen", "2026-10-25", "2026-10-24 22:00", 25)]
    [InlineData("America/Santiago", "2026-09-06", "2026-09-06 04:00", 23)] // begins at 01:00: midnight is skipped
    [InlineData("Pacific/Auckland", "2026-12-02", "2026-12-01 11:00", 24)]
    public void A_day_begins_at_its_first_moment_and_ends_where_the_next_begins(string zone, string date, string begins, int hours)
    {
        var clock = new TestClock(zone);
        var day = DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(Utc(begins), clock.StartOfDay(day));
        Assert.Equal(TimeSpan.FromHours(hours), clock.StartOfDay(day.AddDays(1)) - clock.StartOfDay(day));
        Assert.Equal(day, DateOnly.FromDateTime(clock.Local(clock.StartOfDay(day))));
    }

    // ---------------------------------------------------------- R1: the installation's clock

    [Fact]
    public void The_installations_clock_tells_the_real_time_in_its_own_zone()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland");
        var clock = new InstallationClock(zone);

        Assert.Equal(zone, clock.LocalTimeZone);
        Assert.True((DateTimeOffset.UtcNow - clock.GetUtcNow()).Duration() < TimeSpan.FromMinutes(1));
        Assert.Equal(zone.GetUtcOffset(clock.GetUtcNow()), clock.GetLocalNow().Offset);
    }
}
