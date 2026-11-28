using ComplianceTracker.Application.Projects.Tabs;
using ComplianceTracker.Domain.Organizations;
using ComplianceTracker.Domain.Projects;
using ComplianceTracker.Domain.Users;
using ComplianceTracker.Web.Models;
using Microsoft.AspNetCore.Http;

namespace ComplianceTracker.UnitTests.Web;

// Edge-case unit tests of US-233: the Scans and Product requirements tabs' addresses. Arrange / Act / Assert.
public class ScansAndRequirementsTabsTests
{
    private static readonly Organization Acme = Organization.Create("Acme ApS", "12345678", Sector.DigitalInfrastructure, OrganizationSize.Small, new UserIdentity("anna-sub", "Anna", "anna@acme.test"));

    private static Project Portal() => Project.Create(Acme.Id, "Acme Portal", null, "A customer portal", null, LifecyclePhase.Planning);

    private static ProjectTabContext Context(string query, string tab)
        => new(new ProjectShellView(Portal(), Acme, tab, null), null, null,
            new QueryCollection(Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(query)));

    private sealed class Loader<TRequest, TResult>(TResult? result) : IProjectTabLoader<TRequest, TResult> where TResult : class
    {
        public List<TRequest> Requests { get; } = [];

        public Task<TResult?> LoadAsync(Guid projectId, TRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(result);
        }
    }

    [Theory]
    [InlineData("?sbom=1.2.0", "1.2.0")]
    [InlineData("?sbom=", null)]
    [InlineData("", null)]
    public async Task The_SBOM_version_comes_from_the_address_and_none_is_the_newest(string query, string? expected)
    {
        var loader = new Loader<ScansTabRequest, ScansTabDto>(null);

        await new ScansProjectTab(loader).LoadAsync(Context(query, ProjectTabs.Scans), CancellationToken.None);

        Assert.Equal([new ScansTabRequest(expected)], loader.Requests);
    }

    [Fact]
    public async Task Scans_and_product_requirements_are_not_found_when_their_loader_finds_nothing()
    {
        Assert.Null(await new ScansProjectTab(new Loader<ScansTabRequest, ScansTabDto>(null))
            .LoadAsync(Context("", ProjectTabs.Scans), CancellationToken.None));
        Assert.Null(await new ProductRequirementsProjectTab(new Loader<ProductRequirementsTabRequest, ProductRequirementsTabDto>(null))
            .LoadAsync(Context("", ProjectTabs.ProductRequirements), CancellationToken.None));
    }

    // US-107 R3: the organisation's GitHub Projects are read only while one is still to be chosen
    [Fact]
    public void A_project_without_GitHub_does_not_ask_for_GitHub_Projects()
        => Assert.Equal(new ProductRequirementsTabRequest(false), ProductRequirementsProjectTab.RequestFrom(Portal()));

    [Fact]
    public void Both_tabs_exist_only_on_a_project()
    {
        Assert.Equal(ProjectTabAreas.Project, new ScansProjectTab(new Loader<ScansTabRequest, ScansTabDto>(null)).Areas);
        Assert.Equal(ProjectTabAreas.Project, new ProductRequirementsProjectTab(new Loader<ProductRequirementsTabRequest, ProductRequirementsTabDto>(null)).Areas);
    }
}
