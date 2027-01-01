using System.Text.RegularExpressions;

namespace ComplianceTracker.UnitTests.Common;

// US-247 R12: a local time comes from the time rule (ClockExtensions), which uses the installation's time zone. These tests
// read the source, so code that uses the machine's zone fails here. Times in UTC (UtcNow) are not checked yet.
public class TimeRuleGuardTests
{
    private static readonly Regex MachinesZone = new(@"\bToLocalTime\(|\bDateTimeKind\.Local\b|\bDateTime(Offset)?\.(Now|Today)\b|\.LocalDateTime\b|\bTimeZoneInfo\b|\bTimeProvider\.System\.GetLocalNow");

    // The time rule, the clock and the setting
    private static readonly string[] Allowed = ["ClockExtensions.cs", "InstallationClock.cs", "InstallationOptions.cs"];

    [Fact]
    public void Only_the_time_rule_and_the_setting_use_a_time_zone()
    {
        var separator = Path.DirectorySeparatorChar;
        var src = FindSrc();

        var files = Directory.EnumerateFiles(src, "*.cs*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".cshtml", StringComparison.Ordinal))
                        && !f.Contains($"{separator}obj{separator}") && !f.Contains($"{separator}bin{separator}") && !f.Contains($"{separator}Migrations{separator}"))
            .ToList();
        var offenders = files
            .Where(f => !Allowed.Contains(Path.GetFileName(f)) && MachinesZone.IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(src, f))
            .ToList();

        Assert.Contains(files, f => f.EndsWith(".cshtml", StringComparison.Ordinal)); // the views are read too
        Assert.Empty(offenders);
    }

    [Theory]
    [InlineData("entry.At.ToLocalTime()", true)]
    [InlineData("DateTime.Now", true)]
    [InlineData("DateTime.Today", true)]
    [InlineData("DateTimeOffset.Now", true)]
    [InlineData("DateTimeKind.Local", true)]
    [InlineData("clock.GetUtcNow().LocalDateTime", true)]
    [InlineData("DateTime.UtcNow", false)]
    [InlineData("Clock.Local(entry.At)", false)]
    public void The_guard_knows_the_machines_zone(string code, bool caught)
        => Assert.Equal(caught, MachinesZone.IsMatch(code));

    private static string FindSrc()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "ComplianceTracker.Application")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("The repository's src folder was not found"), "src");
    }
}
