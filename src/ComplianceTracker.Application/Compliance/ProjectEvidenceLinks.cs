using ComplianceTracker.Application.ActivityLog;
using ComplianceTracker.Application.Common;
using ComplianceTracker.Application.Frameworks;
using ComplianceTracker.Domain.ActivityLog;
using ComplianceTracker.Domain.Common;
using ComplianceTracker.Domain.Frameworks;
using ComplianceTracker.Domain.Mappings;
using ComplianceTracker.Domain.Projects;
using ComplianceTracker.Domain.Users;

namespace ComplianceTracker.Application.Compliance
{
    // US-240: the one home of a project's evidence links (US-057, US-059): link one requirement, link several, unlink,
    // remove the evidence. Every tab and every AI flow links here, so the rules are the same wherever it is done:
    // the requirement must be in a framework version the project follows and must apply (R3); a duplicate is an error
    // when one requirement is linked and skipped when several are (R1); a link by hand replaces the AI's pending link
    // suggestions for that evidence and requirement (R2); every link and unlink is logged (R4).
    // The public use cases check access and save once. The lower-level methods are for use cases that already hold the
    // project, the member and the evidence; they never save, so the caller saves once.
    public class ProjectEvidenceLinks
    {
        public const string NotInProject = "The requirement is not in a framework version the project follows";

        // US-174 R1: how long a removal can be undone; the Undo button is shown as long (UndoOffer)
        public static readonly TimeSpan UndoWindow = TimeSpan.FromMinutes(2);

        private readonly ProjectAccess _access;
        private readonly IFrameworkRepository _frameworks;
        private readonly IRequirementApplicabilityRepository _applicability;
        private readonly IEvidenceRepository _evidence;
        private readonly IEvidenceLinkSuggestionRepository _suggestions;
        private readonly IActivityLogger _log;
        private readonly IUnitOfWork _unitOfWork;
        private readonly TimeProvider _clock;

        public ProjectEvidenceLinks(
            ProjectAccess access,
            IFrameworkRepository frameworks,
            IRequirementApplicabilityRepository applicability,
            IEvidenceRepository evidence,
            IEvidenceLinkSuggestionRepository suggestions,
            IActivityLogger log,
            IUnitOfWork unitOfWork,
            TimeProvider clock)
        {
            _access = access;
            _frameworks = frameworks;
            _applicability = applicability;
            _evidence = evidence;
            _suggestions = suggestions;
            _log = log;
            _unitOfWork = unitOfWork;
            _clock = clock;
        }

        public static string AlreadyLinked(Evidence evidence, Requirement requirement) => $"{evidence.Title} is already linked to {requirement.Code}";

        public static string DoesNotApply(Requirement requirement) => $"{requirement.Code} does not apply to the project";

        // ---------------------------------------------------------- Use cases (access and one save)

