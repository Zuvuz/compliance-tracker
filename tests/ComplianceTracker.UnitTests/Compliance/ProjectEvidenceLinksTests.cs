using System.Text;
using ComplianceTracker.Application.ActivityLog;
using ComplianceTracker.Application.Common;
using ComplianceTracker.Application.Compliance;
using ComplianceTracker.Application.Frameworks;
using ComplianceTracker.Application.Organizations;
using ComplianceTracker.Application.Projects;
using ComplianceTracker.Domain.ActivityLog;
using ComplianceTracker.Domain.Common;
using ComplianceTracker.Domain.Frameworks;
using ComplianceTracker.Domain.Mappings;
using ComplianceTracker.Domain.Organizations;
using ComplianceTracker.Domain.Projects;
using ComplianceTracker.Domain.Users;

namespace ComplianceTracker.UnitTests.Compliance;

// Edge-case unit tests of US-240: the one home of a project's evidence links (ProjectEvidenceLinks). Arrange / Act / Assert.
public class ProjectEvidenceLinksTests
{
    private static readonly UserIdentity Anna = new("anna-sub", "Anna", "anna@acme.test");
    private static readonly UserIdentity Ole = new("ole-sub", "Ole", "ole@acme.test"); // an auditor: reads everything, changes nothing
    private static readonly DateTime Monday = new(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc);

    // ---------------------------------------------------------- In-memory fakes (only what the module calls)

    private sealed class SignedIn(UserIdentity identity) : ICurrentUser
    {
        public UserIdentity Identity => identity;
        public bool IsSystemAdmin => false;
    }

