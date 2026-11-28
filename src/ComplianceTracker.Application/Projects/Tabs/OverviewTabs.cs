using ComplianceTracker.Application.Approvals;
using ComplianceTracker.Application.Common;
using ComplianceTracker.Application.Compliance;
using ComplianceTracker.Application.Frameworks;
using ComplianceTracker.Application.Organizations;
using ComplianceTracker.Application.Reports;
using ComplianceTracker.Application.Risks;
using ComplianceTracker.Application.Scanning;
using ComplianceTracker.Application.Security;
using ComplianceTracker.Application.WorkItems;
using ComplianceTracker.Domain.ActivityLog;
using ComplianceTracker.Domain.Frameworks;
using ComplianceTracker.Domain.Organizations;
using ComplianceTracker.Domain.Projects;
using ComplianceTracker.Domain.Risks;
using ComplianceTracker.Domain.Security;
using ComplianceTracker.Domain.WorkItems;

namespace ComplianceTracker.Application.Projects.Tabs
{
    // US-235: a project's Overview (US-022, US-048) and the organisation area's Overview (US-142). The project's loader
    // composes the Application services the Overview shows, not other tab loaders.
    public record OverviewTabRequest;

    // US-235: what a project's Overview shows: its frameworks and user stories (the summaries, US-022 R3), the latest log
    // entries (US-048 R5), the requirements, the risks and what stands behind them (US-048 R3, US-159), the classes
    // (US-026), security events and suggested ones (US-073, US-128), scans (US-078), approvals (US-135), documents due
    // (US-136), reports to sign (US-132), the next gate and the checklist (US-071, US-047), finished work that does not
    // meet the Definition of Done (US-109) and the evidence a checklist item can be proven with (#52)
    public record OverviewTabDto(
        IReadOnlyList<Framework> AvailableFrameworks,
        IReadOnlyList<WorkItem> WorkItems,
        IReadOnlyList<ActivityLogEntry> Activity,
        ProjectCompliance Compliance,
        IReadOnlyList<Risk> Risks,
        IReadOnlyDictionary<Guid, RiskBacking> RiskBacking,
        IReadOnlyList<RegulationClassification> Classifications,
        IReadOnlyList<SecurityEvent> SecurityEvents,
        SuggestionOverview? EventSuggestions,
        ScanOverview? Scans,
        IReadOnlyList<ApprovalView> Approvals,
        IReadOnlyList<OrganisationDocument> DocumentsDue,
        int DocumentSuggestionsWaiting,
        IReadOnlyList<string> WaitingForSignature,
        PhaseGate? NextGate,
        PhaseChecklistView? Checklist,
        int DoneNotMeeting,
        IReadOnlyList<(Guid Id, string Title)> ChecklistEvidence,
        DateOnly Today,
        DateTime Now);

    public class OverviewTabLoader : IProjectTabLoader<OverviewTabRequest, OverviewTabDto>
    {
        private readonly ProjectQueries _projects;
        private readonly FrameworkQueries _frameworks;
        private readonly WorkItemQueries _workItems;
        private readonly ComplianceQueries _compliance;
        private readonly RiskQueries _risks;
        private readonly ClassificationService _classifications;
        private readonly SecurityEventQueries _securityEvents;
        private readonly SecurityEventSuggestionService _eventSuggestions;
        private readonly ScanService _scans;
        private readonly ApprovalService _approvals;
        private readonly OrganisationDocumentService _documents;
        private readonly DocumentSuggestionService _documentSuggestions;
        private readonly ReportSigningService _signing;
        private readonly PhaseGates _phaseGates;
        private readonly DefinitionOfDoneService _done;
        private readonly IEvidenceRepository _evidence;
        private readonly CurrentMember _member;
        private readonly TimeProvider _clock;