        // US-059: "Pick existing evidence" for one requirement (Compliance tab, requirement page, Link page). R1: a
        // duplicate is an error.
        public async Task LinkAsync(Guid projectId, Guid evidenceId, Guid requirementId, CancellationToken cancellationToken = default)
        {
            var (organization, user, project) = await _access.RequireOpenAsync(projectId, Permission.LinkWork, cancellationToken);
            var requirement = await ApplicableRequirementAsync(organization.Id, project, requirementId, cancellationToken);
            var evidence = await RequireEvidenceAsync(project, evidenceId, cancellationToken);
            await LinkAsync(project, user, evidence, requirement, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        // US-059 R2: the Evidence tab's picker links one or more requirements; R1: pairs that are linked already are skipped
        public async Task LinkManyAsync(Guid projectId, Guid evidenceId, IReadOnlyCollection<Guid> requirementIds, CancellationToken cancellationToken = default)
        {
            var (organization, user, project) = await _access.RequireOpenAsync(projectId, Permission.LinkWork, cancellationToken);
            var evidence = await RequireEvidenceAsync(project, evidenceId, cancellationToken);
            if (requirementIds.Count == 0)
            {
                throw new DomainException("Choose at least one requirement");
            }

            var requirements = await RequirementsOfProjectAsync(organization.Id, project, cancellationToken);
            var notApplicable = await NotApplicableAsync(project, cancellationToken);
            var links = await _evidence.ListActiveLinksAsync(project.Id, cancellationToken);
            var pending = await PendingSuggestionsAsync(project, evidence, cancellationToken);

            foreach (var requirementId in requirementIds.Distinct())
            {
                var requirement = requirements.GetValueOrDefault(requirementId) ?? throw new DomainException(NotInProject);
                if (notApplicable.Contains(requirement.Id))
                {
                    throw new DomainException(DoesNotApply(requirement));
                }

                if (IsLinked(links, evidence, requirement))
                {
                    continue;
                }

                await AddManualAsync(project, user, evidence, requirement, pending, cancellationToken);
                await _log.LogAsync(ActivityAction.EvidenceLinked, project.Id, Detail(requirement, evidence), cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        // US-059 R7: the Evidence tab takes one link off; the link is kept as history
        public async Task UnlinkAsync(Guid projectId, Guid linkId, CancellationToken cancellationToken = default)
        {
            var (organization, user, project) = await _access.RequireOpenAsync(projectId, Permission.LinkWork, cancellationToken);
            var link = (await _evidence.ListActiveLinksAsync(project.Id, cancellationToken)).FirstOrDefault(l => l.Id == linkId)
                ?? throw new DomainException("The link was not found");
            var evidence = await RequireEvidenceAsync(project, link.EvidenceId, cancellationToken);
            var requirements = await RequirementsOfProjectAsync(organization.Id, project, cancellationToken);

            link.Remove(user.Id, Now);
            await _log.LogAsync(ActivityAction.EvidenceUnlinked, project.Id,
                $"{requirements.GetValueOrDefault(link.RequirementId)?.Code ?? "?"}: {evidence.Title}", cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        // US-059: the cross on a Compliance tab row takes the evidence off that requirement (history kept). When it proved
        // nothing else, the evidence itself is removed too, as in US-057 R5; otherwise it stays on the Evidence tab.
        public async Task UnlinkRequirementAsync(Guid projectId, Guid evidenceId, Guid requirementId, CancellationToken cancellationToken = default)
        {
            var (organization, user, project) = await _access.RequireOpenAsync(projectId, Permission.LinkWork, cancellationToken);
            var evidence = await RequireEvidenceAsync(project, evidenceId, cancellationToken);
            RequireOwn(evidence);

            var links = (await _evidence.ListActiveLinksAsync(project.Id, cancellationToken)).Where(l => l.EvidenceId == evidence.Id).ToList();
            var link = links.FirstOrDefault(l => l.RequirementId == requirementId)
                ?? throw new DomainException("The evidence is not linked to the requirement");

            var at = Now; // US-174: one moment for both, so an Undo can tell that the evidence went with this link
            link.Remove(user.Id, at);
            var code = (await RequirementsOfProjectAsync(organization.Id, project, cancellationToken)).GetValueOrDefault(requirementId)?.Code ?? "?";
            if (links.Count == 1)
            {
                await RemoveAsync(project, user, evidence, at, $"{code}: {evidence.Title}", cancellationToken);
            }
            else
            {
                await _log.LogAsync(ActivityAction.EvidenceUnlinked, project.Id, $"{code}: {evidence.Title}", cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        // US-174: Undo of UnlinkRequirementAsync. Evidence that stayed is linked again as by hand. Evidence that went with this
        // link comes back with it; any other removed evidence is not found, so a changed form brings nothing else back.
        public async Task UndoUnlinkRequirementAsync(Guid projectId, Guid evidenceId, Guid requirementId, CancellationToken cancellationToken = default)
        {
            var (organization, user, project) = await _access.RequireOpenAsync(projectId, Permission.LinkWork, cancellationToken);
            var requirement = await ApplicableRequirementAsync(organization.Id, project, requirementId, cancellationToken);
            if (await _evidence.GetAsync(project.Id, evidenceId, cancellationToken) is { } active)
            {
                await LinkAsync(project, user, active, requirement, cancellationToken);
            }
            else
            {
                var removed = await RequireRemovedWithAsync(project, evidenceId, requirement, cancellationToken);
                removed.Restore();
                await LinkNewAsync(project, user, removed, requirement, ActivityAction.EvidenceRestored, cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        // US-059 R7: the Evidence tab removes the evidence off every requirement at once; the evidence and its links are
        // kept as history
        public async Task RemoveAsync(Guid projectId, Guid evidenceId, CancellationToken cancellationToken = default)
        {
            var (_, user, project) = await _access.RequireOpenAsync(projectId, Permission.LinkWork, cancellationToken);
            var evidence = await RequireEvidenceAsync(project, evidenceId, cancellationToken);
            RequireOwn(evidence);

            await RemoveAsync(project, user, evidence, Now, evidence.Title, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        // ---------------------------------------------------------- Lower level (no access check, no save)

        // R3: a requirement of a version the project follows, which applies to it (US-043, US-059 R5)
        public async Task<Requirement> ApplicableRequirementAsync(Guid organizationId, Project project, Guid requirementId, CancellationToken cancellationToken = default)
        {
            var requirement = await FollowedRequirementAsync(organizationId, project, requirementId, cancellationToken);
            if ((await NotApplicableAsync(project, cancellationToken)).Contains(requirement.Id))
            {
                throw new DomainException(DoesNotApply(requirement));
            }

            return requirement;
        }

        // A requirement of a version the project follows, whether it applies or not (an AI approval, US-059 R4)
        public async Task<Requirement> FollowedRequirementAsync(Guid organizationId, Project project, Guid requirementId, CancellationToken cancellationToken = default)
            => (await RequirementsOfProjectAsync(organizationId, project, cancellationToken)).GetValueOrDefault(requirementId)
               ?? throw new DomainException(NotInProject);

        // R1, R2, R4: links one requirement by hand; a duplicate is an error. logged: the log text when it is not
        // "code: title", e.g. a product's proof for the organisation (US-115).
        public async Task LinkAsync(Project project, User user, Evidence evidence, Requirement requirement, CancellationToken cancellationToken = default,
            string? logged = null)
        {
            if (IsLinked(await _evidence.ListActiveLinksAsync(project.Id, cancellationToken), evidence, requirement))
            {
                throw new DomainException(AlreadyLinked(evidence, requirement));
            }

            await AddManualAsync(project, user, evidence, requirement, await PendingSuggestionsAsync(project, evidence, cancellationToken), cancellationToken);
            await _log.LogAsync(ActivityAction.EvidenceLinked, project.Id, logged ?? Detail(requirement, evidence), cancellationToken);
        }

        // The first link of evidence that is being added now (US-057, a locked report, an accepted test run or pull
        // request). The caller has checked the requirement before making the evidence. New evidence cannot be linked
        // already and the AI has not suggested anything for it yet, so there is nothing to skip or replace. The same goes
        // for evidence an Undo brings back (US-174): it has no active link, and its suggestions were replaced.
        public async Task LinkNewAsync(Project project, User user, Evidence evidence, Requirement requirement, ActivityAction action,
            CancellationToken cancellationToken = default, string? logged = null)
        {
            await _evidence.AddLinkAsync(EvidenceLink.Create(project.Id, evidence.Id, requirement.Id, user.Id, user.Role, Now), cancellationToken);
            await _log.LogAsync(action, project.Id, logged ?? Detail(requirement, evidence), cancellationToken);
        }

        // US-059 R4: a person approved the AI's suggestion (the caller decides it). The link (source AiApproved) is made
        // only when the pair is not linked yet; the approval is logged either way. Not a link by hand, so no other
        // suggestion is replaced. confidence: what the person confirmed (US-221).
        public async Task ApproveAsync(Project project, User user, Evidence evidence, Requirement requirement, string confidence,
            CancellationToken cancellationToken = default)
        {
            if (!IsLinked(await _evidence.ListActiveLinksAsync(project.Id, cancellationToken), evidence, requirement))
            {
                await _evidence.AddLinkAsync(
                    EvidenceLink.Create(project.Id, evidence.Id, requirement.Id, user.Id, user.Role, Now, LinkSource.AiApproved), cancellationToken);
            }

            await _log.LogAsync(ActivityAction.EvidenceLinkApproved, project.Id, $"{Detail(requirement, evidence)} ({confidence})", cancellationToken);
        }

        // US-136: the organisation's documents are copied into every open project without a signed-in member; the sync
        // keeps its own checks, project loop and log and only makes the link here (made by whoever added the document)
        internal static EvidenceLink OrganisationLink(Guid projectId, Guid evidenceId, Guid requirementId, Guid addedById, DateTime at)
            => EvidenceLink.Create(projectId, evidenceId, requirementId, addedById, null, at);

        // ---------------------------------------------------------- Helpers

        // The evidence goes, by itself or with its last link; its pending suggestions need no decision any more
        private async Task RemoveAsync(Project project, User user, Evidence evidence, DateTime at, string logged, CancellationToken cancellationToken)
        {
            evidence.Remove(user.Id, at);
            foreach (var suggestion in await PendingSuggestionsAsync(project, evidence, cancellationToken))
            {
                suggestion.Replace();
            }

            await _log.LogAsync(ActivityAction.EvidenceRemoved, project.Id, logged, cancellationToken);
        }

        // R2: a link by hand; the AI's pending suggestions for the same pair need no decision any more
        private async Task AddManualAsync(Project project, User user, Evidence evidence, Requirement requirement,
            IEnumerable<EvidenceLinkSuggestion> pending, CancellationToken cancellationToken)
        {
            await _evidence.AddLinkAsync(EvidenceLink.Create(project.Id, evidence.Id, requirement.Id, user.Id, user.Role, Now), cancellationToken);
            foreach (var suggestion in pending.Where(s => s.RequirementId == requirement.Id))
            {
                suggestion.Replace(); // linked by hand: no decision needed
            }
        }

        private async Task<List<EvidenceLinkSuggestion>> PendingSuggestionsAsync(Project project, Evidence evidence, CancellationToken cancellationToken)
            => (await _suggestions.ListAsync(project.Id, cancellationToken)).Where(s => s.IsPending && s.EvidenceId == evidence.Id).ToList();

        private static bool IsLinked(IEnumerable<EvidenceLink> links, Evidence evidence, Requirement requirement)
            => links.Any(l => l.EvidenceId == evidence.Id && l.RequirementId == requirement.Id);

        private static string Detail(Requirement requirement, Evidence evidence) => $"{requirement.Code}: {evidence.Title}";

        // US-136: a copy of an organisation document is changed on the Documents page only
        private static void RequireOwn(Evidence evidence)
        {
            if (evidence.IsFromOrganisation)
            {
                throw new DomainException("This evidence comes from the organisation's documents; change it on the Documents page");
            }
        }

        private async Task<Evidence> RequireEvidenceAsync(Project project, Guid evidenceId, CancellationToken cancellationToken)
            => await _evidence.GetAsync(project.Id, evidenceId, cancellationToken) ?? throw new DomainException("Evidence not found");

        // US-174: the evidence that was removed when it was taken off this requirement, within the time of the Undo
        private async Task<Evidence> RequireRemovedWithAsync(Project project, Guid evidenceId, Requirement requirement, CancellationToken cancellationToken)
        {
            var evidence = await _evidence.GetRemovedAsync(project.Id, evidenceId, cancellationToken);
            if (evidence is null
                || !(await _evidence.ListRemovedLinksAsync(project.Id, evidenceId, cancellationToken))
                    .Any(l => l.RequirementId == requirement.Id && evidence.WasRemovedWith(l)))
            {
                throw new DomainException("Evidence not found");
            }

            RequireOwn(evidence); // US-136: the Documents page takes a document's evidence and its links off together
            if (Now - evidence.RemovedAt >= UndoWindow)
            {
                throw new DomainException("It is too late to undo; add the evidence again");
            }

            return evidence;
        }

        private async Task<HashSet<Guid>> NotApplicableAsync(Project project, CancellationToken cancellationToken)
            => (await _applicability.ListActiveAsync(project.Id, cancellationToken)).Select(a => a.RequirementId).ToHashSet();

        // The requirements of the framework versions the project follows now
        private async Task<Dictionary<Guid, Requirement>> RequirementsOfProjectAsync(Guid organizationId, Project project, CancellationToken cancellationToken)
        {
            var frameworks = await _frameworks.ListAvailableWithRequirementsAsync(
                organizationId, project.Frameworks.Select(f => f.FrameworkId).ToList(), cancellationToken);
            var versionIds = project.Frameworks.Select(f => f.FrameworkVersionId).ToHashSet();
            return frameworks.SelectMany(f => f.Versions).Where(v => versionIds.Contains(v.Id)).SelectMany(v => v.Requirements)
                .ToDictionary(r => r.Id);
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;
    }
}
