using ComplianceTracker.Application.Compliance;
using ComplianceTracker.Application.Projects.Tabs;
using ComplianceTracker.Application.Reports;
using ComplianceTracker.Domain.Projects;

namespace ComplianceTracker.Web.Models
{
    // US-234: the Reports tab (US-050, US-129, US-178, US-182), on a project and in the organisation area
    public class ReportsProjectTab : IProjectTab
    {
        private readonly IProjectTabLoader<ReportsTabRequest, ReportsTabDto> _loader;

        public ReportsProjectTab(IProjectTabLoader<ReportsTabRequest, ReportsTabDto> loader)
        {
            _loader = loader;
        }

        public string Slug => ProjectTabs.Reports;
        public ProjectTabAreas Areas => ProjectTabAreas.Both;

        public async Task<ProjectTabView?> LoadAsync(ProjectTabContext context, CancellationToken cancellationToken)
            => await _loader.LoadAsync(context.Shell.Project.Id, RequestFrom(context), cancellationToken) is { } tab
                ? new ProjectTabView("_ReportsTab", new ReportsTabViewModel(context.Shell, tab))
                : null;

        // US-178: ?check=1 checks the audit package for the frameworks ticked (?frameworks=cra&frameworks=nis2; an empty
        // one is none, and none is all)
        public static ReportsTabRequest RequestFrom(ProjectTabContext context)
            => new(
                context.Value("check") == "1",
                context.Query.TryGetValue("frameworks", out var frameworks)
                    ? frameworks.Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => f!).ToList()
                    : null,
                context.Shell.Project.IsOrganisationArea);
    }

    // US-234: the model of _ReportsTab.cshtml
    public record ReportsTabViewModel(ProjectShellView Shell, ReportsTabDto Tab)
    {
        public Project Project => Shell.Project;
        public ProjectCompliance Compliance => Tab.Compliance;
        public IReadOnlyList<LockedReport> LockedReports => Tab.LockedReports;
        public IReadOnlyDictionary<Guid, SigningView> Signings => Tab.Signings;
        public StatusTextsView? StatusTexts => Tab.StatusTexts;
        public PackageReadiness? AuditReadiness => Tab.Readiness;
        public IReadOnlyList<Domain.Organizations.AuditorGrant> AuditorGrants => Tab.AuditorGrants;
        public bool HasIso27001 => Tab.HasIso27001;
        public DateTime Now => Tab.Now;
    }
}
