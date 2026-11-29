using ComplianceTracker.Application.Common;
using ComplianceTracker.Domain.Users;

namespace ComplianceTracker.Web.Security
{
    // For views (@inject in _ViewImports): whether the signed-in member's role allows something (US-010).
    // Only hides buttons; every use case checks the permission on the server as well (R5).
    public class PermissionView
    {
        private readonly CurrentMember _member;
        private readonly ProjectAccess _access;

        public PermissionView(CurrentMember member, ProjectAccess access)
        {
            _member = member;
            _access = access;
        }

        public Task<bool> CanAsync(Permission permission) => _member.CanAsync(permission);

        // US-236 R6: whether the member may change this project with this permission; the same rule as the use cases
        // (ProjectAccess), so a closed project shows no buttons
        public Task<bool> CanChangeAsync(Domain.Projects.Project project, Permission permission) => _access.CanChangeAsync(project, permission);

        // US-184: the day the organisation's data is deleted, when it is being closed
        public async Task<DateOnly?> ClosesOnAsync() => (await _member.FindOrganizationAsync())?.ClosesOn;

        // US-182 R5: an external auditor limited to one project sees no organisation pages
        public async Task<bool> IsLimitedAsync() => await _member.OnlyProjectAsync() is not null;

        // US-217 R2: whether the member's role accepts a High or Critical risk at once
        public async Task<bool> IsRiskApproverAsync()
            => await _member.FindOrganizationAsync() is { } organization && organization.IsRiskApprover((await _member.RequireAsync()).User.Role);

        // US-091 R5: whether the member may check the activity log's chain (Admins and Auditors)
        public async Task<bool> CanCheckActivityLogAsync()
            => await _member.FindOrganizationAsync() is not null
               && Application.ActivityLog.ActivityLogIntegrityQueries.MayCheck((await _member.RequireAsync()).User.Role);
        // US-102 R6: whether the member may see the whole organisation's activity log (Admins and Auditors)
        public async Task<bool> CanSeeOrganisationLogAsync()
            => await _member.FindOrganizationAsync() is not null
               && Application.ActivityLog.ActivityLogQueries.MaySeeAll((await _member.RequireAsync()).User.Role);
    }
}
