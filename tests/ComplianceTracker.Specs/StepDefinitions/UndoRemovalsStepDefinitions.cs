using AngleSharp.Dom;
using ComplianceTracker.Specs.Support;
using Microsoft.EntityFrameworkCore;

namespace ComplianceTracker.Specs.StepDefinitions
{
    // US-174: the message after a small removal (#messages .message-undo with form.undo-removal)
    [Binding]
    public class UndoRemovalsStepDefinitions
    {
        private readonly WebScenario _web;
        private readonly DatabaseRace _race;

        public UndoRemovalsStepDefinitions(WebScenario web, DatabaseRace race)
        {
            _web = web;
            _race = race;
        }

        [Then("the message says {string} and offers Undo")]
        public void ThenTheMessageOffersUndo(string text)
        {
            var message = Undo() ?? throw new Xunit.Sdk.XunitException("No Undo is offered.");
            Assert.Equal(text, message.QuerySelector("span")?.TextContent.Trim());
            Assert.Equal("Undo", message.QuerySelector("form.undo-removal button")?.TextContent.Trim());
            Assert.Equal("status", message.GetAttribute("role"));
        }

        [When("I press Undo")]
        public Task WhenIPressUndo() => SendAsync(UndoForm());

        // The same form sent again, e.g. from a second tab
        [When("I press Undo twice")]
        public async Task WhenIPressUndoTwice()
        {
            var form = UndoForm();
            await SendAsync(form);
            await SendAsync(form);
        }

        // Both requests have found the evidence removed when the other one saves
        [When("I press Undo at the same moment as in another tab")]
        public async Task WhenIPressUndoAtTheSameMoment()
        {
            var form = UndoForm();
            HttpResponseMessage? other = null;
            _race.BeforeSave(async () => other = await SendAsAsync("Anna", form, Fields(form)));
            await SendAsync(form);
            Assert.NotNull(other); // otherwise nothing happened at the same moment
        }

        // A changed form: another member sends the Undo with the id of this project
        [When("{string} sends my Undo for the project {string}")]
        public async Task WhenSendsMyUndo(string userName, string project)
        {
            var form = UndoForm();
            var fields = Fields(form);
            await using (var db = _web.CreateDbContext())
            {
                fields["projectId"] = (await db.Projects.Where(p => p.Name == project).Select(p => p.Id).SingleAsync()).ToString();
            }

            _web.Response = await SendAsAsync(userName, form, fields);
            _web.Page = await WebScenario.ParseAsync(_web.Response);
        }

        [Then("the evidence {string} has one link, to {string}")]
        public async Task ThenTheEvidenceHasOneLink(string title, string code)
        {
            await using var db = _web.CreateDbContext();
            var codes = await (from e in db.Evidence
                               join l in db.EvidenceLinks on e.Id equals l.EvidenceId
                               join r in db.Set<Domain.Frameworks.Requirement>() on l.RequirementId equals r.Id
                               where e.Title == title && e.RemovedAt == null && l.RemovedAt == null
                               select r.Code).ToListAsync();
            Assert.Equal([code], codes);
        }

        private async Task SendAsync(IElement form)
        {
            await _web.PostFormAsync(form.GetAttribute("action")!, Fields(form));
        }

        // From a browser of its own, with that browser's antiforgery token
        private async Task<HttpResponseMessage> SendAsAsync(string userName, IElement form, Dictionary<string, string> fields)
        {
            using var client = _web.CreateClient(signedInAs: userName);
            var page = await WebScenario.ParseAsync(await client.GetAsync("/Projects"));
            fields["__RequestVerificationToken"] = page.QuerySelector("input[name='__RequestVerificationToken']")!.GetAttribute("value")!;
            return await client.PostAsync(form.GetAttribute("action")!, new FormUrlEncodedContent(fields));
        }

        private static Dictionary<string, string> Fields(IElement form)
            => form.QuerySelectorAll("input[type=hidden]")
                .Where(i => i.GetAttribute("name") != "__RequestVerificationToken")
                .ToDictionary(i => i.GetAttribute("name")!, i => i.GetAttribute("value") ?? "");

        [Then("no Undo is offered")]
        public void ThenNoUndo() => Assert.Null(Undo());

        [Then("the risk {string} has the measure {string} again")]
        public async Task ThenTheRiskHasTheMeasureAgain(string title, string code)
        {
            await using var db = _web.CreateDbContext();
            var id = await db.Risks.Where(r => r.Title == title).Select(r => r.Id).SingleAsync();
            await _web.OpenAsync($"/Risks/Details/{id}");
            Assert.Contains(_web.Page!.QuerySelectorAll("#risk-measures li.risk-measure"), li => li.TextContent.Trim().StartsWith(code + " ", StringComparison.Ordinal));
        }

        [Then("the form {string} asks nothing first")]
        public void ThenTheFormAsksNothing(string selector)
        {
            var form = _web.Page!.QuerySelector(selector) ?? throw new Xunit.Sdk.XunitException($"No {selector}.");
            Assert.Null(form.GetAttribute("data-confirm"));
        }

        private IElement UndoForm()
            => Undo()?.QuerySelector("form.undo-removal") ?? throw new Xunit.Sdk.XunitException("No Undo is offered.");

        private IElement? Undo() => _web.Page!.QuerySelector("#messages .message-undo");
    }
}
