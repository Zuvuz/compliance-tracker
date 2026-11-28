using ComplianceTracker.Application.Projects.Tabs;
using ComplianceTracker.Application.Reports;
using ComplianceTracker.Domain.Organizations;
using ComplianceTracker.Domain.Projects;
using ComplianceTracker.Domain.Users;
using ComplianceTracker.Web.Models;
using Microsoft.AspNetCore.Http;

namespace ComplianceTracker.UnitTests.Web;

// Edge-case unit tests of US-234: the Reports tab's address. Arrange / Act / Assert.
public class ReportsTabTests
{
    private static ProjectTabContext Context(string query, bool organisationArea = false)
    {
        var organization = Organization.Create("Acme ApS", "12345678", Sector.DigitalInfrastructure, OrganizationSize.Small, new UserIdentity("anna-sub", "Anna", "anna@acme.test"));
        var project = organisationArea
            ? Project.CreateOrganisationArea(organization.Id)
            : Project.Create(organization.Id, "Acme Portal", null, "A customer portal", null, LifecyclePhase.Planning);
        return new ProjectTabContext(new ProjectShellView(project, organization, ProjectTabs.Reports, null), null, null,
            new QueryCollection(Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(query)));
    }

    // R4: the check runs only when asked for
    [Theory]
    [InlineData("")]
    [InlineData("?check=0")]
    [InlineData("?check=yes")]
    [InlineData("?check=")]
    public void Without_check_1_nothing_is_checked(string query)
        => Assert.False(ReportsProjectTab.RequestFrom(Context(query)).Check);

    [Fact]
    public void Check_1_checks_the_frameworks_ticked()
    {
        var request = ReportsProjectTab.RequestFrom(Context("?check=1&frameworks=cra&frameworks=nis2"));

        Assert.True(request.Check);
        Assert.Equal(["cra", "nis2"], request.Frameworks!);
    }

    [Fact]
    public void No_frameworks_ticked_is_none_and_an_empty_one_is_left_out()
    {
        Assert.Null(ReportsProjectTab.RequestFrom(Context("?check=1")).Frameworks);
        Assert.Equal(["cra"], ReportsProjectTab.RequestFrom(Context("?check=1&frameworks=&frameworks=cra")).Frameworks!);
    }

    // US-053: only the organisation area offers the Statement of Applicability
    [Fact]
    public void Only_the_organisation_area_asks_for_the_statement_of_applicability()
    {
        Assert.False(ReportsProjectTab.RequestFrom(Context("")).OrganisationArea);
        Assert.True(ReportsProjectTab.RequestFrom(Context("", organisationArea: true)).OrganisationArea);
    }

    private sealed class NoProject : IProjectTabLoader<ReportsTabRequest, ReportsTabDto>
    {
        public Task<ReportsTabDto?> LoadAsync(Guid projectId, ReportsTabRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult<ReportsTabDto?>(null);
    }

    [Fact]
    public async Task Another_organisations_project_is_not_found()
        => Assert.Null(await new ReportsProjectTab(new NoProject()).LoadAsync(Context(""), CancellationToken.None));
}
