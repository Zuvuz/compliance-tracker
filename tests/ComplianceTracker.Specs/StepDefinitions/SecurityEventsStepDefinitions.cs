using AngleSharp.Dom;
using ComplianceTracker.Domain.Security;
using ComplianceTracker.Specs.Support;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace ComplianceTracker.Specs.StepDefinitions
{
    // US-073: the Security events tab (Views/Projects/_SecurityEventsTab.cshtml). The scenarios give times in UTC; the
    // forms send local time, as a browser does, and the page shows local time, so the steps convert both ways.
    [Binding]
    public class SecurityEventsStepDefinitions
    {
        private const string Tab = "security-events";

        private readonly WebScenario _web;
        private readonly ScenarioClock _clock;

        // US-247: what the form answered to a typed time, so a missing event is explained
        private string _formErrors = "";

        public SecurityEventsStepDefinitions(WebScenario web, ScenarioClock clock)
        {
            _clock = clock;
            _web = web;
        }

        // ---------------------------------------------------------- Given / When

        [Given("I have recorded the actively exploited vulnerability {string} for {string}, aware since {string}")]
        [Given("I record the actively exploited vulnerability {string} for {string}, aware since {string}")]
        [When("I record the actively exploited vulnerability {string} for {string}, aware since {string}")]
        public Task WhenIRecordAVulnerability(string title, string project, string awareAt)
            => RecordAsync(project, "ActivelyExploitedVulnerability", title, awareAt);

        // US-247 R3: the time is sent exactly as typed, "dd-MM-yyyy HH:mm" on the user's own clock. It may be refused.
        [When("I type that I became aware of the exploited vulnerability {string} in {string} at {string}")]
        public async Task WhenITypeThatIBecameAware(string title, string project, string typed)
            => _formErrors = await SendAsync(project, "ActivelyExploitedVulnerability", title, Typed(typed));

        // US-247 R3: the six forms of the tab that take a time, by the name of their field
        [When("I type {string} as the time in the form with the field {string}")]
        public async Task WhenITypeATimeInTheForm(string typed, string field)
        {
            await OpenAsync();
            var form = _web.Page!.QuerySelectorAll("form").FirstOrDefault(f => Matches(f, field))
                ?? throw new Xunit.Sdk.XunitException($"The tab has no form with the field '{field}'.");
            var fields = HiddenFields(form);
            fields["title"] = "Typed time";
            fields["kind"] = "ActivelyExploitedVulnerability";
            fields["reference"] = "ENISA 4711";
            fields["reason"] = "Listed as exploited";
            fields[field.Split(' ')[0]] = typed.Length == 0 ? "" : Typed(typed).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
            await _web.PostFormAsync(form.GetAttribute("action")!, fields);
        }

        // "awareAt" is on two forms: the suggestion's is written "awareAt of a suggestion"
        private static bool Matches(IElement form, string field)
            => form.QuerySelector($"input[name={field.Split(' ')[0]}]") is not null
               && form.ClassList.Contains("record-suggestion") == field.EndsWith("of a suggestion", StringComparison.Ordinal);

        [Then("the Security events tab is shown")]
        public void ThenTheTabIsShown()
        {
            Assert.Equal(System.Net.HttpStatusCode.OK, _web.Response!.StatusCode);
            Assert.EndsWith("/" + Tab, _web.CurrentPath);
        }

        [Given("I have recorded the severe incident {string} for {string}, aware since {string}")]
        public Task GivenIRecordedAnIncident(string title, string project, string awareAt)
            => RecordAsync(project, "SevereIncident", title, awareAt);

        [When("I mark the {string} for {string} as sent with the reference {string}")]
        public async Task WhenIMarkSent(string report, string title, string reference)
        {
            await OpenAsync();
            var form = Report(title, report).QuerySelector("form.mark-report-sent")
                ?? throw new Xunit.Sdk.XunitException($"The {report} for {title} cannot be marked as sent.");
            var fields = HiddenFields(form);
            fields["sentAt"] = form.QuerySelector("input[name=sentAt]")!.GetAttribute("value")!;
            fields["reference"] = reference;
            await _web.PostFormAsync(form.GetAttribute("action")!, fields);
        }

        [When("I mark the fix for {string} as available")]
        public async Task WhenIMarkTheFixAvailable(string title)
        {
            await OpenAsync();
            var form = Event(title).QuerySelector("form.mark-fix-available")!;
            var fields = HiddenFields(form);
            fields["fixAvailableAt"] = form.QuerySelector("input[name=fixAvailableAt]")!.GetAttribute("value")!;
            await _web.PostFormAsync(form.GetAttribute("action")!, fields);
        }

        [When("I close the security event {string}")]
        public async Task WhenICloseTheEvent(string title)
        {
            await OpenAsync();
            var form = Event(title).QuerySelector("form.close-security-event")!;
            await _web.PostFormAsync(form.GetAttribute("action")!, HiddenFields(form));
        }

        // ---------------------------------------------------------- Then

        [Then("the {string} for {string} is due {string}")]
        public async Task ThenTheReportIsDue(string report, string title, string dueUtc)
        {
            await OpenAsync();
            Assert.Equal(Local(dueUtc).ToString("dd-MM-yyyy HH:mm", CultureInfo.InvariantCulture),
                Report(title, report).QuerySelector(".report-due")!.TextContent.Trim());
        }

        // US-247 R2: the text on the page, written out in the scenario and never converted here
        [Then("the {string} for {string} is shown as due {string}")]
        public async Task ThenTheReportIsShownAsDue(string report, string title, string due)
        {
            await OpenAsync();
            Assert.True(_web.Page!.QuerySelectorAll(".security-event").Any(e => e.GetAttribute("data-title") == title), NotRecorded(title));
            Assert.Equal(due, Report(title, report).QuerySelector(".report-due")!.TextContent.Trim());
        }

        // US-247 R3, R4: the deadline follows from the stored time, so it is read from the database and not from the page
        [Then("the {string} for {string} is stored as due {string}")]
        public async Task ThenTheReportIsStoredAsDue(string report, string title, string dueUtc)
        {
            await using var db = _web.CreateDbContext();
            var stored = await db.SecurityEvents.AsNoTracking().SingleOrDefaultAsync(e => e.Title == title);
            Assert.True(stored is not null, NotRecorded(title));
            var kind = Enum.GetValues<SecurityReportKind>().Single(k => SecurityReportNames.Title(k) == report);
            Assert.Equal(ClockStepDefinitions.Parse(dueUtc).UtcDateTime, stored!.DueAt(kind));
        }

        [Then("the {string} for {string} is not due yet")]
        public async Task ThenTheReportIsNotDueYet(string report, string title)
        {
            await OpenAsync();
            Assert.Equal("Not due yet", Report(title, report).QuerySelector(".report-status")!.TextContent.Trim());
        }

        [Then("the {string} for {string} is sent with the reference {string}")]
        public async Task ThenTheReportIsSent(string report, string title, string reference)
        {
            await OpenAsync();
            var status = Report(title, report).QuerySelector(".report-status")!.TextContent.Trim();
            Assert.StartsWith("Sent", status);
            Assert.EndsWith($"ref. {reference}", status);
        }

        [Then("\"Needs attention\" says {string} in red")]
        public void ThenNeedsAttentionSaysInRed(string text)
        {
            var item = _web.Page!.QuerySelectorAll("#needs-attention li").FirstOrDefault(li => li.TextContent.Trim() == text)
                ?? throw new Xunit.Sdk.XunitException($"\"Needs attention\" does not say '{text}'.");
            Assert.Contains("attention-missed", item.ClassName ?? "");
        }

        // ---------------------------------------------------------- Helpers

        private async Task RecordAsync(string project, string kind, string title, string awareAtUtc)
        {
            var errors = await SendAsync(project, kind, title, Local(awareAtUtc));
            Assert.True(errors.Length == 0, errors);
        }

        // Sends the form with the time as it stands in the field, and returns the errors it was answered with
        private async Task<string> SendAsync(string project, string kind, string title, DateTime awareAt)
        {
            await OpenAsync(project);
            var form = _web.Page!.QuerySelector("#record-security-event")
                ?? throw new Xunit.Sdk.XunitException("The tab has no form to record a security event.");
            var fields = HiddenFields(form);
            fields["kind"] = kind;
            fields["title"] = title;
            fields["awareAt"] = awareAt.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
            await _web.PostFormAsync(form.GetAttribute("action")!, fields);
            return string.Join(", ", _web.Page!.QuerySelectorAll(".validation-summary-errors li").Select(e => e.TextContent.Trim()));
        }

        private static DateTime Typed(string time) => DateTime.ParseExact(time, "dd-MM-yyyy HH:mm", CultureInfo.InvariantCulture);

        private string NotRecorded(string title) => $"The security event '{title}' was not recorded. The form answered: '{_formErrors}'.";

        private DateTime Local(string utc) => _clock.Shown(ClockStepDefinitions.Parse(utc));

        private async Task OpenAsync(string project = "Acme Portal")
        {
            await using var db = _web.CreateDbContext();
            var id = await db.Projects.Where(p => p.Name == project).Select(p => p.Id).SingleAsync();
            await _web.OpenAsync($"/Projects/Details/{id}/{Tab}");
        }

        private IElement Event(string title)
            => _web.Page!.QuerySelectorAll(".security-event").FirstOrDefault(e => e.GetAttribute("data-title") == title)
               ?? throw new Xunit.Sdk.XunitException($"The tab shows no security event '{title}'.");

        private IElement Report(string title, string report)
            => Event(title).QuerySelectorAll(".security-report")
                   .FirstOrDefault(r => r.QuerySelector("td")!.TextContent.Trim() == report)
               ?? throw new Xunit.Sdk.XunitException($"'{title}' has no report '{report}'.");

        private static Dictionary<string, string> HiddenFields(IElement form)
            => form.QuerySelectorAll("input[type=hidden]").ToDictionary(i => i.GetAttribute("name")!, i => i.GetAttribute("value") ?? "");
    }
}
