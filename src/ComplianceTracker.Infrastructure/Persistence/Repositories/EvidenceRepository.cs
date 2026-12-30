using ComplianceTracker.Application.Compliance;
using ComplianceTracker.Domain.Mappings;
using Microsoft.EntityFrameworkCore;

namespace ComplianceTracker.Infrastructure.Persistence.Repositories
{
    // EF Core implementation of IEvidenceRepository (US-057). Nothing is saved until IUnitOfWork.SaveChangesAsync.
    public class EvidenceRepository : IEvidenceRepository
    {
        private readonly ComplianceTrackerDbContext _db;

        public EvidenceRepository(ComplianceTrackerDbContext db)
        {
            _db = db;
        }

        public async Task<IReadOnlyList<Evidence>> ListActiveAsync(Guid projectId, CancellationToken cancellationToken = default)
            => await _db.Evidence
                .Where(e => e.ProjectId == projectId && e.RemovedAt == null)
                .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<Evidence>> ListActiveForProjectsAsync(IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken = default)
            => await _db.Evidence
                .Where(e => projectIds.Contains(e.ProjectId) && e.RemovedAt == null)
                .ToListAsync(cancellationToken);

        public Task<Evidence?> GetAsync(Guid projectId, Guid evidenceId, CancellationToken cancellationToken = default)
            => _db.Evidence.FirstOrDefaultAsync(e => e.Id == evidenceId && e.ProjectId == projectId && e.RemovedAt == null, cancellationToken);

        // US-174
        public Task<Evidence?> GetRemovedAsync(Guid projectId, Guid evidenceId, CancellationToken cancellationToken = default)
            => _db.Evidence.FirstOrDefaultAsync(e => e.Id == evidenceId && e.ProjectId == projectId && e.RemovedAt != null, cancellationToken);

        public async Task<IReadOnlyList<EvidenceLink>> ListRemovedLinksAsync(Guid projectId, Guid evidenceId, CancellationToken cancellationToken = default)
            => await _db.EvidenceLinks
                .Where(l => l.ProjectId == projectId && l.EvidenceId == evidenceId && l.RemovedAt != null)
                .ToListAsync(cancellationToken);

        public async Task AddAsync(Evidence evidence, byte[]? content, CancellationToken cancellationToken = default)
        {
            await _db.Evidence.AddAsync(evidence, cancellationToken);
            if (content is not null)
            {
                await _db.EvidenceDocuments.AddAsync(new EvidenceDocument { EvidenceId = evidence.Id, Content = content }, cancellationToken);
            }
        }

        // US-059
        public async Task<IReadOnlyList<EvidenceLink>> ListActiveLinksAsync(Guid projectId, CancellationToken cancellationToken = default)
            => await _db.EvidenceLinks
                .Where(l => l.ProjectId == projectId && l.RemovedAt == null)
                .ToListAsync(cancellationToken);

        public async Task AddLinkAsync(EvidenceLink link, CancellationToken cancellationToken = default)
            => await _db.EvidenceLinks.AddAsync(link, cancellationToken);

        // US-115: one query; the callers give the organisation's own projects
        public async Task<IReadOnlyList<(EvidenceLink Link, Evidence Evidence)>> ListLinksToAsync(
            IReadOnlyCollection<Guid> projectIds, IReadOnlyCollection<Guid> requirementIds, CancellationToken cancellationToken = default)
            => (await (from link in _db.EvidenceLinks
                       join evidence in _db.Evidence on link.EvidenceId equals evidence.Id
                       where projectIds.Contains(link.ProjectId) && requirementIds.Contains(link.RequirementId)
                             && link.RemovedAt == null && evidence.RemovedAt == null
                       select new { link, evidence })
                    .ToListAsync(cancellationToken))
                .Select(x => (x.link, x.evidence))
                .ToList();

        // US-136: evidence from an organisation's document has no file of its own; the document's current one is used
        public async Task<byte[]?> GetContentAsync(Guid evidenceId, CancellationToken cancellationToken = default)
            => await _db.EvidenceDocuments
                   .Where(d => d.EvidenceId == evidenceId)
                   .Select(d => d.Content)
                   .FirstOrDefaultAsync(cancellationToken)
               ?? await (from e in _db.Evidence
                         join d in _db.OrganisationDocuments on e.OrganisationDocumentId equals d.Id
                         join f in _db.OrganisationDocumentFiles on new { DocumentId = d.Id, d.Sha256 } equals new { f.DocumentId, f.Sha256 }
                         where e.Id == evidenceId
                         select f.Content).FirstOrDefaultAsync(cancellationToken);
    }
}
