using System.IO.Compression;
using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using ComplianceTracker.Specs.Support;
using Microsoft.EntityFrameworkCore;

namespace ComplianceTracker.Specs.StepDefinitions
{
    // US-076: the Reports tab's form #create-audit-package, and the package as it is downloaded from the locked reports
    [Binding]
    public class AuditPackageStepDefinitions
    {
        private readonly WebScenario _web;
        private Dictionary<string, byte[]>? _files;

        public AuditPackageStepDefinitions(WebScenario web)
        {
            _web = web;
        }

        [When("I create the audit package of {string}")]
        public Task WhenICreate(string project) => CreateAsync(project, null, null);

        [When("I create the audit package of {string} from {string} to {string}")]
        public Task WhenICreateForAPeriod(string project, string from, string to) => CreateAsync(project, from, to);

        [When("{string} creates the audit package of {string}")]
        public async Task WhenCreates(string userName, string project)
        {
            var id = await ProjectIdAsync(project);
            using var client = _web.CreateClient(signedInAs: userName);
            var page = await WebScenario.ParseAsync(await client.GetAsync($"/Projects/Details/{id}/reports"));
            var form = page.QuerySelector("form#create-audit-package") ?? throw new Xunit.Sdk.XunitException("The Reports tab has no audit package.");
            var fields = new Dictionary<string, string>
            {
                ["projectId"] = id.ToString(),
                ["__RequestVerificationToken"] = form.QuerySelector("input[name='__RequestVerificationToken']")!.GetAttribute("value")!
            };
            (await client.PostAsync(form.GetAttribute("action")!, new FormUrlEncodedContent(fields))).EnsureSuccessStatusCode();
        }

        [Then("the audit package contains {string}, {string}, {string} and {string}")]
        public async Task ThenContainsFour(string a, string b, string c, string d)
        {
            var files = await FilesAsync();
            Assert.All(new[] { a, b, c, d }, name => Assert.True(files.ContainsKey(name), $"The package has no '{name}'; it has {string.Join(", ", files.Keys)}."));
        }

        [Then("the audit package contains {string}")]
        public async Task ThenContains(string name)
        {
            var files = await FilesAsync();
            Assert.True(files.ContainsKey(name), $"The package has no '{name}'; it has {string.Join(", ", files.Keys)}.");
        }

        [Then("the audit package's contents give {string} the SHA-256 of the evidence {string}")]
        public async Task ThenTheContentsGiveTheSha(string path, string evidence)
        {
            await using var db = _web.CreateDbContext();
            var sha = await db.Evidence.Where(e => e.Title == evidence).Select(e => e.Sha256).SingleAsync();
            // US-197: the contents are a PDF; the path is followed by its description and its SHA-256
            var contents = await ContentsAsync();
            var at = contents.IndexOf(path + " ", StringComparison.Ordinal);
            Assert.True(at >= 0, $"The contents do not list {path}.");
            Assert.Equal(at + path.Length, contents.IndexOf(" ", at, StringComparison.Ordinal));
            Assert.Contains($"SHA-256 {sha}", contents[at..Math.Min(contents.Length, at + 400)], StringComparison.Ordinal);
        }

        [Then("the audit package's contents say {string}")]
        public async Task ThenTheContentsSay(string text) => Assert.Contains(text, await ContentsAsync(), StringComparison.Ordinal);

        // US-179
        [Then("the audit package's file {string} says {string}")]
        public async Task ThenTheFileSays(string path, string text)
            => Assert.Contains(text, Text(path, await FileAsync(path)), StringComparison.Ordinal);

        [Then("the audit package's file {string} says no {string}")]
        public async Task ThenTheFileSaysNo(string path, string text)
            => Assert.DoesNotContain(text, Text(path, await FileAsync(path)), StringComparison.OrdinalIgnoreCase);

        // US-197: a file on two requirements is named in the dossier for each
        [Then("the audit package's file {string} says {string} {int} times")]
        public async Task ThenTheFileSaysTimes(string path, string text, int times)
        {
            var content = Text(path, await FileAsync(path));
            Assert.Equal(times, (content.Length - content.Replace(text, "", StringComparison.Ordinal).Length) / text.Length);
        }

        // US-197: the package's own texts are PDFs; their words are read in order, joined by spaces
        public static string Text(string path, byte[] content)
        {
            if (!path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                return Encoding.UTF8.GetString(content);
            }

            using var pdf = UglyToad.PdfPig.PdfDocument.Open(content);
            return string.Join(" ", pdf.GetPages().Select(p => string.Join(" ", p.GetWords().Select(w => w.Text))));
        }

