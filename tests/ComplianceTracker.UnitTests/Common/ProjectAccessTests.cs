using ComplianceTracker.Application.Common;
using ComplianceTracker.Application.Organizations;
using ComplianceTracker.Application.Projects;
using ComplianceTracker.Domain.Common;
using ComplianceTracker.Domain.Organizations;
using ComplianceTracker.Domain.Projects;
using ComplianceTracker.Domain.Users;

namespace ComplianceTracker.UnitTests.Common;

// Edge-case unit tests of US-236: the one rule for acting on a project (ProjectAccess). Arrange / Act / Assert.
public class ProjectAccessTests
{
    private static readonly UserIdentity Anna = new("anna-sub", "Anna", "anna@acme.test");
    private static readonly UserIdentity Ole = new("ole-sub", "Ole", "ole@acme.test");
    private static readonly DateTime Monday = new(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc);

    private sealed class SignedIn(UserIdentity identity) : ICurrentUser
    {
        public UserIdentity Identity => identity;
        public bool IsSystemAdmin => false;
    }

    private sealed class Organizations(Organization organization) : IOrganizationRepository
    {
        public Task<bool> CvrExistsAsync(string cvr, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AddAsync(Organization organization, CancellationToken cancellationToken = default) => Task.CompletedTask;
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

    // Only GetAsync is used; it counts the look-ups, so the order of the checks can be seen (R2)
    private sealed class Projects(params Project[] projects) : IProjectRepository
    {
        public int LookUps { get; private set; }

        public Task<Project?> GetAsync(Guid organizationId, Guid projectId, CancellationToken cancellationToken = default)
        {
            LookUps++;
            return Task.FromResult(projects.FirstOrDefault(p => p.OrganizationId == organizationId && p.Id == projectId));
        }

        public Task<bool> NameExistsAsync(Guid organizationId, string name, Guid? exceptProjectId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task AddAsync(Project project, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Project>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Project?> GetOrganisationAreaAsync(Guid organizationId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Project>> ListUsingFrameworkAsync(Guid organizationId, Guid frameworkId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> ListIdsLinkedToGitHubAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> ListIdsLinkedToAzureDevOpsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Project?> GetForSyncAsync(Guid projectId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private static Organization Acme()
    {
        var acme = Organization.Create("Acme ApS", "12345678", Sector.DigitalInfrastructure, OrganizationSize.Small, Anna);
        acme.AddMember(Ole, UserRole.Auditor); // reads everything, changes nothing
        return acme;
    }

    private static Project Portal(Organization organization)
        => Project.Create(organization.Id, "Acme Portal", null, "A customer portal", null, LifecyclePhase.Development);

    private static ProjectAccess Access(UserIdentity who, Organization organization, Projects projects)
        => new(new CurrentMember(new SignedIn(who), new Organizations(organization), TimeProvider.System), projects);

    // ---------------------------------------------------------- R2, R3: the permission first, then the project

    [Fact]
    public async Task Without_the_permission_the_project_is_not_looked_up()
    {
        var acme = Acme();
        var projects = new Projects(Portal(acme));

        var error = await Assert.ThrowsAsync<DomainException>(() => Access(Ole, acme, projects).RequireOpenAsync(Guid.NewGuid(), Permission.ManageRisks));

        Assert.Equal("Your role does not allow this", error.Message);
        Assert.Equal(0, projects.LookUps);
    }

    [Fact]
    public async Task An_unknown_project_is_not_found()
    {
        var acme = Acme();

        var error = await Assert.ThrowsAsync<DomainException>(() => Access(Anna, acme, new Projects()).RequireAsync(Guid.NewGuid(), Permission.ManageRisks));

        Assert.Equal(ProjectAccess.NotFound, error.Message);
    }

    [Fact]
    public async Task Another_organisations_project_is_not_found()
    {
        var acme = Acme();
        var other = Organization.Create("Other ApS", "87654321", Sector.DigitalInfrastructure, OrganizationSize.Small, Ole);
        var theirs = Portal(other);

        var error = await Assert.ThrowsAsync<DomainException>(() => Access(Anna, acme, new Projects(theirs)).RequireOpenAsync(theirs.Id, Permission.ManageRisks));

        Assert.Equal(ProjectAccess.NotFound, error.Message);
    }

    // ---------------------------------------------------------- R4, R5: a closed project

    [Fact]
    public async Task An_open_project_is_granted_with_the_organisation_and_the_member()
    {
        var acme = Acme();
        var portal = Portal(acme);

        var granted = await Access(Anna, acme, new Projects(portal)).RequireOpenAsync(portal.Id, Permission.ManageRisks);

        Assert.Same(acme, granted.Organization);
        Assert.Equal("Anna", granted.User.Name);
        Assert.Same(portal, granted.Project);
    }

    [Fact]
    public async Task An_archived_project_says_it_is_archived()
    {
        var acme = Acme();
        var portal = Portal(acme);
        portal.Archive(acme.Members.First().Id, Monday);

        var error = await Assert.ThrowsAsync<DomainException>(() => Access(Anna, acme, new Projects(portal)).RequireOpenAsync(portal.Id, Permission.ManageRisks));

        Assert.Equal("An archived project cannot be changed", error.Message);
    }

    [Fact]
    public async Task A_project_at_end_of_support_says_so()
    {
        var acme = Acme();
        var portal = Portal(acme);
        portal.ChangePhase(LifecyclePhase.EndOfSupport, new DateOnly(2026, 11, 30));

        var error = await Assert.ThrowsAsync<DomainException>(() => Access(Anna, acme, new Projects(portal)).RequireOpenAsync(portal.Id, Permission.ManageRisks));

        Assert.Equal("A project at end of support cannot be changed", error.Message);
    }

    [Fact]
    public async Task What_works_on_a_closed_project_is_granted_it()
    {
        var acme = Acme();
        var portal = Portal(acme);
        portal.Archive(acme.Members.First().Id, Monday);

        var granted = await Access(Anna, acme, new Projects(portal)).RequireAsync(portal.Id, Permission.EditProjects);

        Assert.Same(portal, granted.Project);
    }

    // ---------------------------------------------------------- R6: the pages ask the same

    [Fact]
    public async Task A_page_may_change_an_open_project_only_with_the_permission()
    {
        var acme = Acme();
        var portal = Portal(acme);
        var projects = new Projects(portal);

        Assert.True(await Access(Anna, acme, projects).CanChangeAsync(portal, Permission.ManageRisks));
        Assert.False(await Access(Ole, acme, projects).CanChangeAsync(portal, Permission.ManageRisks));
    }

    [Fact]
    public async Task A_page_may_not_change_a_closed_project_whatever_the_role()
    {
        var acme = Acme();
        var portal = Portal(acme);
        portal.Archive(acme.Members.First().Id, Monday);

        Assert.False(await Access(Anna, acme, new Projects(portal)).CanChangeAsync(portal, Permission.ManageRisks));
    }

    [Fact]
    public void An_open_project_has_no_reason_it_cannot_be_changed()
        => Assert.Null(Portal(Acme()).WhyItCannotBeChanged);
}
