using System.ComponentModel.DataAnnotations;

namespace ComplianceTracker.Web.Configuration
{
    // US-247 R1: what is set for the whole installation. Checked when the app starts: an unknown time zone stops it, so no
    // deadline is counted in a wrong zone.
    public class InstallationOptions : IValidatableObject
    {
        public const string Section = "Installation";
        public const string DefaultTimeZone = "Europe/Copenhagen";

        // An IANA name, e.g. "Europe/Copenhagen". Missing or empty means the default.
        public string? TimeZone { get; set; }

        private string TimeZoneName => string.IsNullOrWhiteSpace(TimeZone) ? DefaultTimeZone : TimeZone.Trim();

        public TimeZoneInfo Zone() => TimeZoneInfo.FindSystemTimeZoneById(TimeZoneName);

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!TimeZoneInfo.TryFindSystemTimeZoneById(TimeZoneName, out _))
            {
                yield return new ValidationResult(
                    $"Installation:TimeZone is '{TimeZoneName}', which is not a known time zone. Use a name like {DefaultTimeZone} (TIME_ZONE in .env)",
                    [nameof(TimeZone)]);
            }
        }
    }
}
