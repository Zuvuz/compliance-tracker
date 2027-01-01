using System.Globalization;
using System.Text;
using ComplianceTracker.Domain.ActivityLog;
using ComplianceTracker.Specs.Support;
using Microsoft.EntityFrameworkCore;

namespace ComplianceTracker.Specs.StepDefinitions
{
    // US-247 R7, R10: which log entries a period of whole days holds, on the project's Activity tab, on the organisation's
    // Activity page, in the CSV export and in the audit package. An entry is named after its time in UTC.
    [Binding]
    public class OneTimeStepDefinitions
    {
        private const string CsvTime = "yyyy-MM-dd'T'HH:mm:ss'Z'";

        private readonly WebScenario _web;
        private readonly AuditPackageStepDefinitions _package;

        public OneTimeStepDefinitions(WebScenario web, AuditPackageStepDefinitions package)
        {
            _web = web;
            _package = package;
        }

        [Given("the activity log of {string} has entries at {string}")]
        public async Task GivenEntriesAt(string project, string times)
        {
            await using var db = _web.CreateDbContext();
            var found = await db.Projects.SingleAsync(p => p.Name == project);
            foreach (var time in Split(times))
            {
                db.ActivityLog.Add(new ActivityLogEntry(found.OrganizationId, null, ActivityAction.EvidenceAdded,
                    ClockStepDefinitions.Parse(time).UtcDateTime, found.Id, "Entry " + time));
            }

            await db.SaveChangesAsync();
        }

        [Then("the activity of {string} on {string} is the entries at {string}")]
        public async Task ThenTheProjectsActivityIs(string project, string day, string times)
        {
            await _web.OpenAsync($"/Projects/Details/{await ProjectIdAsync(project)}/activity?from={day}&to={day}");
            Assert.Equal(Named(times), Shown());
        }

        [Then("the organisation's activity on {string} is the entries at {string}")]
        public async Task ThenTheOrganisationsActivityIs(string day, string times)
        {
            await _web.OpenAsync($"/Activity?from={day}&to={day}");
            Assert.Equal(Named(times), Shown());
        }

        // R10: the times in the file are still in UTC
        [Then("the exported activity log for {string} has only the UTC times {string}")]
        public async Task ThenTheExportHas(string day, string times)
        {
            var response = await _web.Client.GetAsync($"/Activity/Export?format=csv&from={day}&to={day}");
            response.EnsureSuccessStatusCode();
            Assert.Equal(CsvTimes(times), Times(await response.Content.ReadAsByteArrayAsync()));
        }

        [Then("the audit package's activity log for {string} has only the UTC times {string}")]
        public async Task ThenThePackageHas(string day, string times)
            => Assert.Equal(CsvTimes(times), Times(await _package.PackageFileAsync($"05-activity-log-{day}-to-{day}.csv")));

        [Then("the audit package's activity log has the UTC time {string}")]
        public async Task ThenThePackageHasTheTime(string time)
            => Assert.Contains(Assert.Single(CsvTimes(time)), Times(await _package.ActivityLogAsync()));

        // ---------------------------------------------------------- Helpers

        private List<string> Shown()
            => _web.Page!.QuerySelectorAll(".activity-row .activity-details").Select(e => e.TextContent.Trim()).Order(StringComparer.Ordinal).ToList();

        private static string[] Split(string times) => times.Split(", ");

        private static List<string> Named(string times) => Split(times).Select(t => "Entry " + t).Order(StringComparer.Ordinal).ToList();

        private static List<string> CsvTimes(string times)
            => Split(times).Select(t => ClockStepDefinitions.Parse(t).UtcDateTime.ToString(CsvTime, CultureInfo.InvariantCulture)).Order(StringComparer.Ordinal).ToList();

        // The first column without the header
        private static List<string> Times(byte[] csv)
            => Encoding.UTF8.GetString(csv).Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(l => l.Split(';')[0]).Order(StringComparer.Ordinal).ToList();

        private async Task<Guid> ProjectIdAsync(string project)
        {
            await using var db = _web.CreateDbContext();
            return await db.Projects.Where(p => p.Name == project).Select(p => p.Id).SingleAsync();
        }
    }
}
