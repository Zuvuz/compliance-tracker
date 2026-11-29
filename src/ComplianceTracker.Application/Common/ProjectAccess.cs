using ComplianceTracker.Application.Projects;
using ComplianceTracker.Domain.Common;
using ComplianceTracker.Domain.Organizations;
using ComplianceTracker.Domain.Projects;
using ComplianceTracker.Domain.Users;

namespace ComplianceTracker.Application.Common
{
    // US-236: the member's organisation, the member and a project of that organisation they may act on
    public sealed record GrantedProject(Organization Organization, User User, Project Project);

    // US-236: the one rule for acting on a project. The permission is checked before the project is looked up (US-008
    // R5, so an error never tells whether a project id exists); another organisation's project is "not found"; and a
    // closed project says why it cannot be changed (Project.EnsureOpen: archived, or at end of support).
    public class ProjectAccess
    {
        public const string NotFound = "Project not found";

        private readonly CurrentMember _member;
        private readonly IProjectRepository _projects;

        public ProjectAccess(CurrentMember member, IProjectRepository projects)
        {
            _member = member;
            _projects = projects;
        }

        // R5: for what works on a closed project too, e.g. restoring it, moving its phase or downloading its reports
        public async Task<GrantedProject> RequireAsync(Guid projectId, Permission permission, CancellationToken cancellationToken = default)
        {
            var (organization, user) = await _member.RequireAsync(permission, cancellationToken);
            var project = await _projects.GetAsync(organization.Id, projectId, cancellationToken)
                ?? throw new DomainException(NotFound);
            return new GrantedProject(organization, user, project);
        }

        // R4: for everything that changes the project or what belongs to it
        public async Task<GrantedProject> RequireOpenAsync(Guid projectId, Permission permission, CancellationToken cancellationToken = default)
        {
            var granted = await RequireAsync(projectId, permission, cancellationToken);
            granted.Project.EnsureOpen();
            return granted;
        }

        // R6: for pages: whether the signed-in member may change this project with this permission
        public async Task<bool> CanChangeAsync(Project project, Permission permission, CancellationToken cancellationToken = default)
            => !project.IsClosed && await _member.CanAsync(permission, cancellationToken);
    }
}
