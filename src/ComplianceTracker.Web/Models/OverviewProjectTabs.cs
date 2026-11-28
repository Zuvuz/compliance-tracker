using ComplianceTracker.Application.Approvals;
using ComplianceTracker.Application.Audits;
using ComplianceTracker.Application.Compliance;
using ComplianceTracker.Application.Organizations;
using ComplianceTracker.Application.Projects;
using ComplianceTracker.Application.Projects.Tabs;
using ComplianceTracker.Application.Risks;
using ComplianceTracker.Application.Scanning;
using ComplianceTracker.Application.Security;
using ComplianceTracker.Domain.ActivityLog;
using ComplianceTracker.Domain.Organizations;
using ComplianceTracker.Domain.Projects;
using ComplianceTracker.Domain.Risks;
using ComplianceTracker.Domain.Security;
using ComplianceTracker.Domain.WorkItems;

namespace ComplianceTracker.Web.Models
{
    // US-235 R4: a project's Overview and the organisation area's Overview share the slug, one handler per page

    public class OverviewProjectTab : IProjectTab
    {
        private readonly IProjectTabLoader<OverviewTabRequest, OverviewTabDto> _loader;

        public OverviewProjectTab(IProjectTabLoader<OverviewTabRequest, OverviewTabDto> loader)
        {
            _loader = loader;
        }

        public string Slug => ProjectTabs.Overview;
        public ProjectTabAreas Areas => ProjectTabAreas.Project;

        public async Task<ProjectTabView?> LoadAsync(ProjectTabContext context, CancellationToken cancellationToken)
            => await _loader.LoadAsync(context.Shell.Project.Id, new OverviewTabRequest(), cancellationToken) is { } tab
                ? new ProjectTabView("_OverviewTab", new OverviewTabViewModel(context.Shell, tab))
                : null;
    }

    // US-235: the model of _OverviewTab.cshtml
    public record OverviewTabViewModel(ProjectShellView Shell, OverviewTabDto Tab)
    {
        public Project Project => Shell.Project;
        public Organization Organization => Shell.Organization;
        public AuditOverview? Audits => Shell.Audits; // US-134
        public IReadOnlyList<WorkItem> WorkItems => Tab.WorkItems;
        public IReadOnlyList<ActivityLogEntry> Activity => Tab.Activity;
        public ProjectCompliance Compliance => Tab.Compliance;
        public IReadOnlyList<Risk> AllRisks => Tab.Risks;
        public IReadOnlyDictionary<Guid, RiskBacking> RiskBacking => Tab.RiskBacking;
        public IReadOnlyList<RegulationClassification> Classifications => Tab.Classifications;
        public IReadOnlyList<SecurityEvent> SecurityEvents => Tab.SecurityEvents;
        public SuggestionOverview? EventSuggestions => Tab.EventSuggestions;
        public ScanOverview? Scans => Tab.Scans;
        public IReadOnlyList<ApprovalView> Approvals => Tab.Approvals;
        public IReadOnlyList<OrganisationDocument> DocumentsDue => Tab.DocumentsDue;
        public int DocumentSuggestionsWaiting => Tab.DocumentSuggestionsWaiting;
        public IReadOnlyList<string> WaitingForSignature => Tab.WaitingForSignature;
        public PhaseGate? NextGate => Tab.NextGate;
        public PhaseChecklistView? Checklist => Tab.Checklist;
        public int DoneNotMeeting => Tab.DoneNotMeeting;
        public IReadOnlyList<(Guid Id, string Title)> ChecklistEvidence => Tab.ChecklistEvidence;
        public DateTime Now => Tab.Now;

        // The project's frameworks, in alphabetical order
        public IReadOnlyList<ProjectFrameworkRow> Frameworks { get; } = FrameworkChoices.Rows(Shell.Project, Tab.AvailableFrameworks, Tab.Today);

        // The name of a member, or "System" for what the tracker did by itself (US-018 R6)
        public string NameOf(Guid? userId)
            => userId is null ? "System" : Organization.Users.FirstOrDefault(u => u.Id == userId)?.Name ?? "Unknown";

        // US-022 R3, e.g. "2 frameworks, 1 not on newest version"
        public string FrameworkSummary
        {
            get
            {
                if (Frameworks.Count == 0)
                {
                    return "No frameworks yet";
                }

                var outdated = Frameworks.Count(f => f.NewerVersionExists);
                return $"{Frameworks.Count} framework{(Frameworks.Count == 1 ? "" : "s")}, {outdated} not on newest version";
            }
        }

        public string WorkItemSummary
            => WorkItems.Count == 0
                ? "No user stories yet"
                : $"{WorkItems.Count} user stor{(WorkItems.Count == 1 ? "y" : "ies")}, {WorkItems.Count(w => w.State == WorkItemState.Open)} open";
    }

    public class OrganisationOverviewProjectTab : IProjectTab
    {
        private readonly IProjectTabLoader<OrganisationOverviewTabRequest, OrganisationOverviewTabDto> _loader;

        public OrganisationOverviewProjectTab(IProjectTabLoader<OrganisationOverviewTabRequest, OrganisationOverviewTabDto> loader)
        {
            _loader = loader;
        }

        public string Slug => ProjectTabs.Overview;
        public ProjectTabAreas Areas => ProjectTabAreas.OrganisationArea;

        public async Task<ProjectTabView?> LoadAsync(ProjectTabContext context, CancellationToken cancellationToken)
            => await _loader.LoadAsync(context.Shell.Project.Id, new OrganisationOverviewTabRequest(), cancellationToken) is { } tab
                ? new ProjectTabView("_OrganisationOverviewTab", new OrganisationOverviewTabViewModel(context.Shell, tab.Compliance, tab.Area))
                : null;
    }

    // US-235: the model of _OrganisationOverviewTab.cshtml
    public record OrganisationOverviewTabViewModel(ProjectShellView Shell, ProjectCompliance Compliance, OrganisationAreaView OrganisationArea)
    {
        public Project Project => Shell.Project;
        public Nis2ToggleModel Toggle => new(Project, Shell.Tab, OrganisationArea);
    }
}
