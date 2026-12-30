using ComplianceTracker.Application.ActivityLog;
using ComplianceTracker.Application.Common;
using ComplianceTracker.Application.Compliance;
using ComplianceTracker.Application.Frameworks;
using ComplianceTracker.Application.Organizations;
using ComplianceTracker.Application.Projects;
using ComplianceTracker.Application.Risks;
using ComplianceTracker.Application.Scanning;
using ComplianceTracker.Application.Security;
using ComplianceTracker.Domain.ActivityLog;
using ComplianceTracker.Domain.Common;
using ComplianceTracker.Domain.Reports;
using ComplianceTracker.Domain.Risks;
using ComplianceTracker.Domain.Users;

namespace ComplianceTracker.Application.Reports
{
    // Storage for locked reports (US-050, implemented in Infrastructure). Add only registers; IUnitOfWork saves.
    public interface IReportSnapshotRepository
    {
        // The project's locked reports, newest first
        Task<IReadOnlyList<ReportSnapshot>> ListAsync(Guid organizationId, Guid projectId, CancellationToken cancellationToken = default);

        Task<ReportSnapshot?> GetAsync(Guid organizationId, Guid snapshotId, CancellationToken cancellationToken = default);

        // R4: the organisation's snapshots with this fingerprint
        Task<IReadOnlyList<ReportSnapshot>> FindAsync(Guid organizationId, string sha256, CancellationToken cancellationToken = default);

        Task AddAsync(ReportSnapshot snapshot, byte[] content, CancellationToken cancellationToken = default);

        Task<byte[]?> GetContentAsync(Guid snapshotId, CancellationToken cancellationToken = default);
    }

    // A report file as it is made right now
    // Figures: US-141 R3, the management report's coverage per regulation as JSON, kept when it is locked
    public record ReportFile(string Kind, string Title, string FileName, string ContentType, byte[] Content, string? Figures = null);

    // US-131: makes the reports' PDFs. The download and the lock (US-050) use the same code, so a locked PDF is exactly the
    // report a member downloads. Null when the member's organisation does not own the project, or the report cannot be made.
    public class ReportFiles
    {
        private readonly ProjectQueries _projects;
        private readonly OrganizationQueries _organizations;
        private readonly ComplianceQueries _compliance;
        private readonly RiskQueries _risks;
        private readonly ScanService _scans;
        private readonly SecurityEventQueries _events;
        private readonly TechnicalDocumentationQueries _drafts;
        private readonly IPdfWriter _pdf;
        private readonly IReportSnapshotRepository _snapshots;
        private readonly ICurrentUser _currentUser;
        private readonly TimeProvider _clock;
        private readonly StatementOfApplicabilityQueries _soa;
        private readonly PhaseGates _gates; // US-194
        private readonly IStatusTextRepository _texts; // US-040

        public ReportFiles(
            ProjectQueries projects, OrganizationQueries organizations, ComplianceQueries compliance, RiskQueries risks, ScanService scans,
            SecurityEventQueries events, TechnicalDocumentationQueries drafts, IPdfWriter pdf, IReportSnapshotRepository snapshots,
            ICurrentUser currentUser, TimeProvider clock, StatementOfApplicabilityQueries soa, PhaseGates gates, IStatusTextRepository texts)
        {
            _texts = texts;
            _gates = gates;
            _soa = soa;
            _snapshots = snapshots;
            _projects = projects;
            _organizations = organizations;
            _compliance = compliance;
            _risks = risks;
            _scans = scans;
            _events = events;
            _drafts = drafts;
            _pdf = pdf;
            _currentUser = currentUser;
            _clock = clock;
        }

        // US-120: for one reader, for all regulations or one (sub is its slug)
        public async Task<(ReportDocument Document, ReportFile Pdf)?> TraceabilityAsync(
            Guid projectId, ReportAudience audience, string? sub, CancellationToken cancellationToken = default)
            => await TraceabilityAsync(projectId, audience, sub, inPackage: false, cancellationToken);

