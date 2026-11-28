using ComplianceTracker.Application.Compliance;
using ComplianceTracker.Application.Projects.Tabs;
using ComplianceTracker.Application.Scanning;
using ComplianceTracker.Application.WorkItems;
using ComplianceTracker.Domain.Projects;
using ComplianceTracker.Domain.WorkItems;

namespace ComplianceTracker.Web.Models
{
    // US-233: the Scans tab (US-078, US-079), on a project
    public class ScansProjectTab : IProjectTab
    {
        private readonly IProjectTabLoader<ScansTabRequest, ScansTabDto> _loader;

        public ScansProjectTab(IProjectTabLoader<ScansTabRequest, ScansTabDto> loader)
        {
            _loader = loader;
        }

        public string Slug => ProjectTabs.Scans;
        public ProjectTabAreas Areas => ProjectTabAreas.Project;

        public async Task<ProjectTabView?> LoadAsync(ProjectTabContext context, CancellationToken cancellationToken)
            => await _loader.LoadAsync(context.Shell.Project.Id, new ScansTabRequest(context.Value("sbom")), cancellationToken) is { } tab
                ? new ProjectTabView("_ScansTab", new ScansTabViewModel(context.Shell, tab, context.Value("q")))
                : null;
    }

    // SbomFilter: the search in the SBOM's components (?q=)
    public record ScansTabViewModel(ProjectShellView Shell, ScansTabDto Tab, string? SbomFilter)
    {
        public Project Project => Shell.Project;
        public ProjectCompliance Compliance => Tab.Compliance;
        public ScanOverview? Scans => Tab.Scans;
        public SbomOverview? Sboms => Tab.Sboms;
    }

    // US-233: the Product requirements tab (US-018, US-032, US-104), on a project. Its old address is redirected by the
    // page itself (US-104 R1).
    public class ProductRequirementsProjectTab : IProjectTab
    {
        private readonly IProjectTabLoader<ProductRequirementsTabRequest, ProductRequirementsTabDto> _loader;

        public ProductRequirementsProjectTab(IProjectTabLoader<ProductRequirementsTabRequest, ProductRequirementsTabDto> loader)
        {
            _loader = loader;
        }

        public string Slug => ProjectTabs.ProductRequirements;
        public ProjectTabAreas Areas => ProjectTabAreas.Project;

        public async Task<ProjectTabView?> LoadAsync(ProjectTabContext context, CancellationToken cancellationToken)
            => await _loader.LoadAsync(context.Shell.Project.Id, RequestFrom(context.Shell.Project), cancellationToken) is { } tab
                ? new ProjectTabView("_ProductRequirementsTab", new ProductRequirementsTabViewModel(context.Shell, tab))
                : null;

        // US-107 R3: the organisation's GitHub Projects, only while one is still to be chosen
        public static ProductRequirementsTabRequest RequestFrom(Project project)
            => new(project.GitHub is { NeedsProjectChoice: true });
    }

    public record ProductRequirementsTabViewModel(ProjectShellView Shell, ProductRequirementsTabDto Tab)
    {
        public Project Project => Shell.Project;
        public IReadOnlyList<WorkItem> WorkItems => Tab.WorkItems;
        public IReadOnlyList<RequirementDocument> Documents => Tab.Documents;
        public IReadOnlyList<GitHubProjectInfo> GitHubProjectChoices => Tab.GitHubProjectChoices;
        public WorkItemsViewModel WorkItemsSection => new(Project, WorkItems, Tab.Compliance, Documents);

        // The name of a member, or "System" for what the tracker did by itself (US-018 R6)
        public string NameOf(Guid? userId)
            => userId is null ? "System" : Shell.Organization.Users.FirstOrDefault(u => u.Id == userId)?.Name ?? "Unknown";
    }
}
