using ComplianceTracker.Application.ActivityLog;
using ComplianceTracker.Application.Organizations;
using ComplianceTracker.Application.Projects;
using ComplianceTracker.Application.Projects.Tabs;
using ComplianceTracker.Application.Security;
using ComplianceTracker.Domain.Frameworks;
using ComplianceTracker.Domain.Organizations;
using ComplianceTracker.Domain.Projects;
using ComplianceTracker.Domain.Security;

namespace ComplianceTracker.Web.Models
{
    // US-230: the small tabs of the project page. Each reads its address, calls its loader and names its partial.

    // ---------------------------------------------------------- Activity (US-022 R5, US-101)

    public class ActivityProjectTab : IProjectTab
    {
        private readonly IProjectTabLoader<ActivityTabRequest, ActivityTabDto> _loader;

        public ActivityProjectTab(IProjectTabLoader<ActivityTabRequest, ActivityTabDto> loader)
        {
            _loader = loader;
        }

        public string Slug => ProjectTabs.Activity;
        public ProjectTabAreas Areas => ProjectTabAreas.Both;

        public async Task<ProjectTabView?> LoadAsync(ProjectTabContext context, CancellationToken cancellationToken)
        {
            var (query, ignored) = QueryFrom(context);
            return await _loader.LoadAsync(context.Shell.Project.Id, new ActivityTabRequest(query), cancellationToken) is { } tab
                ? new ProjectTabView("_ActivityTab", new ActivityTabViewModel(context.Shell, tab.Page, query, ignored))
                : null;
        }

        // US-101 R9: the search, filters, sorting and page in the address; what cannot be read is ignored and said so
        public static (ActivityLogQuery Query, IReadOnlyList<string> Ignored) QueryFrom(ProjectTabContext context)
            => ActivityFilters.Parse(
                context.Value("q"), context.Value("from"), context.Value("to"), context.Value("group"), context.Value("user"),
                context.Value("sort"), context.Value("page"),
                context.Query.TryGetValue("hide", out var hide) ? hide.OfType<string>().ToList() : null);
    }

    public record ActivityTabViewModel(ProjectShellView Shell, ActivityLogPage ActivityPage, ActivityLogQuery ActivityQuery, IReadOnlyList<string> ActivityIgnored)
    {
        public Project Project => Shell.Project;
        public Organization Organization => Shell.Organization;
    }

    // ---------------------------------------------------------- Suggestions (US-119)

    public class SuggestionsProjectTab : IProjectTab
    {
        private readonly IProjectTabLoader<SuggestionsTabRequest, SuggestionsTabDto> _loader;

        public SuggestionsProjectTab(IProjectTabLoader<SuggestionsTabRequest, SuggestionsTabDto> loader)
        {
            _loader = loader;
        }

        public string Slug => ProjectTabs.Suggestions;
        public ProjectTabAreas Areas => ProjectTabAreas.Project;

        public async Task<ProjectTabView?> LoadAsync(ProjectTabContext context, CancellationToken cancellationToken)
            => await _loader.LoadAsync(context.Shell.Project.Id, new SuggestionsTabRequest(), cancellationToken) is { } tab
                ? new ProjectTabView("_SuggestionsTab", new SuggestionsTabViewModel(context.Shell, tab.Gaps, context.Sub))
                : null;
    }

    // Sub: "all" shows every gap of a long list (#52, LightLists)
    public record SuggestionsTabViewModel(ProjectShellView Shell, GapsView Gaps, string? Sub)
    {
        public Project Project => Shell.Project;
    }

    // ---------------------------------------------------------- Frameworks (US-011, US-022 R3, US-164)

    public class FrameworksProjectTab : IProjectTab
    {
        private readonly IProjectTabLoader<FrameworksTabRequest, FrameworksTabDto> _loader;

        public FrameworksProjectTab(IProjectTabLoader<FrameworksTabRequest, FrameworksTabDto> loader)
        {
            _loader = loader;
        }

        public string Slug => ProjectTabs.Frameworks;
        public ProjectTabAreas Areas => ProjectTabAreas.Both;

