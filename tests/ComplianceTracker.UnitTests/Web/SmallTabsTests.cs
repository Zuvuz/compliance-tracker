using ComplianceTracker.Application.Organizations;
using ComplianceTracker.Application.Projects.Tabs;
using ComplianceTracker.Domain.Organizations;
using ComplianceTracker.Domain.Projects;
using ComplianceTracker.Domain.Users;
using ComplianceTracker.Web.Models;
using Microsoft.AspNetCore.Http;

namespace ComplianceTracker.UnitTests.Web;

// Edge-case unit tests of US-230: the small tabs' addresses and where they exist. Arrange / Act / Assert.
public class SmallTabsTests
{
    private static readonly Organization Acme = Organization.Create("Acme ApS", "12345678", Sector.DigitalInfrastructure, OrganizationSize.Small, new UserIdentity("anna-sub", "Anna", "anna@acme.test"));

    private static ProjectTabContext Context(string query = "", bool organisationArea = false, string tab = ProjectTabs.Activity)
    {
        var project = organisationArea
            ? Project.CreateOrganisationArea(Acme.Id)
            : Project.Create(Acme.Id, "Acme Portal", null, "A customer portal", null, LifecyclePhase.Planning);
        return new ProjectTabContext(new ProjectShellView(project, Acme, tab, null), null, null,
            new QueryCollection(Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(query)));
    }

    private sealed class Loader<TRequest, TResult>(TResult? result) : IProjectTabLoader<TRequest, TResult> where TResult : class
    {
        public int Calls { get; private set; }

        public Task<TResult?> LoadAsync(Guid projectId, TRequest request, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(result);
        }
    }

    // ---------------------------------------------------------- Activity (US-101)

    [Fact]
    public void The_activity_search_and_page_come_from_the_address()
    {
        var (query, ignored) = ActivityProjectTab.QueryFrom(Context("?q=approved&page=2"));

        Assert.Equal("approved", query.Search);
        Assert.Equal(2, query.Page);
        Assert.Empty(ignored);
    }

    [Fact]
    public void An_activity_filter_that_cannot_be_read_is_ignored_and_said_so()
    {
        var (query, ignored) = ActivityProjectTab.QueryFrom(Context("?from=yesterday"));

        Assert.Null(query.From);
        Assert.NotEmpty(ignored);
    }

    [Fact]
    public void Without_filters_the_activity_is_the_first_page_of_everything()
    {
        var (query, ignored) = ActivityProjectTab.QueryFrom(Context());

        Assert.Equal(ActivityFilters.Parse(null, null, null, null, null, null, null).Query, query);
        Assert.Empty(ignored);
    }

    // ---------------------------------------------------------- NIS2 scope (R4)

    [Fact]
    public void NIS2_scope_is_a_tab_of_the_organisation_area_only()
    {
        var tab = new Nis2ScopeProjectTab(new Loader<Nis2ScopeTabRequest, Nis2ScopeTabDto>(null));

        Assert.Equal(ProjectTabAreas.OrganisationArea, tab.Areas);
    }

    [Fact]
    public async Task On_a_project_NIS2_scope_is_not_found_without_asking_the_loader()
    {
        var loader = new Loader<Nis2ScopeTabRequest, Nis2ScopeTabDto>(null);

        Assert.Null(await new Nis2ScopeProjectTab(loader).LoadAsync(Context(tab: ProjectTabs.Nis2Scope), CancellationToken.None));
        Assert.Equal(0, loader.Calls);
    }

    // ---------------------------------------------------------- Not found

    [Fact]
    public async Task Each_small_tab_is_not_found_when_its_loader_finds_nothing()
    {
        var context = Context();

        Assert.Null(await new ActivityProjectTab(new Loader<ActivityTabRequest, ActivityTabDto>(null)).LoadAsync(context, CancellationToken.None));
        Assert.Null(await new SuggestionsProjectTab(new Loader<SuggestionsTabRequest, SuggestionsTabDto>(null)).LoadAsync(context, CancellationToken.None));
        Assert.Null(await new FrameworksProjectTab(new Loader<FrameworksTabRequest, FrameworksTabDto>(null)).LoadAsync(context, CancellationToken.None));
        Assert.Null(await new SecurityEventsProjectTab(new Loader<SecurityEventsTabRequest, SecurityEventsTabDto>(null)).LoadAsync(context, CancellationToken.None));
    }

    // ---------------------------------------------------------- The Frameworks tab

    [Fact]
    public void A_project_without_frameworks_has_no_rows_and_nothing_to_add_from_an_empty_list()
    {
        var model = new FrameworksTabViewModel(Context(tab: ProjectTabs.Frameworks).Shell, new FrameworksTabDto([], [], new DateOnly(2026, 11, 28)));

        Assert.Empty(model.Frameworks);
        Assert.Empty(model.CanBeAdded);
        Assert.Empty(model.CanBeSwitchedOnAndAdded);
    }

    [Fact]
    public void Who_added_a_framework_is_named_and_the_tracker_itself_is_System()
    {
        var model = new FrameworksTabViewModel(Context(tab: ProjectTabs.Frameworks).Shell, new FrameworksTabDto([], [], new DateOnly(2026, 11, 28)));

        Assert.Equal("System", model.NameOf(null));
        Assert.Equal("Anna", model.NameOf(Acme.Users.First().Id));
        Assert.Equal("Unknown", model.NameOf(Guid.NewGuid()));
    }
}
