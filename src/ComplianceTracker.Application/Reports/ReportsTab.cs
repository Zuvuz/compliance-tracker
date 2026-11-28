using ComplianceTracker.Application.Compliance;
using ComplianceTracker.Application.Organizations;
using ComplianceTracker.Application.Projects.Tabs;
using ComplianceTracker.Domain.Organizations;

namespace ComplianceTracker.Application.Reports
{
    // US-234: the Reports tab. Check: the member asked for the audit package's check (US-178, ?check=1) for these
    // frameworks (slugs; none is all). OrganisationArea: the area's tab also offers the Statement of Applicability (US-053).
    public record ReportsTabRequest(bool Check = false, IReadOnlyList<string>? Frameworks = null, bool OrganisationArea = false);

    // US-234: what the Reports tab shows: the requirements (which reports can be made, US-129), the locked reports and
    // their signatures (US-050, US-132), the management report's texts (US-040), the check (US-178, null unless asked
    // for), the auditors given access (US-182) and whether the organisation has ISO/IEC 27001 (US-053)
    public record ReportsTabDto(
        ProjectCompliance Compliance,
        IReadOnlyList<LockedReport> LockedReports,
        IReadOnlyDictionary<Guid, SigningView> Signings,
        StatusTextsView? StatusTexts,
        PackageReadiness? Readiness,
        IReadOnlyList<AuditorGrant> AuditorGrants,
        bool HasIso27001,
        DateTime Now);

    public class ReportsTabLoader : IProjectTabLoader<ReportsTabRequest, ReportsTabDto>
    {
        private readonly ComplianceQueries _compliance;
        private readonly ReportService _reports;
        private readonly ReportSigningService _signing;
        private readonly StatusReportService _statusTexts;
        private readonly AuditReadinessService _readiness;
        private readonly AuditorAccessService _auditors;
        private readonly StatementOfApplicabilityQueries _soa;
        private readonly TimeProvider _clock;

        public ReportsTabLoader(
            ComplianceQueries compliance, ReportService reports, ReportSigningService signing, StatusReportService statusTexts,
            AuditReadinessService readiness, AuditorAccessService auditors, StatementOfApplicabilityQueries soa, TimeProvider clock)
        {
            _compliance = compliance;
            _reports = reports;
            _signing = signing;
            _statusTexts = statusTexts;
            _readiness = readiness;
            _auditors = auditors;
            _soa = soa;
            _clock = clock;
        }

        // Null for another organisation's project
        public async Task<ReportsTabDto?> LoadAsync(Guid projectId, ReportsTabRequest request, CancellationToken cancellationToken = default)
        {
            if (await _compliance.ForProjectAsync(projectId, cancellationToken) is not { } compliance)
            {
                return null;
            }

            var locked = await _reports.ForProjectAsync(projectId, cancellationToken);
            return new ReportsTabDto(
                compliance,
                locked,
                // The signatures in one query, and none without locked reports
                locked.Count > 0
                    ? await _signing.ForSnapshotsAsync(locked.Select(r => r.Snapshot.Id).ToList(), cancellationToken)
                    : new Dictionary<Guid, SigningView>(),
                await _statusTexts.ForProjectAsync(projectId, cancellationToken),
                // R4: only when asked for
                request.Check ? await _readiness.CheckAsync(projectId, request.Frameworks, cancellationToken) : null,
                await _auditors.ForProjectAsync(projectId, cancellationToken),
                request.OrganisationArea && await _soa.ForOrganizationAsync(cancellationToken) is not null,
                _clock.GetUtcNow().UtcDateTime);
        }
    }
}
