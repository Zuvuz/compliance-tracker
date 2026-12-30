using System.ComponentModel.DataAnnotations;
using ComplianceTracker.Web.Configuration;

namespace ComplianceTracker.UnitTests.Web;

// US-247 R1: the installation's time zone setting. Arrange / Act / Assert.
public class InstallationOptionsTests
{
    private static List<ValidationResult> Errors(InstallationOptions options) => options.Validate(new ValidationContext(options)).ToList();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_or_empty_setting_is_danish_time(string? setting)
    {
        var options = new InstallationOptions { TimeZone = setting };

        Assert.Empty(Errors(options));
        Assert.Equal(TimeZoneInfo.FindSystemTimeZoneById("Europe/Copenhagen"), options.Zone());
    }

    [Theory]
    [InlineData("Pacific/Auckland")]
    [InlineData(" Pacific/Auckland ")]
    public void Another_zone_is_used(string setting)
    {
        var options = new InstallationOptions { TimeZone = setting };

        Assert.Empty(Errors(options));
        Assert.Equal(TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland"), options.Zone());
    }

    [Theory]
    [InlineData("Europe/Copenhagn")]
    [InlineData("Europe")]
    [InlineData("../../etc/passwd")]
    public void An_unknown_zone_names_the_setting_and_the_value(string setting)
    {
        var error = Assert.Single(Errors(new InstallationOptions { TimeZone = setting }));

        Assert.Contains("Installation:TimeZone", error.ErrorMessage);
        Assert.Contains($"'{setting}'", error.ErrorMessage);
        Assert.Contains("TIME_ZONE", error.ErrorMessage);
    }
}
