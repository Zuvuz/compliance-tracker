using ComplianceTracker.Application.ActivityLog;
using ComplianceTracker.Application.Common;
using ComplianceTracker.Domain.ActivityLog;
using ComplianceTracker.Domain.Projects;

namespace ComplianceTracker.Application.Projects
{
    // What the pages read about projects (US-029 R7).
    // Only the signed-in user's organisation's projects (US-008 R5); others look like they do not exist.
    public class ProjectQueries
    {
        private readonly IProjectRepository _projects;
        private readonly IActivityLogRepository _log;
        private readonly CurrentMember _member;
        private readonly TimeProvider _clock;

        public ProjectQueries(IProjectRepository projects, IActivityLogRepository log, CurrentMember member, TimeProvider clock)
        {
            _clock = clock;
            _projects = projects;
            _log = log;
            _member = member;
        }

        // The organisation's projects in alphabetical order (empty without an organisation).
        // US-142: the organisation area is not one of the projects; it has its own page.
        // US-028 R2: archived projects only when asked for
        public async Task<IReadOnlyList<Project>> ListAsync(CancellationToken cancellationToken = default, bool includeArchived = false)
            => await _member.FindOrganizationAsync(cancellationToken) is { } organization
                ? (await _projects.ListAsync(organization.Id, cancellationToken)).Where(p => !p.IsOrganisationArea && (includeArchived || !p.IsArchived)).ToList()
                : [];

        // One of the organisation's projects, or null
        public async Task<Project?> GetAsync(Guid projectId, CancellationToken cancellationToken = default)
            => await _member.FindOrganizationAsync(cancellationToken) is { } organization
                ? await _projects.GetAsync(organization.Id, projectId, cancellationToken)
                : null;

        // US-101: one page of the project's log entries that match the query; null for another organisation's project
        public async Task<ActivityLogPage?> SearchActivityAsync(Guid projectId, ActivityLogQuery query, CancellationToken cancellationToken = default)
        {
            if (await _member.FindOrganizationAsync(cancellationToken) is not { } organization
                || await _projects.GetAsync(organization.Id, projectId, cancellationToken) is null)
            {
                return null;
            }

            var page = Math.Max(query.Page, 1);
            var text = query.Search?.Trim();
            var (entries, total) = await _log.SearchAsync(new ActivityLogSearch(
                organization.Id,
                projectId,
                text,
                string.IsNullOrEmpty(text) ? [] : organization.Users.Where(u => u.Name.Contains(text, StringComparison.OrdinalIgnoreCase)).Select(u => u.Id).ToList(),
                // R2: whole days in the installation's time zone (US-247 R7), both included
                query.From is { } from ? _clock.StartOfDay(from) : null,
                query.To is { } to ? _clock.StartOfDay(to.AddDays(1)) : null,
                query.Actions(),
                query.UserId,
                query.SystemOnly,
                query.Sort,
                (page - 1) * ActivityLogQuery.PageSize,
                ActivityLogQuery.PageSize), cancellationToken);
            return new ActivityLogPage(entries, total, page);
        }

        // US-022 R5: the log entries about one of the organisation's projects, newest first (empty for others)
        public async Task<IReadOnlyList<ActivityLogEntry>> ActivityAsync(Guid projectId, CancellationToken cancellationToken = default)
            => await _member.FindOrganizationAsync(cancellationToken) is { } organization
                ? await _log.ListAboutAsync(organization.Id, projectId, cancellationToken)
                : [];
    }
}
