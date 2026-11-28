using ComplianceTracker.Application.Compliance;
using ComplianceTracker.Application.Projects.Tabs;
using ComplianceTracker.Domain.ActivityLog;
using ComplianceTracker.Domain.Projects;
using ComplianceTracker.Domain.WorkItems;

namespace ComplianceTracker.Web.Models
{
    // US-231: the Evidence tab (US-059) and one piece of evidence on its own address (US-154), on a project and in the
    // organisation area. Opening a piece is a visit of the piece, not of the tab (US-219 R1).
    public class EvidenceProjectTab : IProjectTab
    {
        private readonly IProjectTabLoader<EvidenceTabRequest, EvidenceTabDto> _loader;

        public EvidenceProjectTab(IProjectTabLoader<EvidenceTabRequest, EvidenceTabDto> loader)
        {
            _loader = loader;
        }

        public string Slug => ProjectTabs.Evidence;
        public ProjectTabAreas Areas => ProjectTabAreas.Both;

        public async Task<ProjectTabView?> LoadAsync(ProjectTabContext context, CancellationToken cancellationToken)
        {
            if (RequestFrom(context.Sub) is not { } request
                || await _loader.LoadAsync(context.Shell.Project.Id, request, cancellationToken) is not { } tab)
            {
                return null;
            }

            var model = new EvidenceTabViewModel(context.Shell, tab, context.Sub);
            return tab.Opened is { } opened
                ? new ProjectTabView("_EvidenceTab", model, new ProjectTabVisit(VisitKind.Evidence, opened.Evidence.Id, VisitTitle(context.Shell.Project, opened.Evidence.Title)))
                : new ProjectTabView("_EvidenceTab", model);
        }

        // US-154: the list, or the piece whose id is the sub-page; anything else is not found (null)
        public static EvidenceTabRequest? RequestFrom(string? sub)
            => sub is null ? new EvidenceTabRequest()
                : Guid.TryParse(sub, out var piece) ? new EvidenceTabRequest(piece)
                : null;

        // US-219: the access log's title of the piece, with the place it is in
        public static string VisitTitle(Project project, string title)
            => $"Evidence: {title} ({(project.IsOrganisationArea ? "Organisation" : project.Name)})";
    }

    // US-231: the model of _EvidenceTab.cshtml
    public record EvidenceTabViewModel(ProjectShellView Shell, EvidenceTabDto Tab, string? Sub)
    {
        public Project Project => Shell.Project;
        public EvidenceTab EvidenceTab => Tab.Tab;
        public IReadOnlyList<WorkItem> WorkItems => Tab.WorkItems;
    }

    // US-231: the Link page (US-220), on a project and in the organisation area
    public class LinkProjectTab : IProjectTab
    {
        private readonly IProjectTabLoader<LinkTabRequest, LinkTabDto> _loader;

        public LinkProjectTab(IProjectTabLoader<LinkTabRequest, LinkTabDto> loader)
        {
            _loader = loader;
        }

        public string Slug => ProjectTabs.Link;
        public ProjectTabAreas Areas => ProjectTabAreas.Both;

        public async Task<ProjectTabView?> LoadAsync(ProjectTabContext context, CancellationToken cancellationToken)
            => await _loader.LoadAsync(context.Shell.Project.Id, new LinkTabRequest(), cancellationToken) is { } tab
               && PageFrom(tab, context) is var (found, page) && found
                ? new ProjectTabView("_LinkTab", new LinkTabViewModel(context.Shell, tab.Compliance, page))
                : null;

        // R1: the page from the address. Without frameworks there is no page, which the tab says (found, null). An unknown
        // framework or requirement is not found, like on the Compliance tab.
        public static (bool Found, LinkPage? Page) PageFrom(LinkTabDto tab, ProjectTabContext context)
        {
            if (tab.Compliance.Frameworks.Count == 0)
            {
                return (true, null);
            }

            var req = context.Req;
            var page = LinkPage.Build(tab.Compliance, tab.Evidence, context.Sub, req, context.Value("show"), context.Value("q"),
                context.Value("sq"), context.Value("eq"));
            return page is null || (RequirementPages.Clean(req) is not null && page.Chosen is null) ? (false, null) : (true, page);
        }
    }

    // US-231: the model of _LinkTab.cshtml; LinkPage is null when the project has no frameworks
    public record LinkTabViewModel(ProjectShellView Shell, ProjectCompliance Compliance, LinkPage? LinkPage)
    {
        public Project Project => Shell.Project;
    }
}
