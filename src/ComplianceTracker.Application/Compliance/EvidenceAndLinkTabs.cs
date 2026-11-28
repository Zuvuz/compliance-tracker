using ComplianceTracker.Application.Projects.Tabs;
using ComplianceTracker.Application.WorkItems;
using ComplianceTracker.Domain.WorkItems;

namespace ComplianceTracker.Application.Compliance
{
    // US-231: the Evidence tab (US-059); Piece is the evidence opened on its own address (US-154), null for the list
    public record EvidenceTabRequest(Guid? Piece = null);

    // US-231: the project's evidence, its user stories (for linking a piece to a story, US-146) and the piece opened
    public record EvidenceTabDto(EvidenceTab Tab, IReadOnlyList<WorkItem> WorkItems, EvidenceRow? Opened);

    // US-231: the Link page (US-220) builds its three columns from the project's requirements and its evidence
    public record LinkTabRequest;

    // US-231: the requirements, and the evidence that is not expired, which the right column offers
    public record LinkTabDto(ProjectCompliance Compliance, IReadOnlyList<Domain.Mappings.Evidence> Evidence);

    public class EvidenceTabLoader : IProjectTabLoader<EvidenceTabRequest, EvidenceTabDto>
    {
        private readonly EvidenceQueries _evidence;
        private readonly WorkItemQueries _workItems;

        public EvidenceTabLoader(EvidenceQueries evidence, WorkItemQueries workItems)
        {
            _evidence = evidence;
            _workItems = workItems;
        }

        // Null for another organisation's project, and for a piece of evidence the project does not have (US-154)
        public async Task<EvidenceTabDto?> LoadAsync(Guid projectId, EvidenceTabRequest request, CancellationToken cancellationToken = default)
        {
            if (await _evidence.ForProjectAsync(projectId, cancellationToken) is not { } tab)
            {
                return null;
            }

            EvidenceRow? opened = null;
            if (request.Piece is { } piece && (opened = tab.Evidence.FirstOrDefault(e => e.Evidence.Id == piece)) is null)
            {
                return null;
            }

            return new EvidenceTabDto(tab, await _workItems.ListAsync(projectId, cancellationToken) ?? [], opened);
        }
    }

    public class LinkTabLoader : IProjectTabLoader<LinkTabRequest, LinkTabDto>
    {
        private readonly ComplianceQueries _compliance;
        private readonly EvidenceQueries _evidence;

        public LinkTabLoader(ComplianceQueries compliance, EvidenceQueries evidence)
        {
            _compliance = compliance;
            _evidence = evidence;
        }

        // Null for another organisation's project. The evidence is read only when there is a framework to link to.
        public async Task<LinkTabDto?> LoadAsync(Guid projectId, LinkTabRequest request, CancellationToken cancellationToken = default)
        {
            if (await _compliance.ForProjectAsync(projectId, cancellationToken) is not { } compliance)
            {
                return null;
            }

            if (compliance.Frameworks.Count == 0)
            {
                return new LinkTabDto(compliance, []);
            }

            // US-232: the evidence overview from the requirements already read, so they are read once
            var evidence = await _evidence.ForProjectAsync(projectId, compliance, cancellationToken);
            return new LinkTabDto(compliance, evidence?.Evidence.Where(e => !e.IsExpired).Select(e => e.Evidence).ToList() ?? []);
        }
    }
}