    private sealed class Organizations(Organization organization) : IOrganizationRepository
    {
        public Task<bool> CvrExistsAsync(string cvr, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddAsync(Organization organization, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Organization?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult<Organization?>(id == organization.Id ? organization : null);
        public Task<IReadOnlyList<Organization>> ListAllAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Organization>>([organization]);
        public Task<IReadOnlyList<Membership>> ListMembershipsAsync(string externalId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Membership>>(organization.Members.FirstOrDefault(u => u.ExternalId == externalId) is { } user
                ? [new Membership(organization.Id, organization.Name, user.Role)]
                : []);
        public Task<string?> FormerOrganizationNameAsync(string externalId, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
    }

    private sealed class Projects(Project project) : IProjectRepository
    {
        public Task<Project?> GetAsync(Guid organizationId, Guid projectId, CancellationToken cancellationToken = default)
            => Task.FromResult(project.OrganizationId == organizationId && project.Id == projectId ? project : null);

        public Task<bool> NameExistsAsync(Guid organizationId, string name, Guid? exceptProjectId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddAsync(Project project, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Project>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Project?> GetOrganisationAreaAsync(Guid organizationId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Project>> ListUsingFrameworkAsync(Guid organizationId, Guid frameworkId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> ListIdsLinkedToGitHubAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> ListIdsLinkedToAzureDevOpsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Project?> GetForSyncAsync(Guid projectId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class Frameworks(params Framework[] frameworks) : IFrameworkRepository
    {
        public Task<IReadOnlyList<Framework>> ListAvailableWithRequirementsAsync(Guid organizationId, IReadOnlyCollection<Guid> frameworkIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Framework>>(frameworks.Where(f => frameworkIds.Contains(f.Id)).ToList());

        public Task<bool> NameExistsAsync(Guid organizationId, string name, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddAsync(Framework framework, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddDocumentAsync(Guid frameworkVersionId, byte[] content, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Framework?> GetAsync(Guid organizationId, Guid frameworkId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Framework?> GetByVersionWithRequirementsAsync(Guid organizationId, Guid frameworkVersionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Framework?> GetAvailableByVersionWithRequirementsAsync(Guid organizationId, Guid frameworkVersionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Requirement?> GetRequirementAsync(Guid requirementId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Framework>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Framework?> GetAvailableAsync(Guid organizationId, Guid frameworkId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Framework>> ListBuiltInAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Framework?> GetBuiltInAsync(Guid frameworkId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<OrganizationFramework?> GetActiveSelectionAsync(Guid organizationId, Guid frameworkVersionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddSelectionAsync(OrganizationFramework selection, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<(FrameworkVersion Version, byte[] Content)?> GetDocumentAsync(Guid organizationId, Guid frameworkVersionId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class Applicability : IRequirementApplicabilityRepository
    {
        public List<RequirementApplicability> Decisions { get; } = [];

        public Task<IReadOnlyList<RequirementApplicability>> ListActiveAsync(Guid projectId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<RequirementApplicability>>(Decisions.Where(d => d.ProjectId == projectId).ToList());

        public Task<IReadOnlyList<RequirementApplicability>> ListActiveForProjectsAsync(IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddAsync(RequirementApplicability applicability, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class EvidenceStore : IEvidenceRepository
    {
        public List<Evidence> Evidence { get; } = [];
        public List<EvidenceLink> Links { get; } = [];

        public Task<Evidence?> GetAsync(Guid projectId, Guid evidenceId, CancellationToken cancellationToken = default)
            => Task.FromResult(Evidence.FirstOrDefault(e => e.ProjectId == projectId && e.Id == evidenceId && e.IsActive));

        public Task<Evidence?> GetRemovedAsync(Guid projectId, Guid evidenceId, CancellationToken cancellationToken = default)
            => Task.FromResult(Evidence.FirstOrDefault(e => e.ProjectId == projectId && e.Id == evidenceId && !e.IsActive));

        public Task<IReadOnlyList<EvidenceLink>> ListRemovedLinksAsync(Guid projectId, Guid evidenceId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<EvidenceLink>>(Links.Where(l => l.ProjectId == projectId && l.EvidenceId == evidenceId && !l.IsActive).ToList());

        public Task<IReadOnlyList<EvidenceLink>> ListActiveLinksAsync(Guid projectId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<EvidenceLink>>(Links.Where(l => l.ProjectId == projectId && l.IsActive).ToList());

        public Task AddLinkAsync(EvidenceLink link, CancellationToken cancellationToken = default)
        {
            Links.Add(link);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Evidence>> ListActiveAsync(Guid projectId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Evidence>> ListActiveForProjectsAsync(IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddAsync(Evidence evidence, byte[]? content, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<byte[]?> GetContentAsync(Guid evidenceId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<(EvidenceLink Link, Evidence Evidence)>> ListLinksToAsync(
            IReadOnlyCollection<Guid> projectIds, IReadOnlyCollection<Guid> requirementIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class Suggestions : IEvidenceLinkSuggestionRepository
    {
        public List<EvidenceLinkSuggestion> All { get; } = [];

        public Task<IReadOnlyList<EvidenceLinkSuggestion>> ListAsync(Guid projectId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<EvidenceLinkSuggestion>>(All.Where(s => s.ProjectId == projectId).ToList());

        public Task<IReadOnlyList<EvidenceLinkSuggestion>> ListForProjectsAsync(IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddRangeAsync(IEnumerable<EvidenceLinkSuggestion> suggestions, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<EvidenceLinkSuggestion>> ListWithoutRationaleAsync(int take, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class Log : IActivityLogger
    {
        public List<(ActivityAction Action, string? Details)> Entries { get; } = [];

        public Task LogAsync(ActivityAction action, Guid? subjectId, string? details, CancellationToken cancellationToken = default)
        {
            Entries.Add((action, details));
            return Task.CompletedTask;
        }

        public Task LogAsync(ActivityAction action, Guid? subjectId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task LogAsync(Guid organizationId, Guid userId, ActivityAction action, Guid? subjectId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task LogAsync(Guid organizationId, Guid userId, ActivityAction action, string details, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task LogSystemAsync(Guid organizationId, ActivityAction action, Guid? subjectId, string? details, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task LogAsAsync(Guid organizationId, User user, ActivityAction action, Guid? subjectId, string? details, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class UnitOfWork : IUnitOfWork
    {
        public int Saves { get; private set; }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Saves++;
            return Task.CompletedTask;
        }
    }

    private sealed class Clock : TimeProvider
    {
        public DateTime Now { get; set; } = Monday;
        public override DateTimeOffset GetUtcNow() => new(Now);
    }

    // ---------------------------------------------------------- A project following one framework with three requirements

    private sealed class World
    {
        public Organization Acme { get; }
        public Project Portal { get; }
        public Framework Cra { get; }
        public Framework Other { get; }
        public Applicability Applicability { get; } = new();
        public EvidenceStore Evidence { get; } = new();
        public Suggestions Suggestions { get; } = new();
        public Log Log { get; } = new();
        public UnitOfWork UnitOfWork { get; } = new();
        public Clock Clock { get; } = new();
        public ProjectEvidenceLinks Links { get; }

        public World(UserIdentity? signedIn = null)
        {
            Acme = Organization.Create("Acme ApS", "12345678", Sector.DigitalInfrastructure, OrganizationSize.Small, Anna);
            Acme.AddMember(Ole, UserRole.Auditor);
            Cra = Catalogue(Acme.Id, "CRA", "I.2(a)", "I.2(b)", "I.2(d)");
            Other = Catalogue(Acme.Id, "Other", "O-1");
            Portal = Project.Create(Acme.Id, "Acme Portal", null, "A customer portal", null, LifecyclePhase.Development);
            Portal.UseFramework(Cra, Cra.LatestVersion, AnnaId, Monday);

            var access = new ProjectAccess(new CurrentMember(new SignedIn(signedIn ?? Anna), new Organizations(Acme), TimeProvider.System), new Projects(Portal));
            Links = new ProjectEvidenceLinks(access, new Frameworks(Cra, Other), Applicability, Evidence, Suggestions, Log, UnitOfWork, Clock);
        }

        public Guid AnnaId => Acme.Members.First(m => m.ExternalId == Anna.ExternalId).Id;

        public Requirement Requirement(string code)
            => Cra.LatestVersion.Requirements.Concat(Other.LatestVersion.Requirements).First(r => r.Code == code);

        public Evidence AddEvidence(string title)
        {
            var evidence = Domain.Mappings.Evidence.ForLink(Portal.Id, title, "https://acme.test/" + Guid.NewGuid(), null, AnnaId, UserRole.Admin, Monday);
            Evidence.Evidence.Add(evidence);
            return evidence;
        }

        // US-136: the organisation's document as evidence in the project
        public Evidence AddOrganisationEvidence(string title)
        {
            var file = EvidenceFile.Create("policy.pdf", Encoding.ASCII.GetBytes("%PDF-1.4 policy"));
            var document = OrganisationDocument.Create(Acme.Id, OrganisationDocumentKind.Policy, title, AnnaId, "v1", file, null, AnnaId, Monday);
            var evidence = Domain.Mappings.Evidence.FromOrganisation(Portal.Id, document, Monday);
            Evidence.Evidence.Add(evidence);
            return evidence;
        }

        public EvidenceLink Linked(Evidence evidence, string code)
        {
            var link = EvidenceLink.Create(Portal.Id, evidence.Id, Requirement(code).Id, AnnaId, UserRole.Admin, Monday);
            Evidence.Links.Add(link);
            return link;
        }

        public EvidenceLinkSuggestion Suggested(Evidence evidence, string code)
        {
            var suggestion = EvidenceLinkSuggestion.Create(Portal.Id, evidence.Id, Requirement(code).Id, 0.8, 1, "embed", "evidence-v1", Monday);
            Suggestions.All.Add(suggestion);
            return suggestion;
        }

        public void NotApplicable(string code)
            => Applicability.Decisions.Add(RequirementApplicability.NotApplicable(Portal.Id, Requirement(code).Id, "Not in scope", AnnaId, Monday));

        public string CodeOf(Guid requirementId) => Cra.LatestVersion.Requirements.First(r => r.Id == requirementId).Code;

        public IEnumerable<EvidenceLink> ActiveLinks(Evidence evidence) => Evidence.Links.Where(l => l.EvidenceId == evidence.Id && l.IsActive);
    }

    private static Framework Catalogue(Guid organizationId, string name, params string[] codes)
    {
        var bytes = new byte[100];
        Encoding.ASCII.GetBytes("%PDF-").CopyTo(bytes, 0);
        var framework = Framework.Create(organizationId, name, CatalogFile.Create("f.pdf", bytes), Guid.NewGuid(), Monday);
        foreach (var code in codes)
        {
            framework.LatestVersion.AddRequirement(code, $"Title {code}", null);
        }

        framework.LatestVersion.Activate(Guid.NewGuid(), Monday);
        return framework;
    }

    // ---------------------------------------------------------- Link one requirement (R1, R3, R4)

    [Fact]
    public async Task Linking_one_requirement_makes_a_manual_link_logs_it_and_saves_once()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");

        await world.Links.LinkAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id);

        var link = Assert.Single(world.ActiveLinks(policy));
        Assert.Equal(world.Requirement("I.2(d)").Id, link.RequirementId);
        Assert.Equal(LinkSource.Manual, link.Source);
        Assert.Equal((ActivityAction.EvidenceLinked, "I.2(d): Access policy"), Assert.Single(world.Log.Entries));
        Assert.Equal(1, world.UnitOfWork.Saves);
    }

    [Fact]
    public async Task Linking_one_requirement_twice_says_it_is_already_linked()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(d)");

        var error = await Assert.ThrowsAsync<DomainException>(() => world.Links.LinkAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id));

        Assert.Equal("Access policy is already linked to I.2(d)", error.Message);
        Assert.Single(world.ActiveLinks(policy));
        Assert.Empty(world.Log.Entries);
        Assert.Equal(0, world.UnitOfWork.Saves);
    }

    [Fact]
    public async Task A_link_that_was_removed_can_be_made_again()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(d)").Remove(world.AnnaId, Monday);

        await world.Links.LinkAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id);

        Assert.Single(world.ActiveLinks(policy));
        Assert.Equal(2, world.Evidence.Links.Count); // the old one is kept as history
    }

    [Fact]
    public async Task A_requirement_that_does_not_apply_cannot_get_evidence()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.NotApplicable("I.2(d)");

        var error = await Assert.ThrowsAsync<DomainException>(() => world.Links.LinkAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id));

        Assert.Equal("I.2(d) does not apply to the project", error.Message);
        Assert.Empty(world.Evidence.Links);
    }

    [Fact]
    public async Task A_requirement_outside_the_projects_frameworks_cannot_get_evidence()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");

        var error = await Assert.ThrowsAsync<DomainException>(() => world.Links.LinkAsync(world.Portal.Id, policy.Id, world.Requirement("O-1").Id));

        Assert.Equal("The requirement is not in a framework version the project follows", error.Message);
        Assert.Empty(world.Evidence.Links);
    }

    [Fact]
    public async Task The_requirement_is_checked_before_the_evidence()
    {
        var world = new World();

        var error = await Assert.ThrowsAsync<DomainException>(() => world.Links.LinkAsync(world.Portal.Id, Guid.NewGuid(), world.Requirement("O-1").Id));

        Assert.Equal("The requirement is not in a framework version the project follows", error.Message);
    }

    [Fact]
    public async Task Unknown_evidence_is_not_found()
    {
        var world = new World();

        var error = await Assert.ThrowsAsync<DomainException>(() => world.Links.LinkAsync(world.Portal.Id, Guid.NewGuid(), world.Requirement("I.2(d)").Id));

        Assert.Equal("Evidence not found", error.Message);
    }

    [Fact]
    public async Task Another_projects_id_is_not_found()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");

        var error = await Assert.ThrowsAsync<DomainException>(() => world.Links.LinkAsync(Guid.NewGuid(), policy.Id, world.Requirement("I.2(d)").Id));

        Assert.Equal(ProjectAccess.NotFound, error.Message);
    }

    // ---------------------------------------------------------- Link several requirements (R1)

    [Fact]
    public async Task Linking_several_skips_the_ones_already_linked_and_links_the_rest()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(a)");

        await world.Links.LinkManyAsync(world.Portal.Id, policy.Id, [world.Requirement("I.2(a)").Id, world.Requirement("I.2(b)").Id, world.Requirement("I.2(b)").Id]);

        Assert.Equal(["I.2(a)", "I.2(b)"], world.ActiveLinks(policy).Select(l => world.CodeOf(l.RequirementId)).OrderBy(c => c));
        Assert.Equal((ActivityAction.EvidenceLinked, "I.2(b): Access policy"), Assert.Single(world.Log.Entries));
        Assert.Equal(1, world.UnitOfWork.Saves);
    }

    [Fact]
    public async Task Linking_several_that_are_all_linked_already_changes_nothing()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(a)");

        await world.Links.LinkManyAsync(world.Portal.Id, policy.Id, [world.Requirement("I.2(a)").Id]);

        Assert.Single(world.ActiveLinks(policy));
        Assert.Empty(world.Log.Entries);
    }

    [Fact]
    public async Task Linking_several_needs_at_least_one_requirement()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");

        var error = await Assert.ThrowsAsync<DomainException>(() => world.Links.LinkManyAsync(world.Portal.Id, policy.Id, []));

        Assert.Equal("Choose at least one requirement", error.Message);
    }

    [Fact]
    public async Task Linking_several_stops_at_a_requirement_that_does_not_apply()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.NotApplicable("I.2(b)");

        var error = await Assert.ThrowsAsync<DomainException>(
            () => world.Links.LinkManyAsync(world.Portal.Id, policy.Id, [world.Requirement("I.2(a)").Id, world.Requirement("I.2(b)").Id]));

        Assert.Equal("I.2(b) does not apply to the project", error.Message);
        Assert.Equal(0, world.UnitOfWork.Saves);
    }

    [Fact]
    public async Task Linking_several_refuses_a_requirement_outside_the_projects_frameworks()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");

        var error = await Assert.ThrowsAsync<DomainException>(() => world.Links.LinkManyAsync(world.Portal.Id, policy.Id, [world.Requirement("O-1").Id]));

        Assert.Equal("The requirement is not in a framework version the project follows", error.Message);
    }

    // ---------------------------------------------------------- R2: a link by hand replaces the AI's pending suggestion

    [Fact]
    public async Task Linking_one_by_hand_replaces_the_pending_suggestion_for_that_pair_only()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        var other = world.AddEvidence("Backup plan");
        var same = world.Suggested(policy, "I.2(d)");
        var otherRequirement = world.Suggested(policy, "I.2(a)");
        var otherEvidence = world.Suggested(other, "I.2(d)");

        await world.Links.LinkAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id);

        Assert.Equal(SuggestionStatus.Replaced, same.Status);
        Assert.True(otherRequirement.IsPending);
        Assert.True(otherEvidence.IsPending);
    }

    [Fact]
    public async Task Linking_several_by_hand_replaces_the_pending_suggestions_of_the_linked_pairs()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        var linked = world.Suggested(policy, "I.2(b)");
        var notChosen = world.Suggested(policy, "I.2(a)");

        await world.Links.LinkManyAsync(world.Portal.Id, policy.Id, [world.Requirement("I.2(b)").Id]);

        Assert.Equal(SuggestionStatus.Replaced, linked.Status);
        Assert.True(notChosen.IsPending);
    }

    [Fact]
    public async Task A_suggestion_that_was_decided_stays_decided_when_linked_by_hand()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        var rejected = world.Suggested(policy, "I.2(d)");
        rejected.Reject(RejectionReason.NotRelevant, null, world.AnnaId, Monday, UserRole.Admin);

        await world.Links.LinkAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id);

        Assert.Equal(SuggestionStatus.Rejected, rejected.Status);
    }

    [Fact]
    public async Task An_ai_approval_links_with_its_source_and_replaces_no_other_suggestion()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        var pending = world.Suggested(policy, "I.2(d)");
        var user = world.Acme.Members.First();

        await world.Links.ApproveAsync(world.Portal, user, policy, world.Requirement("I.2(d)"), "high confidence");

        Assert.Equal(LinkSource.AiApproved, Assert.Single(world.ActiveLinks(policy)).Source);
        Assert.True(pending.IsPending); // the caller decides its own suggestion
        Assert.Equal((ActivityAction.EvidenceLinkApproved, "I.2(d): Access policy (high confidence)"), Assert.Single(world.Log.Entries));
        Assert.Equal(0, world.UnitOfWork.Saves); // the caller saves
    }

    [Fact]
    public async Task An_ai_approval_of_a_pair_linked_already_adds_no_second_link_but_is_logged()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(d)");

        await world.Links.ApproveAsync(world.Portal, world.Acme.Members.First(), policy, world.Requirement("I.2(d)"), "high confidence");

        Assert.Equal(LinkSource.Manual, Assert.Single(world.ActiveLinks(policy)).Source);
        Assert.Equal(ActivityAction.EvidenceLinkApproved, Assert.Single(world.Log.Entries).Action);
    }

    // ---------------------------------------------------------- Unlink and remove (R4, history kept)

    [Fact]
    public async Task Unlinking_keeps_the_link_as_history_and_logs_it()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        var link = world.Linked(policy, "I.2(d)");

        await world.Links.UnlinkAsync(world.Portal.Id, link.Id);

        Assert.False(link.IsActive);
        Assert.Contains(link, world.Evidence.Links);
        Assert.True(policy.IsActive); // the Evidence tab keeps the evidence
        Assert.Equal((ActivityAction.EvidenceUnlinked, "I.2(d): Access policy"), Assert.Single(world.Log.Entries));
    }

    [Fact]
    public async Task Unlinking_an_unknown_link_says_so()
    {
        var world = new World();

        var error = await Assert.ThrowsAsync<DomainException>(() => world.Links.UnlinkAsync(world.Portal.Id, Guid.NewGuid()));

        Assert.Equal("The link was not found", error.Message);
    }

    [Fact]
    public async Task Taking_off_the_last_requirement_removes_the_evidence()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        var link = world.Linked(policy, "I.2(d)");

        await world.Links.UnlinkRequirementAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id);

        Assert.False(link.IsActive);
        Assert.False(policy.IsActive);
        Assert.Equal((ActivityAction.EvidenceRemoved, "I.2(d): Access policy"), Assert.Single(world.Log.Entries));
    }

    [Fact]
    public async Task Taking_off_the_last_requirement_replaces_the_pending_suggestions_of_that_evidence_only()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(d)");
        var pending = world.Suggested(policy, "I.2(a)");
        var otherEvidence = world.Suggested(world.AddEvidence("Backup plan"), "I.2(a)");

        await world.Links.UnlinkRequirementAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id);

        Assert.Equal(SuggestionStatus.Replaced, pending.Status);
        Assert.True(otherEvidence.IsPending);
    }

    [Fact]
    public async Task Taking_off_one_of_several_requirements_keeps_the_pending_suggestions()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(d)");
        world.Linked(policy, "I.2(a)");
        var pending = world.Suggested(policy, "I.2(b)");

        await world.Links.UnlinkRequirementAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id);

        Assert.True(pending.IsPending);
    }

    [Fact]
    public async Task Taking_off_one_of_several_requirements_keeps_the_evidence()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        var link = world.Linked(policy, "I.2(d)");
        world.Linked(policy, "I.2(a)");

        await world.Links.UnlinkRequirementAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id);

        Assert.False(link.IsActive);
        Assert.True(policy.IsActive);
        Assert.Equal((ActivityAction.EvidenceUnlinked, "I.2(d): Access policy"), Assert.Single(world.Log.Entries));
    }

    [Fact]
    public async Task Taking_off_a_requirement_that_is_not_linked_says_so()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(a)");

        var error = await Assert.ThrowsAsync<DomainException>(
            () => world.Links.UnlinkRequirementAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id));

        Assert.Equal("The evidence is not linked to the requirement", error.Message);
        Assert.True(policy.IsActive);
    }

    [Fact]
    public async Task Removing_evidence_keeps_its_links_as_history_and_replaces_its_suggestions()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        var link = world.Linked(policy, "I.2(d)");
        var pending = world.Suggested(policy, "I.2(a)");

        await world.Links.RemoveAsync(world.Portal.Id, policy.Id);

        Assert.False(policy.IsActive);
        Assert.True(link.IsActive); // as today: the links stay with the removed evidence
        Assert.Equal(SuggestionStatus.Replaced, pending.Status);
        Assert.Equal((ActivityAction.EvidenceRemoved, "Access policy"), Assert.Single(world.Log.Entries));
    }

    [Fact]
    public async Task Taking_off_the_last_requirement_leaves_a_decided_suggestion_as_it_was()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(d)");
        var rejected = world.Suggested(policy, "I.2(a)");
        rejected.Reject(RejectionReason.NotRelevant, null, world.AnnaId, Monday, UserRole.Admin);

        await world.Links.UnlinkRequirementAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id);

        Assert.Equal(SuggestionStatus.Rejected, rejected.Status);
    }

    // ---------------------------------------------------------- US-174: Undo of taking evidence off a requirement

    // "Access policy" is taken off I.2(d), its only requirement, so it is removed too
    private static async Task<(Evidence Policy, Func<Task> Undo)> RemovedWithItsLastLink(World world)
    {
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(d)");
        var id = world.Requirement("I.2(d)").Id;
        await world.Links.UnlinkRequirementAsync(world.Portal.Id, policy.Id, id);
        return (policy, () => world.Links.UndoUnlinkRequirementAsync(world.Portal.Id, policy.Id, id));
    }

    [Fact]
    public async Task Undo_brings_back_the_evidence_linked_to_the_same_requirement()
    {
        var world = new World();
        var (policy, undo) = await RemovedWithItsLastLink(world);

        await undo();

        Assert.True(policy.IsActive);
        Assert.Equal(world.Requirement("I.2(d)").Id, Assert.Single(world.ActiveLinks(policy)).RequirementId);
        Assert.Equal(2, world.Evidence.Links.Count); // the removed link is kept as history
        Assert.Equal([(ActivityAction.EvidenceRemoved, "I.2(d): Access policy"), (ActivityAction.EvidenceRestored, "I.2(d): Access policy")], world.Log.Entries);
        Assert.Equal(2, world.UnitOfWork.Saves);
    }

    [Fact]
    public async Task Undo_does_not_bring_back_the_suggestions()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(d)");
        var pending = world.Suggested(policy, "I.2(a)");
        var id = world.Requirement("I.2(d)").Id;
        await world.Links.UnlinkRequirementAsync(world.Portal.Id, policy.Id, id);

        await world.Links.UndoUnlinkRequirementAsync(world.Portal.Id, policy.Id, id);

        Assert.Equal(SuggestionStatus.Replaced, pending.Status);
    }

    [Fact]
    public async Task Undo_of_evidence_that_stayed_makes_the_link_as_by_hand()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(d)");
        world.Linked(policy, "I.2(a)");
        var id = world.Requirement("I.2(d)").Id;
        await world.Links.UnlinkRequirementAsync(world.Portal.Id, policy.Id, id);

        await world.Links.UndoUnlinkRequirementAsync(world.Portal.Id, policy.Id, id);

        Assert.Equal(2, world.ActiveLinks(policy).Count());
        Assert.Equal((ActivityAction.EvidenceLinked, "I.2(d): Access policy"), world.Log.Entries.Last());
    }

    [Fact]
    public async Task Undo_twice_gives_no_second_link()
    {
        var world = new World();
        var (policy, undo) = await RemovedWithItsLastLink(world);
        await undo();

        var error = await Assert.ThrowsAsync<DomainException>(undo);

        Assert.Equal("Access policy is already linked to I.2(d)", error.Message);
        Assert.Single(world.ActiveLinks(policy));
        Assert.Equal(2, world.UnitOfWork.Saves);
    }

    [Theory]
    [InlineData(-1, null)]
    [InlineData(0, "It is too late to undo; add the evidence again")]
    [InlineData(1, "It is too late to undo; add the evidence again")]
    public async Task Undo_brings_evidence_back_for_two_minutes(int ticksFromTheLimit, string? expected)
    {
        var world = new World();
        var (policy, undo) = await RemovedWithItsLastLink(world);
        world.Clock.Now = Monday.AddMinutes(2).AddTicks(ticksFromTheLimit);

        var error = await Record.ExceptionAsync(undo);

        Assert.Equal(expected, error?.Message);
        Assert.Equal(expected is null, policy.IsActive);
    }

    // The 2 minutes count from the last removal, and every round is kept as history
    [Fact]
    public async Task Undo_works_every_time_the_evidence_is_removed_again()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(d)");
        var id = world.Requirement("I.2(d)").Id;

        for (var round = 1; round <= 3; round++)
        {
            await world.Links.UnlinkRequirementAsync(world.Portal.Id, policy.Id, id);
            Assert.False(policy.IsActive);
            world.Clock.Now = world.Clock.Now.AddSeconds(90);
            await world.Links.UndoUnlinkRequirementAsync(world.Portal.Id, policy.Id, id);

            Assert.True(policy.IsActive);
            Assert.Single(world.ActiveLinks(policy));
            Assert.Equal(round + 1, world.Evidence.Links.Count);
            Assert.Equal(round, world.Log.Entries.Count(e => e.Action == ActivityAction.EvidenceRemoved));
            Assert.Equal(round, world.Log.Entries.Count(e => e.Action == ActivityAction.EvidenceRestored));
        }
    }

    [Fact]
    public async Task Undo_brings_back_expired_evidence_as_expired()
    {
        var world = new World();
        var yesterday = DateOnly.FromDateTime(Monday).AddDays(-1);
        var policy = Domain.Mappings.Evidence.ForLink(world.Portal.Id, "Access policy", "https://acme.test/", yesterday, world.AnnaId, UserRole.Admin, Monday.AddYears(-1));
        world.Evidence.Evidence.Add(policy);
        world.Linked(policy, "I.2(d)");
        var id = world.Requirement("I.2(d)").Id;
        await world.Links.UnlinkRequirementAsync(world.Portal.Id, policy.Id, id);

        await world.Links.UndoUnlinkRequirementAsync(world.Portal.Id, policy.Id, id);

        Assert.True(policy.IsActive);
        Assert.Equal(yesterday, policy.ValidUntil);
        Assert.Single(world.ActiveLinks(policy));
    }

    // The rejection stands, also for the requirement the evidence comes back to
    [Theory]
    [InlineData("I.2(a)")]
    [InlineData("I.2(d)")]
    public async Task Undo_leaves_a_rejected_suggestion_rejected(string code)
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(d)");
        var rejected = world.Suggested(policy, code);
        rejected.Reject(RejectionReason.NotRelevant, null, world.AnnaId, Monday, UserRole.Admin);
        var id = world.Requirement("I.2(d)").Id;
        await world.Links.UnlinkRequirementAsync(world.Portal.Id, policy.Id, id);

        await world.Links.UndoUnlinkRequirementAsync(world.Portal.Id, policy.Id, id);

        Assert.True(policy.IsActive);
        Assert.Equal(SuggestionStatus.Rejected, rejected.Status);
        Assert.Equal(RejectionReason.NotRelevant, rejected.RejectionReason);
    }

    // A changed form: evidence that was not removed by taking it off this requirement
    [Theory]
    [InlineData("removed on the Evidence tab")]
    [InlineData("another requirement")]
    [InlineData("taken off earlier, removed later")]
    [InlineData("another project")]
    [InlineData("unknown")]
    public async Task Undo_finds_no_other_removed_evidence(string changed)
    {
        var world = new World();
        var project = world.Portal.Id;
        var (asked, other) = (world.Requirement("I.2(d)").Id, world.Requirement("I.2(a)").Id);
        var policy = changed == "another project"
            ? Domain.Mappings.Evidence.ForLink(Guid.NewGuid(), "Access policy", "https://acme.test/", null, world.AnnaId, UserRole.Admin, Monday)
            : world.AddEvidence("Access policy");
        switch (changed)
        {
            case "removed on the Evidence tab":
                world.Linked(policy, "I.2(d)");
                await world.Links.RemoveAsync(project, policy.Id);
                break;
            case "another requirement":
                world.Linked(policy, "I.2(a)");
                await world.Links.UnlinkRequirementAsync(project, policy.Id, other);
                break;
            case "taken off earlier, removed later":
                world.Linked(policy, "I.2(d)");
                world.Linked(policy, "I.2(a)");
                await world.Links.UnlinkRequirementAsync(project, policy.Id, asked);
                world.Clock.Now = Monday.AddSeconds(1);
                await world.Links.UnlinkRequirementAsync(project, policy.Id, other);
                break;
            case "another project":
                var link = EvidenceLink.Create(policy.ProjectId, policy.Id, asked, world.AnnaId, UserRole.Admin, Monday);
                link.Remove(world.AnnaId, Monday);
                policy.Remove(world.AnnaId, Monday);
                world.Evidence.Evidence.Add(policy);
                world.Evidence.Links.Add(link);
                break;
        }

        var saves = world.UnitOfWork.Saves;
        var error = await Assert.ThrowsAsync<DomainException>(
            () => world.Links.UndoUnlinkRequirementAsync(project, changed == "unknown" ? Guid.NewGuid() : policy.Id, asked));

        Assert.Equal("Evidence not found", error.Message);
        Assert.Equal(changed == "unknown", policy.IsActive);
        Assert.Equal(saves, world.UnitOfWork.Saves);
    }

    [Fact]
    public async Task Undo_does_not_bring_back_evidence_from_the_organisation()
    {
        var world = new World();
        var policy = world.AddOrganisationEvidence("Access control policy");
        world.Linked(policy, "I.2(d)").Remove(world.AnnaId, Monday); // as the Documents page takes them off
        policy.Remove(world.AnnaId, Monday);

        var error = await Assert.ThrowsAsync<DomainException>(
            () => world.Links.UndoUnlinkRequirementAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id));

        Assert.Equal("This evidence comes from the organisation's documents; change it on the Documents page", error.Message);
        Assert.False(policy.IsActive);
    }

    [Theory]
    [InlineData("not applicable", "I.2(d) does not apply to the project")]
    [InlineData("archived", "An archived project cannot be changed")]
    public async Task Undo_follows_the_same_rules_as_linking(string change, string expected)
    {
        var world = new World();
        var (policy, undo) = await RemovedWithItsLastLink(world);
        if (change == "archived")
        {
            world.Portal.Archive(world.AnnaId, Monday);
        }
        else
        {
            world.NotApplicable("I.2(d)");
        }

        var error = await Assert.ThrowsAsync<DomainException>(undo);

        Assert.Equal(expected, error.Message);
        Assert.False(policy.IsActive);
    }

    [Fact]
    public async Task Undo_needs_a_requirement_the_project_follows()
    {
        var world = new World();
        var (policy, _) = await RemovedWithItsLastLink(world);

        var error = await Assert.ThrowsAsync<DomainException>(
            () => world.Links.UndoUnlinkRequirementAsync(world.Portal.Id, policy.Id, world.Requirement("O-1").Id));

        Assert.Equal(ProjectEvidenceLinks.NotInProject, error.Message);
        Assert.False(policy.IsActive);
    }

    [Fact]
    public async Task Undo_needs_the_permission_to_link()
    {
        var world = new World(signedIn: Ole);
        var policy = world.AddEvidence("Access policy");
        world.Linked(policy, "I.2(d)").Remove(world.AnnaId, Monday);
        policy.Remove(world.AnnaId, Monday);

        var error = await Assert.ThrowsAsync<DomainException>(
            () => world.Links.UndoUnlinkRequirementAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id));

        Assert.Equal("Your role does not allow this", error.Message);
        Assert.False(policy.IsActive);
    }

    // ---------------------------------------------------------- Q14: who may change the links, and of which project

    public static TheoryData<string> UseCases => ["link", "link several", "unlink", "unlink requirement", "remove"];

    // "Access policy" proves I.2(d) and the AI suggests I.2(a) for it. Every use case below would work for Anna while
    // the project is open.
    private static (EvidenceLink Link, EvidenceLinkSuggestion Pending, Func<Task> Act) Arrange(World world, string useCase)
    {
        var policy = world.AddEvidence("Access policy");
        var link = world.Linked(policy, "I.2(d)");
        var pending = world.Suggested(policy, "I.2(a)");
        var (project, linked, suggested) = (world.Portal.Id, world.Requirement("I.2(d)").Id, world.Requirement("I.2(a)").Id);
        return (link, pending, useCase switch
        {
            "link" => () => world.Links.LinkAsync(project, policy.Id, suggested),
            "link several" => () => world.Links.LinkManyAsync(project, policy.Id, [suggested]),
            "unlink" => () => world.Links.UnlinkAsync(project, link.Id),
            "unlink requirement" => () => world.Links.UnlinkRequirementAsync(project, policy.Id, linked),
            "remove" => () => world.Links.RemoveAsync(project, policy.Id),
            _ => throw new ArgumentOutOfRangeException(nameof(useCase), useCase, null)
        });
    }

    private static void AssertNothingChanged(World world, EvidenceLink link, EvidenceLinkSuggestion pending)
    {
        Assert.Same(link, Assert.Single(world.Evidence.Links));
        Assert.True(link.IsActive);
        Assert.True(Assert.Single(world.Evidence.Evidence).IsActive);
        Assert.True(pending.IsPending);
        Assert.Empty(world.Log.Entries);
        Assert.Equal(0, world.UnitOfWork.Saves);
    }

    // Without this one, the refusals below could pass because the use case is called the wrong way
    [Theory]
    [MemberData(nameof(UseCases))]
    public async Task With_the_permission_every_use_case_works_on_an_open_project(string useCase)
    {
        var world = new World();
        var (_, _, act) = Arrange(world, useCase);

        await act();

        Assert.Single(world.Log.Entries);
        Assert.Equal(1, world.UnitOfWork.Saves);
    }

    [Theory]
    [MemberData(nameof(UseCases))]
    public async Task Without_the_permission_nothing_is_changed(string useCase)
    {
        var world = new World(signedIn: Ole);
        var (link, pending, act) = Arrange(world, useCase);

        var error = await Assert.ThrowsAsync<DomainException>(act);

        Assert.Equal("Your role does not allow this", error.Message);
        AssertNothingChanged(world, link, pending);
    }

    [Theory]
    [MemberData(nameof(UseCases))]
    public async Task In_an_archived_project_nothing_is_changed(string useCase)
    {
        var world = new World();
        var (link, pending, act) = Arrange(world, useCase);
        world.Portal.Archive(world.AnnaId, Monday);

        var error = await Assert.ThrowsAsync<DomainException>(act);

        Assert.Equal("An archived project cannot be changed", error.Message);
        AssertNothingChanged(world, link, pending);
    }

    [Theory]
    [MemberData(nameof(UseCases))]
    public async Task In_a_project_at_end_of_support_nothing_is_changed(string useCase)
    {
        var world = new World();
        var (link, pending, act) = Arrange(world, useCase);
        world.Portal.ChangePhase(LifecyclePhase.EndOfSupport, new DateOnly(2026, 11, 30));

        var error = await Assert.ThrowsAsync<DomainException>(act);

        Assert.Equal("A project at end of support cannot be changed", error.Message);
        AssertNothingChanged(world, link, pending);
    }

    // ---------------------------------------------------------- US-136: evidence from the organisation's documents

    [Theory]
    [InlineData("unlink requirement")]
    [InlineData("remove")]
    public async Task Evidence_from_the_organisation_is_not_removed_in_a_project(string useCase)
    {
        var world = new World();
        var policy = world.AddOrganisationEvidence("Access control policy");
        var link = world.Linked(policy, "I.2(d)"); // its last link, which would take the evidence along
        var pending = world.Suggested(policy, "I.2(a)");

        var error = await Assert.ThrowsAsync<DomainException>(() => useCase == "remove"
            ? world.Links.RemoveAsync(world.Portal.Id, policy.Id)
            : world.Links.UnlinkRequirementAsync(world.Portal.Id, policy.Id, world.Requirement("I.2(d)").Id));

        Assert.Equal("This evidence comes from the organisation's documents; change it on the Documents page", error.Message);
        AssertNothingChanged(world, link, pending);
    }

    // ---------------------------------------------------------- Lower level: the caller saves

    [Fact]
    public async Task The_lower_level_link_does_not_save_and_logs_the_callers_text()
    {
        var world = new World();
        var policy = world.AddEvidence("Access policy");

        await world.Links.LinkAsync(world.Portal, world.Acme.Members.First(), policy, world.Requirement("I.2(d)"), logged: "I.2(d) (for the organisation): Access policy");

        Assert.Single(world.ActiveLinks(policy));
        Assert.Equal((ActivityAction.EvidenceLinked, "I.2(d) (for the organisation): Access policy"), Assert.Single(world.Log.Entries));
        Assert.Equal(0, world.UnitOfWork.Saves);
    }

    [Fact]
    public async Task The_applicable_requirement_check_names_the_requirement()
    {
        var world = new World();
        world.NotApplicable("I.2(a)");

        var error = await Assert.ThrowsAsync<DomainException>(
            () => world.Links.ApplicableRequirementAsync(world.Acme.Id, world.Portal, world.Requirement("I.2(a)").Id));

        Assert.Equal("I.2(a) does not apply to the project", error.Message);
    }

    [Fact]
    public async Task A_requirement_that_does_not_apply_is_still_followed()
    {
        var world = new World();
        world.NotApplicable("I.2(a)");

        var requirement = await world.Links.FollowedRequirementAsync(world.Acme.Id, world.Portal, world.Requirement("I.2(a)").Id);

        Assert.Equal("I.2(a)", requirement.Code);
    }
}
