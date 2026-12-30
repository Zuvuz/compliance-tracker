using ComplianceTracker.Application.Ai;
using ComplianceTracker.Application.Common;
using ComplianceTracker.Application.Frameworks;
using ComplianceTracker.Application.Projects;
using ComplianceTracker.Application.WorkItems;
using ComplianceTracker.Domain.Frameworks;
using ComplianceTracker.Domain.WorkItems;

namespace ComplianceTracker.Application.Compliance
{
    // What the Compliance tab reads (US-019, US-021, US-041): per framework the project follows,
    // the requirements of the version it uses, the user stories linked to each, and the coverage.
    // Only the signed-in user's own projects; others give null.
    public class ComplianceQueries
    {
        private readonly IProjectRepository _projects;
        private readonly IFrameworkRepository _frameworks;
        private readonly IWorkItemRepository _workItems;
        private readonly IRequirementLinkRepository _links;
        private readonly IRequirementApplicabilityRepository _applicability;
        private readonly IMappingSuggestionRepository _suggestions;
        private readonly IEvidenceRepository _evidence;
        private readonly IEvidenceSuggestionRepository _evidenceSuggestions;
        private readonly IEvidenceStoryRepository _evidenceStories; // US-146
        private readonly IEvidenceLinkSuggestionRepository _evidenceLinkSuggestions; // US-106
        private readonly Ai.IStoryDraftRepository _drafts; // US-106
        private readonly CurrentMember _member;
        private readonly TimeProvider _clock;
        private readonly IApplicabilitySuggestionRepository _applicabilitySuggestions;
        private readonly Ai.INeedsActionSuggestionRepository _needsAction;
        private readonly Risks.IRiskRepository _risks;
        private readonly IClassificationRepository _classifications;
        private readonly IEvidenceCheckRepository _checks; // US-038
        private readonly Ai.IRequirementMappingRepository _crossMappings; // US-037
        private readonly IDocumentationDecisionRepository _documentation; // US-204
        private readonly OrganisationScopes _scopes; // US-115
        private readonly RequestReadCache _cache; // US-238

        public ComplianceQueries(
            IProjectRepository projects,
            IFrameworkRepository frameworks,
            IWorkItemRepository workItems,
            IRequirementLinkRepository links,
            IRequirementApplicabilityRepository applicability,
            IMappingSuggestionRepository suggestions,
            IEvidenceRepository evidence,
            IEvidenceSuggestionRepository evidenceSuggestions,
            IEvidenceStoryRepository evidenceStories,
            IEvidenceLinkSuggestionRepository evidenceLinkSuggestions,
            Ai.IStoryDraftRepository drafts,
            CurrentMember member,
            TimeProvider clock,
            IApplicabilitySuggestionRepository applicabilitySuggestions,
            Risks.IRiskRepository risks,
            IClassificationRepository classifications,
            IEvidenceCheckRepository checks,
            Ai.IRequirementMappingRepository crossMappings,
            Ai.INeedsActionSuggestionRepository needsAction,
            IDocumentationDecisionRepository documentation,
            OrganisationScopes scopes,
            RequestReadCache cache)
        {
            _cache = cache;
            _scopes = scopes;
            _documentation = documentation;
            _needsAction = needsAction;
            _applicabilitySuggestions = applicabilitySuggestions;
            _risks = risks;
            _classifications = classifications;
            _checks = checks;
            _crossMappings = crossMappings;
            _evidenceSuggestions = evidenceSuggestions;
            _evidenceStories = evidenceStories;
            _evidenceLinkSuggestions = evidenceLinkSuggestions;
            _drafts = drafts;
            _projects = projects;
            _frameworks = frameworks;
            _workItems = workItems;
            _links = links;
            _applicability = applicability;
            _suggestions = suggestions;
            _evidence = evidence;
            _member = member;
            _clock = clock;
        }

