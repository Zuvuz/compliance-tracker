using System.Net;
using ComplianceTracker.Application.Reports;
using ComplianceTracker.Domain.ActivityLog;
using ComplianceTracker.Specs.Support;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ComplianceTracker.Specs.StepDefinitions
{
    // US-238: the downloads /Projects/{report}/{id}?format=…, in an app where no report file can be made, and in the normal one
    [Binding]
    public class ReportDownloadsStepDefinitions
    {
        private sealed class NoFiles : ISpreadsheetWriter, IDocumentWriter, IPdfWriter
        {
            private static byte[] Fail() => throw new InvalidOperationException("Simulated failure while making the file");

            public byte[] ToXlsx(ReportDocument document) => Fail();
            public byte[] ToDocx(GeneratedDocument document) => Fail();
            public byte[] FromReport(ReportDocument document, PdfHeader header) => Fail();
            public byte[] FromDocument(GeneratedDocument document, PdfHeader header) => Fail();
        }

        private readonly WebScenario _web;

        public ReportDownloadsStepDefinitions(WebScenario web)
        {
            _web = web;
        }

        [When("I download the {string} of {string} as {string} and making the file fails")]
        public async Task WhenTheDownloadFails(string report, string project, string format)
        {
            await using var app = _web.App.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<ISpreadsheetWriter, NoFiles>();
                services.AddSingleton<IDocumentWriter, NoFiles>();
                services.AddSingleton<IPdfWriter, NoFiles>();
            }));
            using var client = app.CreateClient();
            client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, "Anna");

            var response = await client.GetAsync(await AddressAsync(report, project, format));

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        }

        [When("I download the {string} of {string} as {string}")]
        public async Task WhenIDownload(string report, string project, string format)
            => (await _web.Client.GetAsync(await AddressAsync(report, project, format))).EnsureSuccessStatusCode();

        [Then("the activity log has one {string}, saying {string}")]
        public async Task ThenTheActivityLogHasOne(string action, string text)
        {
            await using var db = _web.CreateDbContext();
            var expected = Enum.Parse<ActivityAction>(action);
            Assert.StartsWith(text, Assert.Single(await db.ActivityLog.Where(e => e.Action == expected).Select(e => e.Details).ToListAsync()));
        }

        private async Task<string> AddressAsync(string report, string project, string format)
        {
            await using var db = _web.CreateDbContext();
            return $"/Projects/{report}/{await db.Projects.Where(p => p.Name == project).Select(p => p.Id).SingleAsync()}?format={format}";
        }
    }
}
