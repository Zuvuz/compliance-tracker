using ComplianceTracker.Application.ActivityLog;
using ComplianceTracker.Application.Common;
using ComplianceTracker.Application.Frameworks;
using ComplianceTracker.Application.Organizations;
using ComplianceTracker.Application.Security;
using ComplianceTracker.Domain.Frameworks;
using ComplianceTracker.Domain.Security;

namespace ComplianceTracker.Application.Projects.Tabs
{
    // US-230: the small tabs of the project page, each with its own loader. They only read; null is another
    // organisation's project, which the page shows as "not found".

    // ---------------------------------------------------------- Activity (US-022 R5, US-101)

    // The search, filters, sorting and page, already read from the address
    public record ActivityTabRequest(ActivityLogQuery Query);

    public record ActivityTabDto(ActivityLogPage Page);

    public class ActivityTabLoader : IProjectTabLoader<ActivityTabRequest, ActivityTabDto>
    {
        private readonly ProjectQueries _projects;

        public ActivityTabLoader(ProjectQueries projects)
        {
            _projects = projects;
        }

        public async Task<ActivityTabDto?> LoadAsync(Guid projectId, ActivityTabRequest request, CancellationToken cancellationToken = default)
            => await _projects.SearchActivityAsync(projectId, request.Query, cancellationToken) is { } page ? new ActivityTabDto(page) : null;
    }

    // ---------------------------------------------------------- Suggestions (US-119)

    public record SuggestionsTabRequest;

    public record SuggestionsTabDto(GapsView Gaps);

    public class SuggestionsTabLoader : IProjectTabLoader<SuggestionsTabRequest, SuggestionsTabDto>
    {
        private readonly GapFinder _gaps;

        public SuggestionsTabLoader(GapFinder gaps)
        {
            _gaps = gaps;
        }

        public async Task<SuggestionsTabDto?> LoadAsync(Guid projectId, SuggestionsTabRequest request, CancellationToken cancellationToken = default)
            => await _gaps.ForProjectAsync(projectId, cancellationToken) is { } gaps ? new SuggestionsTabDto(gaps) : null;
    }

    // ---------------------------------------------------------- Frameworks (US-011, US-022 R3, US-164)

    public record FrameworksTabRequest;

    // Available: every framework of the organisation (the project's rows and what can be added); NotSwitchedOn: the
    // built-in ones not switched on yet (US-164); Today: the day the versions are shown for (US-035)
    public record FrameworksTabDto(IReadOnlyList<Framework> Available, IReadOnlyList<Framework> NotSwitchedOn, DateOnly Today);

    // The project itself is checked by the page's shell (ProjectShellQuery); the frameworks belong to the organisation
    public class FrameworksTabLoader : IProjectTabLoader<FrameworksTabRequest, FrameworksTabDto>
    {
        private readonly FrameworkQueries _frameworks;
        private readonly TimeProvider _clock;

        public FrameworksTabLoader(FrameworkQueries frameworks, TimeProvider clock)
        {
            _frameworks = frameworks;
            _clock = clock;
        }

        public async Task<FrameworksTabDto?> LoadAsync(Guid projectId, FrameworksTabRequest request, CancellationToken cancellationToken = default)
            => new FrameworksTabDto(
                await _frameworks.ListAsync(cancellationToken),
                await _frameworks.NotSwitchedOnAsync(cancellationToken),
                _clock.Today());
    }

    // ---------------------------------------------------------- NIS2 scope (US-142), only in the organisation area

    public record Nis2ScopeTabRequest;

    public record Nis2ScopeTabDto(OrganisationAreaView Area);

    // The organisation area is checked by the page's shell; the scope check belongs to the organisation
    public class Nis2ScopeTabLoader : IProjectTabLoader<Nis2ScopeTabRequest, Nis2ScopeTabDto>
    {
        private readonly OrganisationAreaService _area;

        public Nis2ScopeTabLoader(OrganisationAreaService area)
        {
            _area = area;
        }

        public async Task<Nis2ScopeTabDto?> LoadAsync(Guid projectId, Nis2ScopeTabRequest request, CancellationToken cancellationToken = default)
            => new Nis2ScopeTabDto(await _area.ViewAsync(cancellationToken));
    }

    // ---------------------------------------------------------- Security events (US-073, US-128)

    public record SecurityEventsTabRequest;

    // The events, the suggested ones and the exploited lists' status, and the time the deadlines are counted from
    public record SecurityEventsTabDto(IReadOnlyList<SecurityEvent> Events, SuggestionOverview? Suggestions, DateTime Now);

    public class SecurityEventsTabLoader : IProjectTabLoader<SecurityEventsTabRequest, SecurityEventsTabDto>
    {
        private readonly SecurityEventQueries _events;
        private readonly SecurityEventSuggestionService _suggestions;
        private readonly TimeProvider _clock;

        public SecurityEventsTabLoader(SecurityEventQueries events, SecurityEventSuggestionService suggestions, TimeProvider clock)
        {
            _events = events;
            _suggestions = suggestions;
            _clock = clock;
        }

        public async Task<SecurityEventsTabDto?> LoadAsync(Guid projectId, SecurityEventsTabRequest request, CancellationToken cancellationToken = default)
            => await _events.ForProjectAsync(projectId, cancellationToken) is { } events
                ? new SecurityEventsTabDto(events, await _suggestions.ForProjectAsync(projectId, cancellationToken), _clock.GetUtcNow().UtcDateTime)
                : null;
    }
}