        [Then("the audit package has {int} file(s) under {string}")]
        public async Task ThenHasFilesUnder(int count, string folder)
            => Assert.Equal(count, (await FilesAsync()).Keys.Count(k => k.StartsWith(folder, StringComparison.Ordinal)));

        [Then("the audit package's index lists {string} with {string} and the SHA-256 of the evidence {string}")]
        public async Task ThenTheIndexLists(string code, string path, string evidence)
        {
            await using var db = _web.CreateDbContext();
            var sha = await db.Evidence.Where(e => e.Title == evidence).Select(e => e.Sha256).SingleAsync();
            using var stream = new MemoryStream(await FileAsync("index.xlsx"));
            using var book = SpreadsheetDocument.Open(stream, false);
            var rows = book.WorkbookPart!.WorksheetParts.SelectMany(p => p.Worksheet.Descendants<Row>())
                .Select(r => r.Elements<Cell>().Select(c => c.InlineString?.InnerText ?? c.CellValue?.Text ?? "").ToList()).ToList();
            Assert.Contains(rows, r => r.Contains(code) && r.Contains(path) && r.Contains(sha!));
        }

        [Then("the activity log has {string} with the package's fingerprint")]
        public async Task ThenTheLogHasTheFingerprint(string action)
        {
            await using var db = _web.CreateDbContext();
            var sha = await db.ReportSnapshots.Where(s => s.Kind == "audit-package").Select(s => s.Sha256).SingleAsync();
            var expected = Enum.Parse<Domain.ActivityLog.ActivityAction>(action);
            Assert.Contains(await db.ActivityLog.Where(e => e.Action == expected).Select(e => e.Details).ToListAsync(), d => d!.EndsWith($"SHA-256 {sha}", StringComparison.Ordinal));
        }

        [Then("the project {string} has {int} audit package")]
        public async Task ThenHasPackages(string project, int count)
        {
            await using var db = _web.CreateDbContext();
            var id = await ProjectIdAsync(project);
            Assert.Equal(count, await db.ReportSnapshots.CountAsync(s => s.ProjectId == id && s.Kind == "audit-package"));
        }

        // ---------------------------------------------------------- Helpers

        private async Task CreateAsync(string project, string? from, string? to)
        {
            var id = await ProjectIdAsync(project);
            await _web.OpenAsync($"/Projects/Details/{id}/reports");
            var form = _web.Page!.QuerySelector("form#create-audit-package") ?? throw new Xunit.Sdk.XunitException("The Reports tab has no audit package.");
            var fields = new Dictionary<string, string> { ["projectId"] = id.ToString() };
            if (from is not null)
            {
                fields["from"] = from;
                fields["to"] = to!;
            }

            await _web.PostFormAsync(form.GetAttribute("action")!, fields);
            _files = null;
        }

        // The newest package, downloaded like a locked report
        private async Task<Dictionary<string, byte[]>> FilesAsync()
        {
            if (_files is not null)
            {
                return _files;
            }

            await using var db = _web.CreateDbContext();
            var snapshot = await db.ReportSnapshots.Where(s => s.Kind == "audit-package").OrderByDescending(s => s.LockedAt).FirstAsync();
            var response = await _web.Client.GetAsync($"/Projects/LockedReport/{snapshot.ProjectId}?snapshotId={snapshot.Id}");
            response.EnsureSuccessStatusCode();
            using var zip = new ZipArchive(new MemoryStream(await response.Content.ReadAsByteArrayAsync()), ZipArchiveMode.Read);
            _files = zip.Entries.ToDictionary(e => e.FullName, e =>
            {
                using var stream = e.Open();
                using var memory = new MemoryStream();
                stream.CopyTo(memory);
                return memory.ToArray();
            });
            return _files;
        }

        // US-197: one file of the newest package, for other steps
        public Task<byte[]> PackageFileAsync(string path) => FileAsync(path);

        // US-247: the newest package's activity log, whatever its period is
        public async Task<byte[]> ActivityLogAsync()
            => Assert.Single(await FilesAsync(), f => f.Key.StartsWith("05-activity-log-", StringComparison.Ordinal)).Value;

        private async Task<byte[]> FileAsync(string path)
            => (await FilesAsync()).TryGetValue(path, out var file) ? file
                : throw new Xunit.Sdk.XunitException($"The package has no '{path}'; it has {string.Join(", ", (await FilesAsync()).Keys)}.");

        private async Task<string> ContentsAsync() => Text("00-contents.pdf", await FileAsync("00-contents.pdf"));

        private async Task<Guid> ProjectIdAsync(string project)
        {
            await using var db = _web.CreateDbContext();
            return await db.Projects.Where(p => p.Name == project).Select(p => p.Id).SingleAsync();
        }
    }
}
