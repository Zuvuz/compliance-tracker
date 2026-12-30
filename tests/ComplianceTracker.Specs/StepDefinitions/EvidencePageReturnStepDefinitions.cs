using AngleSharp.Dom;
using ComplianceTracker.Domain.Projects;
using ComplianceTracker.Specs.Support;
using Microsoft.EntityFrameworkCore;

namespace ComplianceTracker.Specs.StepDefinitions
{
    // US-237: where the Evidence tab's forms end, on the list and on one piece's own page (US-154), and where the NIS2
    // switch ends (US-142). Every form is sent as the button sends it, with its hidden fields. UI contract:
    // Views/Projects/_EvidenceTab.cshtml and _Nis2Toggle.cshtml.
    [Binding]
    public class EvidencePageReturnStepDefinitions
    {
        private const string Project = "Acme Portal";

        private readonly WebScenario _web;

        public EvidencePageReturnStepDefinitions(WebScenario web)
        {
            _web = web;
        }

        [When("I open the own page of the evidence {string}")]
        public async Task WhenIOpenTheOwnPage(string title) => await _web.OpenAsync(await PieceAsync(title));

        [When("I open the list of evidence")]
        public async Task WhenIOpenTheList() => await _web.OpenAsync(await ListAsync());

        [When("I link the story {string} to {string} there")]
        public Task WhenILinkTheStory(string story, string title) => SendAsync(title, "form.link-evidence-story",
            form => new() { ["workItemId"] = form.QuerySelectorAll("option").Single(o => o.TextContent.Trim() == story).GetAttribute("value")! });

        [When("I link no requirement to {string} there")]
        public Task WhenILinkNoRequirement(string title) => SendAsync(title, "form.link-evidence");

        [When("I take the story off {string} there")]
        public Task WhenITakeTheStoryOff(string title) => SendAsync(title, "form.unlink-evidence-story");

        [When("I remove {string} there")]
        public Task WhenIRemove(string title) => SendAsync(title, "form.remove-project-evidence");

        [When("I click \"Approve\" on the evidence suggestion of {string} there")]
        public Task WhenIApprove(string title) => SendAsync(title, "form.approve-evidence-suggestion");

        [When("I reject the evidence suggestion of {string} there without a reason")]
        public Task WhenIRejectWithoutAReason(string title) => SendAsync(title, "form.reject-evidence-suggestion");

        [When("I reject the evidence suggestion of {string} there with the reason {string}")]
        public Task WhenIReject(string title, string reason) => SendAsync(title, "form.reject-evidence-suggestion", _ => new() { ["reason"] = reason });

        [When("I link the requirement {string} to {string} there")]
        public Task WhenILinkTheRequirement(string code, string title) => SendAsync(title, "form.link-evidence",
            form => new() { ["requirementIds"] = form.QuerySelectorAll("option").First(o => o.TextContent.Trim().StartsWith(code + " ", StringComparison.Ordinal)).GetAttribute("value")! });

        // Any other form on the piece's card, by its class, with only its hidden fields
        [When("I send {string} of {string} there")]
        public Task WhenISend(string form, string title) => SendAsync(title, "form." + form);

        // The forms next to the evidence, by their id
        [When("I send the form {string} with the title {string} and no file")]
        public async Task WhenISendWithoutAFile(string id, string title)
        {
            var form = _web.Page!.QuerySelector($"form#{id}") ?? throw new Xunit.Sdk.XunitException($"{_web.CurrentPath} has no form '{id}'.");
            await _web.PostFormAsync(form.GetAttribute("action")!, new Dictionary<string, string>(Hidden(form)) { ["title"] = title });
        }

        [When("I add the evidence {string} with the link {string} there")]
        public async Task WhenIAddTheEvidence(string title, string url)
        {
            var form = _web.Page!.QuerySelector("form#evidence-upload") ?? throw new Xunit.Sdk.XunitException($"{_web.CurrentPath} has no upload form.");
            await _web.PostFormAsync(form.GetAttribute("action")!, new Dictionary<string, string>(Hidden(form)) { ["title"] = title, ["url"] = url });
        }

        [Then("the page shows the evidence {string}")]
        public void ThenThePageShows(string title) => Card(title);