        // US-198: inPackage when the report is made for an audit package
        public async Task<(ReportDocument Document, ReportFile Pdf)?> TraceabilityAsync(
            Guid projectId, ReportAudience audience, string? sub, bool inPackage, CancellationToken cancellationToken = default)
        {
            if (await BuildTraceabilityAsync(projectId, audience, sub, inPackage, cancellationToken) is not { } built)
            {
                return null;
            }

            var (document, project, organization, frameworks, now) = built;
            var reader = audience.ToString().ToLowerInvariant();
            var name = $"traceability-{FrameworkSlugs.Slug(project.Name)}{(sub is null ? "" : "-" + sub)}-{reader}-{_clock.Today():yyyy-MM-dd}.pdf";
            var title = $"{document.Title} ({TraceabilityReport.Title(audience)}{(sub is null ? "" : ", " + string.Join(", ", frameworks.Select(f => FrameworkSlugs.Short(f.Framework.Name))))})";
            var header = new PdfHeader(organization.Name, project.Name, title, now, _currentUser.Identity.Name);
            return (document, new ReportFile($"traceability:{reader}:{sub ?? "all"}", title, name, "application/pdf", _pdf.FromReport(document, header),
                document.Figures is { } figures ? ManagementPriorities.FiguresJson(figures) : null));
        }

        // US-141: the report model only, for the Excel file, so Excel and PDF are made by the same code (R8)
        public async Task<ReportDocument?> TraceabilityDocumentAsync(
            Guid projectId, ReportAudience audience, string? sub, CancellationToken cancellationToken = default)
            => (await BuildTraceabilityAsync(projectId, audience, sub, inPackage: false, cancellationToken))?.Document;

        private async Task<(ReportDocument Document, Domain.Projects.Project Project, Domain.Organizations.Organization Organization,
            IReadOnlyList<FrameworkCompliance> Frameworks, DateTime Now)?> BuildTraceabilityAsync(
            Guid projectId, ReportAudience audience, string? sub, bool inPackage, CancellationToken cancellationToken)
        {
            var project = await _projects.GetAsync(projectId, cancellationToken);
            var organization = await _organizations.MineAsync(cancellationToken);
            var compliance = await _compliance.ForProjectAsync(projectId, cancellationToken);
            if (project is null || organization is null || compliance is null)
            {
                return null;
            }

            var frameworks = compliance.Frameworks.Where(f => sub is null || FrameworkSlugs.Slug(f.Framework.Name) == sub).ToList();
            if (sub is not null && frameworks.Count == 0)
            {
                return null;
            }

            string NameOf(Guid userId) => organization.Users.FirstOrDefault(u => u.Id == userId)?.Name ?? "Unknown";
            var now = _clock.GetUtcNow().UtcDateTime;
            var facts = await FactsAsync(project, organization, cancellationToken) with
            {
                Last = audience == ReportAudience.Management
                    ? await LastManagementReportAsync(organization.Id, projectId, frameworks.Select(f => f.Framework.Name).Distinct().ToList(), inPackage, cancellationToken)
                    : null,
                InPackage = inPackage
            };
            if (audience == ReportAudience.Management)
            {
                // US-040: the summary in the report of all regulations; a regulation's text in its own report too
                var shown = StatusReportService.Lines(await _texts.ListAsync(projectId, cancellationToken), compliance.Frameworks, facts)
                    .Where(t => t.Part == Domain.Reports.StatusText.Summary ? sub is null : frameworks.Any(f => f.Framework.Name == t.Part))
                    .ToList();
                facts = facts with { Texts = shown };
            }

            var lifecycle = await _gates.LifecycleAsync(projectId, cancellationToken); // US-194
            var document = TraceabilityReport.Build(audience, project, frameworks, NameOf, _currentUser.Identity.Name, now, _clock, facts, lifecycle);
            return (document, project, organization, frameworks, now);
        }

        // US-040: what the management report's texts are written from: the project, all its regulations and the facts.
        // Null for another organisation's project.
        public async Task<(Domain.Projects.Project Project, IReadOnlyList<FrameworkCompliance> Frameworks, ManagementFacts Facts)?> ManagementInputAsync(
            Guid projectId, CancellationToken cancellationToken = default)
        {
            var project = await _projects.GetAsync(projectId, cancellationToken);
            var organization = await _organizations.MineAsync(cancellationToken);
            var compliance = await _compliance.ForProjectAsync(projectId, cancellationToken);
            return project is null || organization is null || compliance is null
                ? null
                : (project, compliance.Frameworks, await FactsAsync(project, organization, cancellationToken));
        }

