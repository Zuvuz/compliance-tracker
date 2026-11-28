using ComplianceTracker.Application.Compliance;
using ComplianceTracker.Application.Scanning;
using ComplianceTracker.Application.WorkItems;
using ComplianceTracker.Domain.WorkItems;

namespace ComplianceTracker.Application.Projects.Tabs
{
    // US-233: the Scans tab (US-078, US-079); Sbom is the SBOM version chosen in the address, null for the newest
    public record ScansTabRequest(string? Sbom = null);

    // The requirements (a finding's requirement, US-078), the scans and the SBOMs
    public record ScansTabDto(ProjectCompliance Compliance, ScanOverview? Scans, SbomOverview? Sboms);

    public class ScansTabLoader : IProjectTabLoader<ScansTabRequest, ScansTabDto>
    {
        private readonly ComplianceQueries _compliance;
        private readonly ScanService _scans;
        private readonly SbomService _sboms;

        public ScansTabLoader(ComplianceQueries compliance, ScanService scans, SbomService sboms)
        {
            _compliance = compliance;
            _scans = scans;
            _sboms = sboms;
        }

        // Null for another organisation's project
        public async Task<ScansTabDto?> LoadAsync(Guid projectId, ScansTabRequest request, CancellationToken cancellationToken = default)
            => await _compliance.ForProjectAsync(projectId, cancellationToken) is { } compliance
                ? new ScansTabDto(
                    compliance,
                    await _scans.ForProjectAsync(projectId, cancellationToken),
                    await _sboms.ForProjectAsync(projectId, request.Sbom, cancellationToken))
                : null;
    }

    // US-233: the Product requirements tab (US-018, US-032, US-104). ChooseGitHubProject: the project is linked to GitHub
    // and a GitHub Project still has to be chosen (US-107 R3), so the organisation's Projects are read.
    public record ProductRequirementsTabRequest(bool ChooseGitHubProject = false);

    public record ProductRequirementsTabDto(
        IReadOnlyList<WorkItem> WorkItems,
        ProjectCompliance Compliance,
        IReadOnlyList<RequirementDocument> Documents,
        IReadOnlyList<GitHubProjectInfo> GitHubProjectChoices);

    public class ProductRequirementsTabLoader : IProjectTabLoader<ProductRequirementsTabRequest, ProductRequirementsTabDto>
    {
        private readonly WorkItemQueries _workItems;
        private readonly ComplianceQueries _compliance;
        private readonly WorkItemSyncService _sync;

        public ProductRequirementsTabLoader(WorkItemQueries workItems, ComplianceQueries compliance, WorkItemSyncService sync)
        {
            _workItems = workItems;
            _compliance = compliance;
            _sync = sync;
        }

        // Null for another organisation's project
        public async Task<ProductRequirementsTabDto?> LoadAsync(Guid projectId, ProductRequirementsTabRequest request, CancellationToken cancellationToken = default)
        {
            if (await _workItems.ListAsync(projectId, cancellationToken) is not { } workItems
                || await _compliance.ForProjectAsync(projectId, cancellationToken) is not { } compliance)
            {
                return null;
            }

            return new ProductRequirementsTabDto(
                workItems,
                compliance,
                await _workItems.DocumentsAsync(projectId, cancellationToken),
                request.ChooseGitHubProject ? await _sync.ProjectsToChooseAsync(projectId, cancellationToken) : []);
        }
    }
}