        public async Task<ProjectTabView?> LoadAsync(ProjectTabContext context, CancellationToken cancellationToken)
            => await _loader.LoadAsync(context.Shell.Project.Id, new FrameworksTabRequest(), cancellationToken) is { } tab
                ? new ProjectTabView("_FrameworksTab", new FrameworksTabViewModel(context.Shell, tab))
                : null;
    }

    public record FrameworksTabViewModel(ProjectShellView Shell, FrameworksTabDto Tab)
    {
        public Project Project => Shell.Project;
        public DateOnly Today => Tab.Today;
        public IReadOnlyList<ProjectFrameworkRow> Frameworks { get; } = FrameworkChoices.Rows(Shell.Project, Tab.Available, Tab.Today);
        public IEnumerable<Framework> CanBeAdded => FrameworkChoices.CanBeAdded(Project, Tab.Available, Today);
        public IEnumerable<Framework> CanBeSwitchedOnAndAdded => FrameworkChoices.CanBeSwitchedOnAndAdded(Project, Tab.NotSwitchedOn, Today);

        // US-022 R4: who added a framework; "System" for what the tracker did by itself (US-018 R6)
        public string NameOf(Guid? userId)
            => userId is null ? "System" : Shell.Organization.Users.FirstOrDefault(u => u.Id == userId)?.Name ?? "Unknown";
    }

    // ---------------------------------------------------------- NIS2 scope (US-142), only in the organisation area

    public class Nis2ScopeProjectTab : IProjectTab
    {
        private readonly IProjectTabLoader<Nis2ScopeTabRequest, Nis2ScopeTabDto> _loader;

        public Nis2ScopeProjectTab(IProjectTabLoader<Nis2ScopeTabRequest, Nis2ScopeTabDto> loader)
        {
            _loader = loader;
        }

        public string Slug => ProjectTabs.Nis2Scope;
        public ProjectTabAreas Areas => ProjectTabAreas.OrganisationArea; // R4

        public async Task<ProjectTabView?> LoadAsync(ProjectTabContext context, CancellationToken cancellationToken)
            => context.Shell.Project.IsOrganisationArea
               && await _loader.LoadAsync(context.Shell.Project.Id, new Nis2ScopeTabRequest(), cancellationToken) is { } tab
                ? new ProjectTabView("_Nis2ScopeTab", new Nis2ScopeTabViewModel(context.Shell, tab.Area))
                : null;
    }

    public record Nis2ScopeTabViewModel(ProjectShellView Shell, OrganisationAreaView OrganisationArea)
    {
        public Project Project => Shell.Project;
        public Organization Organization => Shell.Organization;
        public Nis2ToggleModel Toggle => new(Project, Shell.Tab, OrganisationArea);
    }

    // US-142: the model of _Nis2Toggle.cshtml, on the area's Overview and its NIS2 scope tab; Tab is the page to go back to
    public record Nis2ToggleModel(Project Project, string Tab, OrganisationAreaView Area);

    // ---------------------------------------------------------- Security events (US-073, US-128)

    public class SecurityEventsProjectTab : IProjectTab
    {
        private readonly IProjectTabLoader<SecurityEventsTabRequest, SecurityEventsTabDto> _loader;

        public SecurityEventsProjectTab(IProjectTabLoader<SecurityEventsTabRequest, SecurityEventsTabDto> loader)
        {
            _loader = loader;
        }

        public string Slug => ProjectTabs.SecurityEvents;
        public ProjectTabAreas Areas => ProjectTabAreas.Project;

        public async Task<ProjectTabView?> LoadAsync(ProjectTabContext context, CancellationToken cancellationToken)
            => await _loader.LoadAsync(context.Shell.Project.Id, new SecurityEventsTabRequest(), cancellationToken) is { } tab
                ? new ProjectTabView("_SecurityEventsTab", new SecurityEventsTabViewModel(context.Shell, tab))
                : null;
    }

    public record SecurityEventsTabViewModel(ProjectShellView Shell, SecurityEventsTabDto Tab)
    {
        public Project Project => Shell.Project;
        public IReadOnlyList<SecurityEvent> SecurityEvents => Tab.Events;
        public SuggestionOverview? EventSuggestions => Tab.Suggestions;
        public DateTime Now => Tab.Now;
    }
}