        private async Task<ManagementFacts> FactsAsync(Domain.Projects.Project project, Domain.Organizations.Organization organization, CancellationToken cancellationToken)
        {
            var projectId = project.Id;
            var highRisks = (await _risks.ForProjectAsync(projectId, cancellationToken) ?? [])
                .Where(r => r.Status != RiskStatus.Closed && r.Level >= RiskLevel.High)
                .Select(r =>
                {
                    var owner = organization.Users.FirstOrDefault(u => u.Id == r.OwnerId);
                    var due = r.Actions.Where(a => a.Status != RiskActionStatus.Done && a.DueOn is not null).Select(a => a.DueOn).Min();
                    return new ManagementRisk(r.Title, r.Level, r.Score, owner?.Name ?? "", owner is not null, due);
                })
                .ToList();
            return new ManagementFacts(
                highRisks.Count,
                (await _scans.ForProjectAsync(projectId, cancellationToken))?.OpenAtLeastHigh ?? 0,
                (await _events.ForProjectAsync(projectId, cancellationToken) ?? []).Count(e => e.IsOpen),
                project.SupportEndsOn)
            {
                HighRisks = highRisks
            };
        }

        // US-141 R3: the newest locked management report of the project with exactly these regulations.
        // US-198 R2, R4: for an audit package, the newest that shares a regulation, also one locked with an earlier package.
        private async Task<LastManagementReport?> LastManagementReportAsync(
            Guid organizationId, Guid projectId, IReadOnlyList<string> regulations, bool inPackage, CancellationToken cancellationToken)
        {
            foreach (var snapshot in (await _snapshots.ListAsync(organizationId, projectId, cancellationToken)).OrderByDescending(s => s.LockedAt))
            {
                if (snapshot.Kind.StartsWith("traceability:management:", StringComparison.Ordinal)
                    && ManagementPriorities.ParseFigures(snapshot.Figures) is { } figures
                    && (inPackage ? ManagementPriorities.SharesRegulations(figures, regulations) : ManagementPriorities.SameRegulations(figures, regulations)))
                {
                    return new LastManagementReport(DateOnly.FromDateTime(_clock.Local(snapshot.LockedAt)), figures);
                }
            }

            return null;
        }

        // US-053: the organisation's Statement of Applicability; null without ISO/IEC 27001 (R6) or for another organisation's project
        public async Task<(ReportDocument Document, ReportFile Pdf)?> StatementOfApplicabilityAsync(Guid projectId, CancellationToken cancellationToken = default)
        {
            if (await _projects.GetAsync(projectId, cancellationToken) is null || await _soa.ForOrganizationAsync(cancellationToken) is not { } found)
            {
                return null;
            }

            var now = _clock.GetUtcNow().UtcDateTime;
            var document = StatementOfApplicability.Build(found.Organization, found.Framework, found.Projects, _currentUser.Identity.Name, now, _clock);
            var header = new PdfHeader(found.Organization.Name, "Organisation", StatementOfApplicability.Title, now, _currentUser.Identity.Name);
            return (document, new ReportFile(ProjectReports.StatementOfApplicability, document.Title,
                $"statement-of-applicability-{FrameworkSlugs.Slug(found.Organization.Name)}-{_clock.Today():yyyy-MM-dd}.pdf", "application/pdf",
                _pdf.FromReport(document, header)));
        }