        // US-057 R6: a file of the member's own project, for anyone in the organisation; null otherwise
        public async Task<(Domain.Mappings.Evidence Evidence, byte[] Content)?> EvidenceFileAsync(
            Guid projectId, Guid evidenceId, CancellationToken cancellationToken = default)
        {
            if (await _member.FindOrganizationAsync(cancellationToken) is not { } organization
                || await _projects.GetAsync(organization.Id, projectId, cancellationToken) is not { } project
                || await _evidence.GetAsync(project.Id, evidenceId, cancellationToken) is not { IsFile: true } evidence
                || await _evidence.GetContentAsync(evidence.Id, cancellationToken) is not { } content)
            {
                return null;
            }

            return (evidence, content);
        }

        public async Task<ProjectCompliance?> ForProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
            => await _member.FindOrganizationAsync(cancellationToken) is { } organization
                ? await ForProjectAsync(organization.Id, projectId, cancellationToken)
                : null;

        // US-209: the same for a given organisation, for the background job that measures the objectives without a
        // signed-in member. The caller makes sure the organisation is the right one.
        // US-238: read once per request; another project or organisation is its own entry, and saving reads it again
        public Task<ProjectCompliance?> ForProjectAsync(Guid organizationId, Guid projectId, CancellationToken cancellationToken = default)
            => _cache.GetOrReadAsync<ProjectCompliance>((nameof(ProjectCompliance), organizationId, projectId),
                () => ReadAsync(organizationId, projectId, cancellationToken));

        private async Task<ProjectCompliance?> ReadAsync(Guid organizationId, Guid projectId, CancellationToken cancellationToken)
        {
            if (await _projects.GetAsync(organizationId, projectId, cancellationToken) is not { } project)
            {
                return null;
            }

            var frameworks = await _frameworks.ListAvailableWithRequirementsAsync(
                organizationId, project.Frameworks.Select(f => f.FrameworkId).ToList(), cancellationToken);
            var workItems = (await _workItems.ListAsync(project.Id, cancellationToken)).ToDictionary(w => w.Id);
            var links = await _links.ListActiveAsync(project.Id, cancellationToken);
            var decisions = (await _applicability.ListActiveAsync(project.Id, cancellationToken))
                .ToDictionary(a => a.RequirementId);

            // US-020, US-044 R4: the pending AI suggestions, for stories that still exist
            // US-038: the newest check of each piece of evidence on each requirement
            var checks = (await _checks.ListAsync(project.Id, cancellationToken))
                .GroupBy(c => (c.EvidenceId, c.RequirementId))
                .ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.CheckedAt).First());

            var allSuggestions = await _suggestions.ListAsync(project.Id, cancellationToken);
            var pendingSuggestions = allSuggestions.Where(s => s.IsPending && workItems.ContainsKey(s.WorkItemId)).ToList();

            // US-145 R6: the rejected ones, so a person can take one back
            var rejectedSuggestions = allSuggestions.Where(s => s.Status == Domain.Mappings.SuggestionStatus.Rejected && workItems.ContainsKey(s.WorkItemId))
                .ToLookup(s => s.RequirementId);