        // The page stays open, so its forms can still be sent
        [When("someone archives {string} in the meantime")]
        public async Task WhenSomeoneArchives(string project)
        {
            await using var db = _web.CreateDbContext();
            var userId = (await db.Organizations.SingleAsync()).Users.First().Id;
            (await db.Projects.SingleAsync(p => p.Name == project)).Archive(userId, DateTime.UtcNow);
            await db.SaveChangesAsync();
        }

        [When("someone removes the evidence {string} in the meantime")]
        public async Task WhenSomeoneRemoves(string title)
        {
            await using var db = _web.CreateDbContext();
            var userId = (await db.Organizations.SingleAsync()).Users.First().Id;
            (await db.Evidence.SingleAsync(e => e.Title == title)).Remove(userId, DateTime.UtcNow);
            await db.SaveChangesAsync();
        }

        // The form as the tab sends it; posted directly, because a member without the right does not get the button
        [When("I post the NIS2 switch from the tab {string}")]
        public async Task WhenIPostTheNis2Switch(string tab)
        {
            await _web.OpenAsync("/Organisation"); // makes the organisation area the first time
            var areaId = await AreaIdAsync();
            await _web.OpenAsync($"/Projects/Details/{areaId}/nis2-scope");
            await _web.PostFormAsync("/Projects/SetNis2", new Dictionary<string, string>
            {
                ["projectId"] = areaId.ToString(), ["on"] = "true", ["tab"] = tab
            });
        }

        [Then("I am on the own page of the evidence {string}")]
        public async Task ThenIAmOnTheOwnPage(string title)
        {
            Assert.True(_web.Response!.IsSuccessStatusCode, $"{_web.CurrentPath} gave {(int)_web.Response.StatusCode}.");
            Assert.Equal(await PieceAsync(title), _web.CurrentPath);
        }

        [Then("I am on the list of evidence")]
        public async Task ThenIAmOnTheList()
        {
            Assert.True(_web.Response!.IsSuccessStatusCode, $"{_web.CurrentPath} gave {(int)_web.Response.StatusCode}.");
            Assert.Equal(await ListAsync(), _web.CurrentPath);
        }

        [Then("{string} is evidence for the story {string} there")]
        public void ThenIsEvidenceFor(string title, string story)
            => Assert.Contains(Card(title).QuerySelectorAll(".trace-story"), s => s.GetAttribute("data-title") == story);

        [Then("I am on the organisation's page {string}")]
        public async Task ThenIAmOnTheOrganisationsPage(string page)
            => Assert.Equal($"/Projects/Details/{await AreaIdAsync()}{(page == "Overview" ? "" : "/" + page)}", _web.CurrentPath);

        private IElement Card(string title)
            => _web.Page!.QuerySelectorAll("#evidence-list .evidence-item").FirstOrDefault(e => e.GetAttribute("data-title") == title)
               ?? throw new Xunit.Sdk.XunitException($"{_web.CurrentPath} does not show '{title}'.");

        private async Task SendAsync(string title, string selector, Func<IElement, Dictionary<string, string>>? typed = null)
        {
            var form = Card(title).QuerySelector(selector) ?? throw new Xunit.Sdk.XunitException($"'{title}' has no '{selector}' on {_web.CurrentPath}.");
            var fields = Hidden(form);
            foreach (var (name, value) in typed?.Invoke(form) ?? [])
            {
                fields[name] = value;
            }

            await _web.PostFormAsync(form.GetAttribute("action")!, fields);
        }

        private static Dictionary<string, string> Hidden(IElement form)
            => form.QuerySelectorAll("input[type=hidden]").ToDictionary(i => i.GetAttribute("name")!, i => i.GetAttribute("value") ?? "");

        private async Task<string> ListAsync()
        {
            await using var db = _web.CreateDbContext();
            return $"/Projects/Details/{await db.Projects.Where(p => p.Name == Project).Select(p => p.Id).SingleAsync()}/evidence";
        }

        private async Task<string> PieceAsync(string title)
        {
            await using var db = _web.CreateDbContext();
            return $"{await ListAsync()}/{await db.Evidence.Where(e => e.Title == title).Select(e => e.Id).SingleAsync()}";
        }

        private async Task<Guid> AreaIdAsync()
        {
            await using var db = _web.CreateDbContext();
            return await db.Projects.Where(p => p.Kind == ProjectKind.Organisation).Select(p => p.Id).SingleAsync();
        }
    }
}
