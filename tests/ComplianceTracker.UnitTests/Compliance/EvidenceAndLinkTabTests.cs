using System.Text;
using ComplianceTracker.Application.Compliance;
using ComplianceTracker.Application.Projects.Tabs;
using ComplianceTracker.Domain.Frameworks;
using ComplianceTracker.Domain.Organizations;
using ComplianceTracker.Domain.Projects;
using ComplianceTracker.Domain.Users;
using ComplianceTracker.Web.Models;
using Microsoft.AspNetCore.Http;

namespace ComplianceTracker.UnitTests.Compliance;

// Edge-case unit tests of US-231: the Evidence tab's address and visit, and the Link page built from its loader's data.
// Arrange / Act / Assert.
public class EvidenceAndLinkTabTests
{
    private static readonly Guid Anna = Guid.NewGuid();
    private static readonly DateTime Monday = new(2026, 11, 2, 12, 0, 0, DateTimeKind.Utc);
    private const string Policy = "Security policy";

    private static FrameworkCompliance Framework(string name, params string[] codes)
    {
        var bytes = new byte[100];
        Encoding.ASCII.GetBytes("%PDF-").CopyTo(bytes, 0);
        var framework = Domain.Frameworks.Framework.Create(Guid.NewGuid(), name, CatalogFile.Create("f.pdf", bytes), Anna, Monday);
        var rows = codes.Select(c => new RequirementCoverage(framework.LatestVersion.AddRequirement(c, "Title " + c, null), [])).ToList();
        return new FrameworkCompliance(framework, framework.LatestVersion, rows);
    }

    private static Project Project(string name = "Acme Portal")
        => Domain.Projects.Project.Create(Guid.NewGuid(), name, null, "A customer portal", null, LifecyclePhase.Planning);

    private static ProjectShellView Shell(Project? project = null)
    {
        var organization = Organization.Create("Acme ApS", "12345678", Sector.DigitalInfrastructure, OrganizationSize.Small, new UserIdentity("anna-sub", "Anna", "anna@acme.test"));
        return new ProjectShellView(project ?? Project(), organization, ProjectTabs.Evidence, null);
    }

    private static ProjectTabContext Context(string? sub, string? req = null, string query = "")
        => new(Shell(), sub, req, new QueryCollection(Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(query)));

    private sealed class Loader<TRequest, TResult>(TResult? result) : IProjectTabLoader<TRequest, TResult> where TResult : class
    {
        public List<TRequest> Requests { get; } = [];

        public Task<TResult?> LoadAsync(Guid projectId, TRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(result);
        }
    }

    // ---------------------------------------------------------- The Evidence tab's address (R4)

    [Fact]
    public void Without_a_sub_page_the_list_is_asked_for()
        => Assert.Equal(new EvidenceTabRequest(), EvidenceProjectTab.RequestFrom(null));

    [Fact]
    public void An_id_as_sub_page_is_one_piece_of_evidence()
    {
        var piece = Guid.NewGuid();

        Assert.Equal(new EvidenceTabRequest(piece), EvidenceProjectTab.RequestFrom(piece.ToString()));
        Assert.Equal(new EvidenceTabRequest(piece), EvidenceProjectTab.RequestFrom(piece.ToString("N").ToUpperInvariant()));
    }

    [Theory]
    [InlineData("not-a-guid")]
    [InlineData("")]
    [InlineData("123")]
    public void A_sub_page_that_is_not_an_id_is_not_found(string sub)
        => Assert.Null(EvidenceProjectTab.RequestFrom(sub));

    [Fact]
    public async Task A_sub_page_that_is_not_an_id_does_not_reach_the_loader()
    {
        var loader = new Loader<EvidenceTabRequest, EvidenceTabDto>(null);

        Assert.Null(await new EvidenceProjectTab(loader).LoadAsync(Context("not-a-guid"), CancellationToken.None));
        Assert.Empty(loader.Requests);
    }

    [Fact]
    public async Task What_the_loader_does_not_find_is_not_found()
        => Assert.Null(await new EvidenceProjectTab(new Loader<EvidenceTabRequest, EvidenceTabDto>(null))
            .LoadAsync(Context(Guid.NewGuid().ToString()), CancellationToken.None));

    [Fact]
    public async Task The_list_is_a_visit_of_the_tab()
    {
        var loader = new Loader<EvidenceTabRequest, EvidenceTabDto>(new EvidenceTabDto(new EvidenceTab([], []), [], null));

        var view = await new EvidenceProjectTab(loader).LoadAsync(Context(null), CancellationToken.None);

        Assert.Equal("_EvidenceTab", view!.Partial);
        Assert.Null(view.Visit);
        Assert.IsType<EvidenceTabViewModel>(view.Model);
    }

    // US-219: the access log names the piece and where it is
    [Fact]
    public void The_visits_title_names_the_piece_and_its_place()
    {
        var area = Domain.Projects.Project.CreateOrganisationArea(Guid.NewGuid());

        Assert.Equal("Evidence: Access policy (Acme Portal)", EvidenceProjectTab.VisitTitle(Project(), "Access policy"));
        Assert.Equal("Evidence: Access policy (Organisation)", EvidenceProjectTab.VisitTitle(area, "Access policy"));
    }

    // ---------------------------------------------------------- The Link page (R1, R3)

    [Fact]
    public void Without_frameworks_there_is_a_tab_but_no_page()
    {
        var (found, page) = LinkProjectTab.PageFrom(new LinkTabDto(new ProjectCompliance([], []), []), Context(null));

        Assert.True(found);
        Assert.Null(page);
    }

    [Fact]
    public void Without_a_requirement_the_first_one_shown_is_chosen()
    {
        var policy = Framework(Policy, "SP-1", "SP-2");

        var (found, page) = LinkProjectTab.PageFrom(new LinkTabDto(new ProjectCompliance([policy], []), []), Context(null, query: "?show=all"));

        Assert.True(found);
        Assert.Equal("SP-1", page!.Chosen!.Requirement.Code);
    }

    [Fact]
    public void The_requirement_in_the_address_is_chosen_whatever_its_case()
    {
        var policy = Framework(Policy, "SP-1", "SP-2");

        var (found, page) = LinkProjectTab.PageFrom(new LinkTabDto(new ProjectCompliance([policy], []), []), Context("security-policy", "sp-2"));

        Assert.True(found);
        Assert.Equal("SP-2", page!.Chosen!.Requirement.Code);
    }

    [Theory]
    [InlineData("unknown-framework", null)]
    [InlineData("security-policy", "SP-99")]
    [InlineData(null, "SP-99")]
    public void An_unknown_framework_or_requirement_is_not_found(string? sub, string? req)
    {
        var policy = Framework(Policy, "SP-1");

        var (found, _) = LinkProjectTab.PageFrom(new LinkTabDto(new ProjectCompliance([policy], []), []), Context(sub, req));

        Assert.False(found);
    }

    [Fact]
    public async Task The_Link_tab_is_not_found_when_its_loader_finds_nothing()
        => Assert.Null(await new LinkProjectTab(new Loader<LinkTabRequest, LinkTabDto>(null)).LoadAsync(Context(null), CancellationToken.None));
}