        // US-054: the risk assessment, as the report model (Excel, CSV) and as PDF
        public async Task<(ReportDocument Document, ReportFile Pdf)?> RiskAssessmentAsync(Guid projectId, CancellationToken cancellationToken = default)
        {
            var project = await _projects.GetAsync(projectId, cancellationToken);
            var organization = await _organizations.MineAsync(cancellationToken);
            var risks = await _risks.ForProjectAsync(projectId, cancellationToken);
            if (project is null || organization is null || risks is null)
            {
                return null;
            }

            var compliance = await _compliance.ForProjectAsync(projectId, cancellationToken);
            var several = (compliance?.Frameworks.Count ?? 0) > 1;
            var requirements = (compliance?.Frameworks ?? [])
                .SelectMany(f => f.Requirements.Select(r => (r.Requirement.Id, Name: several ? $"{FrameworkSlugs.Short(f.Framework.Name)} {r.Requirement.Code}" : r.Requirement.Code)))
                .GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.First().Name);
            var stories = (compliance?.WorkItems ?? []).ToDictionary(w => w.Id, w => w.Title);
            var names = new RiskAssessmentReport.Names(
                id => organization.Users.FirstOrDefault(u => u.Id == id)?.Name ?? "Unknown",
                id => requirements.GetValueOrDefault(id),
                id => stories.GetValueOrDefault(id));

            var now = _clock.GetUtcNow().UtcDateTime;
            var document = RiskAssessmentReport.Build(project, risks, names, _currentUser.Identity.Name, now, _clock);
            var header = new PdfHeader(organization.Name, project.Name, RiskAssessmentReport.Title, now, _currentUser.Identity.Name);
            return (document, new ReportFile(ProjectReports.RiskAssessment, document.Title,
                $"risk-assessment-{FrameworkSlugs.Slug(project.Name)}-{_clock.Today():yyyy-MM-dd}.pdf", "application/pdf", _pdf.FromReport(document, header)));
        }