            // US-057: the evidence that is not removed, newest first; expired evidence is shown but does not count
            var today = DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);
            // US-059 R6: counted through the links
            var evidence = (await _evidence.ListActiveAsync(project.Id, cancellationToken))
                .OrderByDescending(e => e.AddedAt)
                .ToList();
            var evidenceLinks = (await _evidence.ListActiveLinksAsync(project.Id, cancellationToken))
                .ToLookup(l => l.RequirementId);

            // US-058: suggestions from tests and pull requests that wait for a person, and the newest run's failing tests
            var allEvidenceSuggestions = await _evidenceSuggestions.ListAsync(project.Id, cancellationToken);

            // US-144 R2: evidence that was accepted from a test run or a pull request remembers where it came from
            var acceptedFrom = allEvidenceSuggestions
                .Where(s => s.EvidenceId is not null && s.Status == Domain.Mappings.EvidenceSuggestionStatus.Accepted)
                .GroupBy(s => s.EvidenceId!.Value)
                .ToDictionary(g => g.Key, g => g.OrderBy(s => s.CreatedAt).First().Source);
            var evidenceSuggestions = allEvidenceSuggestions
                .Where(s => s.Status is Domain.Mappings.EvidenceSuggestionStatus.Pending or Domain.Mappings.EvidenceSuggestionStatus.Blocked)
                .OrderByDescending(s => s.CreatedAt)
                .ToLookup(s => s.RequirementId);

            // US-106: the AI's pending evidence suggestions per requirement, and its open story drafts
            var evidenceTitles = evidence.ToDictionary(e => e.Id);
            var pendingEvidenceLinks = (await _evidenceLinkSuggestions.ListAsync(project.Id, cancellationToken))
                .Where(s => s.IsPending && evidenceTitles.ContainsKey(s.EvidenceId))
                .ToLookup(s => s.RequirementId);
            var openDrafts = (await _drafts.ListAsync(project.Id, cancellationToken)).Where(d => d.IsOpen).ToLookup(d => d.RequirementId);

            // US-204 R5, R8: the organisation's "documentation is enough" decisions, over the built-in marks
            var documentationDecisions = (await _documentation.ListNewestAsync(organizationId, cancellationToken)).ToDictionary(d => d.RequirementId);

            // US-060 R4: requirements named by the measures of an open High or Critical risk
            var projectRisks = await _risks.ListAsync(project.Id, cancellationToken);
            var highRisk = projectRisks
                .Where(r => r.Status != Domain.Risks.RiskStatus.Closed && r.Level >= Domain.Risks.RiskLevel.High)
                .SelectMany(r => r.Measures).Select(m => m.RequirementId).OfType<Guid>().ToHashSet();

            // US-124 R2: the open risks that reach each requirement, directly or through a story
            var risksByRequirement = Risks.RiskTraces.ByRequirement(projectRisks,
                links.Where(l => workItems.ContainsKey(l.WorkItemId) && workItems[l.WorkItemId].State != WorkItemState.Removed)
                    .ToLookup(l => l.WorkItemId, l => l.RequirementId));

            // US-060 R6: pending "not applicable" suggestions. US-061 R3: decisions accepted from a suggestion that relied
            // on an earlier classification than the current one, and not decided again since.
            var applicabilitySuggestions = await _applicabilitySuggestions.ListAsync(project.Id, cancellationToken);
            var pendingApplicability = applicabilitySuggestions.Where(s => s.IsPending).ToLookup(s => s.RequirementId);
            // US-155: the open "needs action" marks, newest first
            var marks = await _needsAction.ListAsync(project.Id, cancellationToken);
            var needsAction = marks.Where(m => m.IsOpen).OrderByDescending(m => m.CreatedAt).ToLookup(m => m.RequirementId);
            // US-156 R3: "not needed" decided before the product changed
            var dismissedBefore = marks.Where(m => m.Status == Domain.Mappings.NeedsActionStatus.Dismissed && m.ContextChangedAt is not null)
                .Select(m => m.RequirementId).ToHashSet();
            var currentClassification = (await _classifications.ListAsync(project.Id, cancellationToken))
                .GroupBy(c => c.FrameworkId).ToDictionary(g => g.Key, g => g.Max(c => c.ClassifiedAt));
            var activeDecisions = (await _applicability.ListActiveAsync(project.Id, cancellationToken)).ToDictionary(a => a.RequirementId);
            var fromOldClassification = applicabilitySuggestions
                .Where(s => s.Status == Domain.Mappings.SuggestionStatus.Approved
                    && currentClassification.TryGetValue(s.FrameworkId, out var classifiedAt)
                    && s.ClassifiedAt != classifiedAt
                    && activeDecisions.TryGetValue(s.RequirementId, out var decision)
                    && decision.DecidedAt < classifiedAt)
                .Select(s => s.RequirementId)
                .ToHashSet();

            var result = new List<FrameworkCompliance>();
            foreach (var used in project.Frameworks)
            {
                var framework = frameworks.FirstOrDefault(f => f.Id == used.FrameworkId);
                var version = framework?.Versions.FirstOrDefault(v => v.Id == used.FrameworkVersionId);
                if (framework is null || version is null)
                {
                    continue;
                }

                // US-110: every version's requirements, to show the old text of what waits for review
                var allRequirements = framework.Versions.SelectMany(v => v.Requirements).ToDictionary(r => r.Id);

                var rows = version.Requirements
                    .Select(requirement => new RequirementCoverage(
                        requirement,
                        links.Where(l => l.RequirementId == requirement.Id && workItems.ContainsKey(l.WorkItemId))
                            .Select(l => new LinkedWorkItem(l, workItems[l.WorkItemId]))
                            .OrderBy(l => l.WorkItem.Title, StringComparer.OrdinalIgnoreCase)
                            .ToList(),
                        decisions.GetValueOrDefault(requirement.Id)?.Reason)
                    {
                        NotApplicableNeedsReview = decisions.GetValueOrDefault(requirement.Id)?.NeedsReview ?? false,
                        // US-144 R14: the risk that justifies "not applicable"
                        NotApplicableRisk = decisions.GetValueOrDefault(requirement.Id)?.RiskId is { } riskId
                            && projectRisks.FirstOrDefault(r => r.Id == riskId) is { } justifying
                                ? new Risks.RiskReference(justifying.Id, justifying.Title, justifying.Level)
                                : null,
                        PreviousRequirement = PreviousOf(requirement.Id, links, evidenceLinks, decisions, allRequirements),
                        // US-044 R4: best first
                        Suggestions = pendingSuggestions.Where(s => s.RequirementId == requirement.Id)
                            .OrderByDescending(s => s.Score)
                            .Select(s => new SuggestedWorkItem(s, workItems[s.WorkItemId]))
                            .ToList(),
                        Evidence = evidence.Where(e => evidenceLinks[requirement.Id].Any(l => l.EvidenceId == e.Id))
                            .Select(e => new EvidenceItem(e, e.IsExpiredOn(today))
                            {
                                Check = checks.GetValueOrDefault((e.Id, requirement.Id)), // US-038
                                NeedsReview = evidenceLinks[requirement.Id].Any(l => l.EvidenceId == e.Id && l.NeedsReview),
                                AcceptedFrom = acceptedFrom.TryGetValue(e.Id, out var kind) ? kind : null
                            })
                            .ToList(),
                        EvidenceSuggestions = evidenceSuggestions[requirement.Id].ToList(),
                        RejectedSuggestions = rejectedSuggestions[requirement.Id].OrderByDescending(s => s.DecidedAt)
                            .Select(s => new SuggestedWorkItem(s, workItems[s.WorkItemId])).ToList(),
                        SuggestedEvidence = pendingEvidenceLinks[requirement.Id].OrderByDescending(s => s.Score)
                            .Select(s => new SuggestedEvidence(s, evidenceTitles[s.EvidenceId])).ToList(),
                        Draft = openDrafts[requirement.Id].FirstOrDefault(),
                        HighRisk = highRisk.Contains(requirement.Id),
                        // US-142: the organisation area has no user stories; its policies and other evidence cover
                        EvidenceCovers = project.IsOrganisationArea,
                        // US-204 R5, R8
                        Documentation = Domain.Mappings.DocumentationRules.Resolve(framework, requirement, documentationDecisions.GetValueOrDefault(requirement.Id)),
                        Risks = risksByRequirement.GetValueOrDefault(requirement.Id) ?? [],
                        ApplicabilitySuggestion = pendingApplicability[requirement.Id].OrderByDescending(s => s.CreatedAt).FirstOrDefault(),
                        NeedsActionMark = needsAction[requirement.Id].FirstOrDefault(),
                        DismissedBeforeChange = dismissedBefore.Contains(requirement.Id),
                        NotApplicableFromOldClassification = fromOldClassification.Contains(requirement.Id)
                    })
                    .ToList();

                result.Add(new FrameworkCompliance(framework, version, rows));
            }

            // US-142 R6: a national law (or an implementing act) and the directive cover each other where they match
            // US-115: in the organisation area, where each requirement is met, and the products' proof of those carried out there
            if (project.IsOrganisationArea)
            {
                result = await _scopes.ApplyAsync(organizationId, result, cancellationToken);
            }

            result = NationalLayers.Apply(result);

            // US-037 R5: an approved "Same" match between two frameworks passes coverage on too
            result = CrossMappings.Apply(result, await _crossMappings.ListAsync(project.OrganizationId, cancellationToken), project.Id); // US-206 R3

            // US-020: the pending AI suggestions, best first per story
            var requirements = result.SelectMany(f => f.Requirements).ToDictionary(r => r.Requirement.Id, r => r.Requirement);
            var pending = pendingSuggestions
                .Where(s => requirements.ContainsKey(s.RequirementId))
                .OrderByDescending(s => highRisk.Contains(s.RequirementId)) // US-060 R4
                .ThenBy(s => s.Rank)
                .Select(s => new PendingSuggestion(s, requirements[s.RequirementId]))
                .ToList();

            // US-146 R2: the evidence linked straight to each story
            var evidenceById = evidence.ToDictionary(e => e.Id);
            var storyEvidence = (await _evidenceStories.ListActiveLinksAsync(project.Id, cancellationToken))
                .Where(l => evidenceById.ContainsKey(l.EvidenceId))
                .Select(l => new StoryEvidence(l.WorkItemId, evidenceById[l.EvidenceId]))
                .ToList();

            return new ProjectCompliance(
                result.OrderBy(f => f.Framework.Name, StringComparer.OrdinalIgnoreCase).ToList(),
                workItems.Values.ToList())
            {
                Suggestions = pending,
                StoryEvidence = storyEvidence
            };
        }

        // US-110 R4: the requirement in the earlier version that something waiting for review was carried from
        private static Requirement? PreviousOf(
            Guid requirementId,
            IReadOnlyList<Domain.Mappings.RequirementLink> links,
            ILookup<Guid, Domain.Mappings.EvidenceLink> evidenceLinks,
            Dictionary<Guid, Domain.Mappings.RequirementApplicability> decisions,
            Dictionary<Guid, Requirement> allRequirements)
        {
            var from = links.Where(l => l.RequirementId == requirementId && l.NeedsReview).Select(l => l.CarriedFromRequirementId)
                .Concat(evidenceLinks[requirementId].Where(l => l.NeedsReview).Select(l => l.CarriedFromRequirementId))
                .Append(decisions.GetValueOrDefault(requirementId) is { NeedsReview: true } d ? d.CarriedFromRequirementId : null)
                .FirstOrDefault(id => id is not null);

            return from is { } id ? allRequirements.GetValueOrDefault(id) : null;
        }
    }

    public record ProjectCompliance(IReadOnlyList<FrameworkCompliance> Frameworks, IReadOnlyList<WorkItem> WorkItems)
    {
        // US-020: pending AI suggestions for the project's stories
        public IReadOnlyList<PendingSuggestion> Suggestions { get; init; } = [];

        public IEnumerable<PendingSuggestion> SuggestionsFor(Guid workItemId) => Suggestions.Where(s => s.Suggestion.WorkItemId == workItemId);

        // US-146 R2: the evidence linked straight to the stories
        public IReadOnlyList<StoryEvidence> StoryEvidence { get; init; } = [];

        // US-146 R2: a story's evidence: linked to it, or proving a requirement it covers ("via …"); each once
        public IReadOnlyList<(Domain.Mappings.Evidence Evidence, string Via)> EvidenceOf(Guid workItemId)
        {
            var result = StoryEvidence.Where(s => s.WorkItemId == workItemId).Select(s => (s.Evidence, Via: "linked to the story")).ToList();
            foreach (var row in Frameworks.SelectMany(f => f.Requirements).Where(r => r.Links.Any(l => l.WorkItem.Id == workItemId && !l.Link.NeedsReview)))
            {
                foreach (var item in row.Evidence.Where(e => result.All(x => x.Evidence.Id != e.Evidence.Id)))
                {
                    result.Add((item.Evidence, $"via {row.Requirement.Code}"));
                }
            }

            return result;
        }

        // US-044 R9: the framework (sub-tab) a requirement belongs to
        public FrameworkCompliance? FrameworkOf(Requirement requirement)
            => Frameworks.FirstOrDefault(f => f.Version.Id == requirement.FrameworkVersionId);

        // US-021 R3: per user story, the codes of the requirements it is linked to
        // US-144 R16: with more than one framework, each code is named with its framework, e.g. "CRA I.2(d)", "AI Act Art. 4"
        public IReadOnlyList<string> RequirementCodesOf(Guid workItemId)
            => Frameworks.SelectMany(f => f.Requirements
                    .Where(r => r.Links.Any(l => l.WorkItem.Id == workItemId))
                    .Select(r => Frameworks.Count > 1 ? $"{ComplianceTracker.Application.Frameworks.FrameworkSlugs.Short(f.Framework.Name)} {r.Requirement.Code}" : r.Requirement.Code))
                .Distinct()
                .ToList();
    }

    // One framework version the project follows, with its requirements in the document's order
    public record FrameworkCompliance(Framework Framework, FrameworkVersion Version, IReadOnlyList<RequirementCoverage> Requirements)
    {
        // US-043 R6: requirements that are not applicable do not count. US-143 R6: nor do recommendations, which have
        // their own count.
        public int Total => Requirements.Count(r => r.IsApplicable && !r.Requirement.IsRecommendation);
        public int Covered => Requirements.Count(r => r.IsApplicable && !r.Requirement.IsRecommendation && r.IsCovered);

        // US-143 R6: "3 of 9 recommendations followed"
        public int Recommendations => Requirements.Count(r => r.IsApplicable && r.Requirement.IsRecommendation);
        public int RecommendationsFollowed => Requirements.Count(r => r.IsApplicable && r.Requirement.IsRecommendation && r.IsCovered);
        public int NotApplicable => Requirements.Count(r => !r.IsApplicable);

        // US-110: requirements with something carried over that waits for review
        public int NeedsReview => Requirements.Count(r => r.NeedsReview);

        // US-044 R1: the applicable requirements without a link, and the pending AI suggestions for applicable ones
        public int NotCovered => Total - Covered;
        public int SuggestionCount => Requirements.Where(r => r.IsApplicable).Sum(r => r.Suggestions.Count);

        // US-060 R6: pending "not applicable" suggestions. US-061 R3: decisions to look at after a new classification.
        public int ApplicabilitySuggestionCount => Requirements.Count(r => r.ApplicabilitySuggestion is not null);

        // US-155: the requirements marked as needing action
        public int NeedsActionCount => Requirements.Count(r => r.NeedsAction is not null);
        public int OldClassificationDecisions => Requirements.Count(r => r.NotApplicableFromOldClassification);

        // US-057 R4: applicable requirements with at least one evidence that has not expired
        public int WithEvidence => Requirements.Count(r => r.HasEvidence);

        // US-058: suggestions from tests and pull requests that wait for a person
        public int EvidenceSuggestionCount => Requirements.Sum(r => r.PendingEvidenceSuggestions.Count());

        // e.g. "12 of 20 requirements covered (60 %), 2 not applicable"
        public string CoverageText
            => $"{Covered} of {Total} requirements covered ({Percent} %)" + (NotApplicable > 0 ? $", {NotApplicable} not applicable" : "")
               + (Recommendations > 0 ? $" · {RecommendationsFollowed} of {Recommendations} recommendations followed" : "");

        // US-021 R4: rounded to whole per cent; 0 when there are no requirements
        public int Percent => Total == 0 ? 0 : (int)Math.Round(100.0 * Covered / Total, MidpointRounding.AwayFromZero);
    }

    // NotApplicableReason: set when the requirement does not apply to the project (US-043)
    public record RequirementCoverage(Requirement Requirement, IReadOnlyList<LinkedWorkItem> Links, string? NotApplicableReason = null)
    {
        public bool IsApplicable => NotApplicableReason is null;

        // US-021 R2, R5: covered when at least one active link exists. US-110 R3: a link waiting for review does not count.
        // US-142: in the organisation area, evidence that counts covers too; and coverage can come through another layer.
        public bool IsCovered => IsOwnCovered || CoveredThrough is not null;

        // US-204 R3, R9: in the organisation area only evidence that proves it covers, not documentation alone.
        // US-115: or every product that carries it out has proven it.
        public bool IsOwnCovered => Links.Any(l => !l.Link.NeedsReview) || (EvidenceCovers && IsProven) || CarriedOut is { IsComplete: true };

        // US-115 R2: where the requirement is met, in the organisation area only; null elsewhere
        public Domain.Mappings.RequirementScope? Scope { get; init; }
        public string? ScopeReason { get; init; }

        // US-115 "up": for a requirement carried out in the projects, which products have proven it
        public Domain.Mappings.CarriedOutStatus? CarriedOut { get; init; }

        // US-142: evidence covers the requirement (the organisation area)
        public bool EvidenceCovers { get; init; }

        // US-142 R6: covered through the matching requirement of another layer, e.g. "NIS2 Art. 21(2)(b)"; null otherwise
        public string? CoveredThrough { get; init; }

        // US-110 R3: linked, but only by links that wait for review: "Covered, needs review"
        public bool IsCoveredNeedingReview => !IsCovered && Links.Count > 0;

        // US-110: the "not applicable" decision waits for review
        public bool NotApplicableNeedsReview { get; init; }

        // US-110 R4: the requirement in the earlier version, for the old text
        public Requirement? PreviousRequirement { get; init; }

        // US-145 R6: rejected story suggestions for this requirement, so a person can take one back
        public IReadOnlyList<SuggestedWorkItem> RejectedSuggestions { get; init; } = [];

        // US-106: the AI's pending suggestions of the project's evidence for this requirement, best first
        public IReadOnlyList<SuggestedEvidence> SuggestedEvidence { get; init; } = [];

        // US-106 R3: the AI's open story draft for this requirement
        public Domain.Mappings.StoryDraft? Draft { get; init; }

        // US-144 R14: the project's risk that justifies "not applicable"; null when none was named
        public Risks.RiskReference? NotApplicableRisk { get; init; }

        // US-110: something on this requirement was carried over and waits for a person
        public bool NeedsReview => Links.Any(l => l.Link.NeedsReview) || Evidence.Any(e => e.NeedsReview) || NotApplicableNeedsReview;

        // US-060 R4: named by a measure of an open High or Critical risk
        public bool HighRisk { get; init; }

        // US-124 R2: the open risks that reach this requirement, highest first
        public IReadOnlyList<Risks.RiskReference> Risks { get; init; } = [];

        // US-060 R6: the AI suggests that the requirement does not apply; a person decides
        public Domain.Mappings.ApplicabilitySuggestion? ApplicabilitySuggestion { get; init; }

        // US-156 R3: a person said "not needed" before the product changed; the decision stands, to be looked at again
        public bool DismissedBeforeChange { get; init; }

        // US-155: the AI's open "needs action" mark, if any
        public Domain.Mappings.NeedsActionSuggestion? NeedsActionMark { get; init; }

        // US-155 R5: shown as "Needs action" only while the requirement applies and nothing covers it
        public Domain.Mappings.NeedsActionSuggestion? NeedsAction => IsApplicable && !IsCovered && !IsCoveredNeedingReview ? NeedsActionMark : null;

        // US-061 R3: not applicable from a suggestion that relied on an earlier classification
        public bool NotApplicableFromOldClassification { get; init; }

        // US-044 R4: the pending AI suggestions for this requirement, best first
        public IReadOnlyList<SuggestedWorkItem> Suggestions { get; init; } = [];

        public bool HasSuggestions => IsApplicable && Suggestions.Count > 0;

        // US-057: the evidence on this requirement, newest first. R3, R8: expired or not applicable does not count.
        public IReadOnlyList<EvidenceItem> Evidence { get; init; } = [];

        // US-038 R3: evidence a person agreed does not cover the requirement no longer counts
        public bool HasEvidence => IsApplicable && Evidence.Any(e => e.Counts);

        // US-204 R5, R8: whether documentation alone is enough, why, and whether that is the built-in mark
        public (bool Enough, string? Reason, bool BuiltIn) Documentation { get; init; }

        public bool DocumentationIsEnough => Documentation.Enough;

        // US-204 R2: the evidence that counts, by kind
        public bool HasProof => IsApplicable && Evidence.Any(e => e.Counts && e.Evidence.Kind == Domain.Mappings.EvidenceKind.Proof);
        public bool HasDocumentation => IsApplicable && Evidence.Any(e => e.Counts && e.Evidence.Kind == Domain.Mappings.EvidenceKind.Documentation);

        // US-204 R3, R4, R5, R6: proof that has not expired, or documentation where documentation is enough
        public bool IsProven => HasProof || (DocumentationIsEnough && HasDocumentation);

        // R3, R6, R9: only documentation counts, and it is not enough
        public bool IsDocumentedOnly => HasDocumentation && !IsProven;

        // R7: the two lists, newest first as the evidence
        public IReadOnlyList<EvidenceItem> DocumentedBy => Evidence.Where(e => e.Evidence.Kind == Domain.Mappings.EvidenceKind.Documentation).ToList();
        public IReadOnlyList<EvidenceItem> ProvenBy => Evidence.Where(e => e.Evidence.Kind == Domain.Mappings.EvidenceKind.Proof).ToList();

        // R9: "Proven", "Documented – proof missing", or null when there is no evidence that counts
        public string? ProofState => !IsApplicable ? null : IsProven ? "Proven" : IsDocumentedOnly ? DocumentedProofMissing : null;

        public const string DocumentedProofMissing = "Documented – proof missing";

        // US-058 R6: pending suggestions from tests and pull requests, and blocked ones (failing tests); none when not applicable
        public IReadOnlyList<Domain.Mappings.EvidenceSuggestion> EvidenceSuggestions { get; init; } = [];

        public IEnumerable<Domain.Mappings.EvidenceSuggestion> PendingEvidenceSuggestions
            => IsApplicable ? EvidenceSuggestions.Where(s => s.IsPending) : [];

        // R2: the failing tests of the newest blocked run, e.g. "1 failing test"
        public int FailingTests
            => IsApplicable ? EvidenceSuggestions.Where(s => s.Status == Domain.Mappings.EvidenceSuggestionStatus.Blocked).Select(s => s.FailingCount).FirstOrDefault() : 0;
    }

    public record EvidenceItem(Domain.Mappings.Evidence Evidence, bool IsExpired)
    {
        // US-110: the link to this requirement waits for review after a version change
        public bool NeedsReview { get; init; }

        // US-144 R2: the evidence was accepted from a suggestion of a test run or a pull request (US-058); null otherwise
        public Domain.Mappings.EvidenceSourceKind? AcceptedFrom { get; init; }

        // US-038: the AI's newest check of this evidence on this requirement, and the person's decision; null when never checked
        public Domain.Mappings.EvidenceCheck? Check { get; init; }

        // US-057 R3, US-110, US-038 R3: not expired, not waiting for review, and not refuted by a person
        public bool Counts => !IsExpired && !NeedsReview && Check?.RefutesEvidence != true;
    }

    public record SuggestedWorkItem(Domain.Mappings.MappingSuggestion Suggestion, WorkItem WorkItem);

    // The link itself is kept for the traceability matrix (US-052): source, when and by whom
    // US-106: a piece of the project's evidence the AI suggests for a requirement
    public record SuggestedEvidence(Domain.Mappings.EvidenceLinkSuggestion Suggestion, Domain.Mappings.Evidence Evidence);

    // US-146: one piece of evidence linked straight to a story
    public record StoryEvidence(Guid WorkItemId, Domain.Mappings.Evidence Evidence);

    public record LinkedWorkItem(Domain.Mappings.RequirementLink Link, WorkItem WorkItem)
    {
        public Guid LinkId => Link.Id;
    }

    public record PendingSuggestion(Domain.Mappings.MappingSuggestion Suggestion, Requirement Requirement);
}