        public OverviewTabLoader(
            ProjectQueries projects, FrameworkQueries frameworks, WorkItemQueries workItems, ComplianceQueries compliance,
            RiskQueries risks, ClassificationService classifications, SecurityEventQueries securityEvents,
            SecurityEventSuggestionService eventSuggestions, ScanService scans, ApprovalService approvals,
            OrganisationDocumentService documents, DocumentSuggestionService documentSuggestions, ReportSigningService signing,
            PhaseGates phaseGates, DefinitionOfDoneService done, IEvidenceRepository evidence, CurrentMember member,
            TimeProvider clock)
        {
            _projects = projects;
            _frameworks = frameworks;
            _workItems = workItems;
            _compliance = compliance;
            _risks = risks;
            _classifications = classifications;
            _securityEvents = securityEvents;
            _eventSuggestions = eventSuggestions;
            _scans = scans;
            _approvals = approvals;
            _documents = documents;
            _documentSuggestions = documentSuggestions;
            _signing = signing;
            _phaseGates = phaseGates;
            _done = done;
            _evidence = evidence;
            _member = member;
            _clock = clock;
        }

        // Null for another organisation's project
        public async Task<OverviewTabDto?> LoadAsync(Guid projectId, OverviewTabRequest request, CancellationToken cancellationToken = default)
        {
            if (await _compliance.ForProjectAsync(projectId, cancellationToken) is not { } compliance)
            {
                return null;
            }

            var risks = await _risks.ForProjectAsync(projectId, cancellationToken) ?? [];
            var (gate, checklist) = await _phaseGates.OverviewAsync(projectId, cancellationToken);
            return new OverviewTabDto(
                await _frameworks.ListAsync(cancellationToken),
                await _workItems.ListAsync(projectId, cancellationToken) ?? [],
                await _projects.ActivityAsync(projectId, cancellationToken),
                compliance,
                risks,
                // US-159: from the requirements already read
                RiskBackings.For(risks, ProjectLinks.From(compliance)),
                await _classifications.ForProjectAsync(projectId, cancellationToken) ?? [],
                await _securityEvents.ForProjectAsync(projectId, cancellationToken) ?? [],
                await _eventSuggestions.ForProjectAsync(projectId, cancellationToken),
                await _scans.ForProjectAsync(projectId, cancellationToken),
                await _approvals.ForProjectAsync(projectId, cancellationToken),
                await _documents.DueForReviewAsync(cancellationToken),
                // US-136 R2: only those who can decide are reminded
                await _member.CanAsync(Domain.Users.Permission.ManageFrameworks, cancellationToken)
                    ? await _documentSuggestions.PendingCountAsync(cancellationToken)
                    : 0,
                (await _signing.WaitingForMeAsync(cancellationToken)).Where(w => w.ProjectId == projectId).Select(w => w.Title).ToList(),
                gate,
                checklist,
                // US-109 R9: only when something is finished, so a project without finished work makes no more queries
                compliance.WorkItems.Any(w => w.IsFinished)
                    ? (await _done.AuditAsync(projectId, cancellationToken, compliance))?.FinishedNotMeeting ?? 0
                    : 0,
                // #52: one light query, only where an item is missing
                checklist is { Missing.Count: > 0 }
                    ? (await _evidence.ListActiveAsync(projectId, cancellationToken)).OrderBy(e => e.Title).Select(e => (e.Id, e.Title)).ToList()
                    : [],
                _clock.Today(),
                _clock.GetUtcNow().UtcDateTime);
        }
    }

    // US-235: the organisation area's Overview (US-142): its requirements and the NIS2 scope check
    public record OrganisationOverviewTabRequest;

    public record OrganisationOverviewTabDto(ProjectCompliance Compliance, OrganisationAreaView Area);

    public class OrganisationOverviewTabLoader : IProjectTabLoader<OrganisationOverviewTabRequest, OrganisationOverviewTabDto>
    {
        private readonly ComplianceQueries _compliance;
        private readonly OrganisationAreaService _area;

        public OrganisationOverviewTabLoader(ComplianceQueries compliance, OrganisationAreaService area)
        {
            _compliance = compliance;
            _area = area;
        }

        // Null for another organisation's area
        public async Task<OrganisationOverviewTabDto?> LoadAsync(Guid projectId, OrganisationOverviewTabRequest request, CancellationToken cancellationToken = default)
            => await _compliance.ForProjectAsync(projectId, cancellationToken) is { } compliance
                ? new OrganisationOverviewTabDto(compliance, await _area.ViewAsync(cancellationToken))
                : null;
    }
}