        // US-056
        public async Task<(GeneratedDocument Draft, ReportFile Pdf)?> TechnicalDocumentationAsync(Guid projectId, CancellationToken cancellationToken = default)
        {
            var draft = await _drafts.DraftAsync(projectId, cancellationToken);
            var project = await _projects.GetAsync(projectId, cancellationToken);
            var organization = await _organizations.MineAsync(cancellationToken);
            if (draft is null || project is null || organization is null)
            {
                return null;
            }

            const string title = "Technical documentation (draft)";
            var header = new PdfHeader(organization.Name, project.Name, title, _clock.GetUtcNow().UtcDateTime, _currentUser.Identity.Name);
            return (draft, new ReportFile("technical-documentation", $"{title} – {project.Name}", Path.ChangeExtension(draft.FileName, ".pdf"),
                "application/pdf", _pdf.FromDocument(draft, header)));
        }
    }

    // What the Reports tab shows of a locked report
    public record LockedReport(ReportSnapshot Snapshot, string LockedBy);

    // US-050 R4: the result of checking a file
    public record FingerprintCheck(string Sha256, ReportSnapshot? Match);

    // US-050: lock a report as PDF, list the locked ones, download one, and check a file against them
    public class ReportService
    {
        private readonly IReportSnapshotRepository _snapshots;
        private readonly ReportFiles _files;
        private readonly CurrentMember _member;
        private readonly IActivityLogger _log;
        private readonly IUnitOfWork _unitOfWork;
        private readonly TimeProvider _clock;

        public ReportService(
            IReportSnapshotRepository snapshots, ReportFiles files, CurrentMember member, IActivityLogger log, IUnitOfWork unitOfWork, TimeProvider clock)
        {
            _snapshots = snapshots;
            _files = files;
            _member = member;
            _log = log;
            _unitOfWork = unitOfWork;
            _clock = clock;
        }

        // R1, R5, R6
        public async Task<ReportSnapshot> LockTraceabilityAsync(Guid projectId, ReportAudience audience, string? sub, CancellationToken cancellationToken = default)
        {
            var (organization, user) = await _member.RequireAsync(Permission.DecideCompliance, cancellationToken);
            var made = await _files.TraceabilityAsync(projectId, audience, sub, cancellationToken)
                ?? throw new DomainException("The report cannot be made for this project");
            if (made.Document.Unfinished is { } why)
            {
                throw new DomainException(why); // US-040 R5
            }

            return await LockAsync(organization.Id, projectId, user, made.Pdf, cancellationToken);
        }

        public async Task<ReportSnapshot> LockTechnicalDocumentationAsync(Guid projectId, CancellationToken cancellationToken = default)
        {
            var (organization, user) = await _member.RequireAsync(Permission.DecideCompliance, cancellationToken);
            var made = await _files.TechnicalDocumentationAsync(projectId, cancellationToken)
                ?? throw new DomainException("The report cannot be made for this project");
            return await LockAsync(organization.Id, projectId, user, made.Pdf, cancellationToken);
        }

        // US-053
        public async Task<ReportSnapshot> LockStatementOfApplicabilityAsync(Guid projectId, CancellationToken cancellationToken = default)
        {
            var (organization, user) = await _member.RequireAsync(Permission.DecideCompliance, cancellationToken);
            var made = await _files.StatementOfApplicabilityAsync(projectId, cancellationToken)
                ?? throw new DomainException("Upload ISO/IEC 27001 as a framework to make the Statement of Applicability");
            return await LockAsync(organization.Id, projectId, user, made.Pdf, cancellationToken);
        }

        // US-054
        public async Task<ReportSnapshot> LockRiskAssessmentAsync(Guid projectId, CancellationToken cancellationToken = default)
        {
            var (organization, user) = await _member.RequireAsync(Permission.DecideCompliance, cancellationToken);
            var made = await _files.RiskAssessmentAsync(projectId, cancellationToken)
                ?? throw new DomainException("The report cannot be made for this project");
            return await LockAsync(organization.Id, projectId, user, made.Pdf, cancellationToken);
        }

        // R3: for anyone in the organisation, also the Auditor; empty for other organisations
        public async Task<IReadOnlyList<LockedReport>> ForProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
        {
            if (await _member.FindOrganizationAsync(cancellationToken) is not { } organization)
            {
                return [];
            }

            return (await _snapshots.ListAsync(organization.Id, projectId, cancellationToken))
                .Select(s => new LockedReport(s, organization.Users.FirstOrDefault(u => u.Id == s.LockedById)?.Name ?? "?"))
                .ToList();
        }

        public async Task<(ReportSnapshot Snapshot, byte[] Content)?> DownloadAsync(Guid snapshotId, CancellationToken cancellationToken = default)
        {
            if (await _member.FindOrganizationAsync(cancellationToken) is not { } organization
                || await _snapshots.GetAsync(organization.Id, snapshotId, cancellationToken) is not { } snapshot
                || await _snapshots.GetContentAsync(snapshot.Id, cancellationToken) is not { } content)
            {
                return null;
            }

            return (snapshot, content);
        }

        // R4: any member may check a file; only the organisation's own snapshots are compared
        public async Task<FingerprintCheck> CheckAsync(byte[] content, CancellationToken cancellationToken = default)
        {
            var (organization, _) = await _member.RequireAsync(cancellationToken);
            if (content.Length == 0)
            {
                throw new DomainException("Choose the file to check");
            }

            var sha = ReportSnapshot.Fingerprint(content);
            var match = (await _snapshots.FindAsync(organization.Id, sha, cancellationToken)).OrderBy(s => s.LockedAt).FirstOrDefault();
            return new FingerprintCheck(sha, match);
        }

        // US-208: a report made elsewhere, e.g. the ISMS scope, locked on the organisation area like the others
        public async Task<ReportSnapshot> LockFileAsync(Guid projectId, ReportFile file, CancellationToken cancellationToken = default)
        {
            var (organization, user) = await _member.RequireAsync(Permission.DecideCompliance, cancellationToken);
            return await LockAsync(organization.Id, projectId, user, file, cancellationToken);
        }

        private async Task<ReportSnapshot> LockAsync(Guid organizationId, Guid projectId, User user, ReportFile file, CancellationToken cancellationToken)
        {
            var snapshot = ReportSnapshot.Lock(organizationId, projectId, file.Kind, file.Title, file.FileName, file.ContentType, file.Content,
                user.Id, user.Role, _clock.GetUtcNow().UtcDateTime, file.Figures);
            await _snapshots.AddAsync(snapshot, file.Content, cancellationToken);
            await _log.LogAsync(ActivityAction.ReportLocked, projectId, $"{snapshot.Title}: SHA-256 {snapshot.Sha256}", cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return snapshot;
        }
    }
}
