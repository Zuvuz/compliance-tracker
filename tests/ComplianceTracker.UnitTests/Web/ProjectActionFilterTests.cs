using ComplianceTracker.Domain.Common;
using ComplianceTracker.Web.Filters;
using ComplianceTracker.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Primitives;
using static ComplianceTracker.Web.Filters.ProjectActionResults;

namespace ComplianceTracker.UnitTests.Web;

// Edge-case unit tests of US-237: where a project action ends, after it worked and after a broken rule. Arrange / Act / Assert.
public class ProjectActionFilterTests
{
    private static readonly Guid Project = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 11, 29, 9, 0, 0, DateTimeKind.Utc);

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class TempData : Dictionary<string, object?>, ITempDataDictionary
    {
        public TempData() : base(StringComparer.OrdinalIgnoreCase) { }
        public void Keep() { }
        public void Keep(string key) { }
        public void Load() { }
        public object? Peek(string key) => TryGetValue(key, out var value) ? value : null;
        public void Save() { }
    }

    private sealed class PageController : Controller;

    // The actions the tests call; their attributes are what the filter reads
    private static class Actions
    {
        [ProjectAction(ProjectTabs.Risks)]
        public static void OnRisks(Guid projectId) { }

        [ProjectAction(ProjectTabs.Compliance, SubFrom = "sub")]
        public static void OnCompliance(Guid projectId, string? sub) { }

        [ProjectAction(ProjectTabs.Evidence, SubFrom = "evidenceId")]
        public static void OnEvidence(Guid projectId, Guid evidenceId) { }

        [ProjectAction(ProjectTabs.Overview)]
        public static void OnOverview(Guid projectId) { }

        [ProjectAction(ProjectTabs.Overview, AlsoOn = ProjectTabs.Nis2Scope)]
        public static void OnTwoTabs(Guid projectId) { }

        public static void Elsewhere(Guid projectId) { }
    }

    private static HttpRequest Form(params (string Name, string Value)[] fields)
    {
        var http = new DefaultHttpContext();
        http.Request.ContentType = "application/x-www-form-urlencoded";
        http.Request.Form = new FormCollection(fields.ToDictionary(f => f.Name, f => new StringValues(f.Value)));
        return http.Request;
    }

    private static ProjectActionAttribute Attribute(string action)
        => (ProjectActionAttribute)typeof(Actions).GetMethod(action)!.GetCustomAttributes(typeof(ProjectActionAttribute), false).Single();

    private static async Task<(ActionExecutedContext Executed, TempData TempData)> RunAsync(
        string action, Dictionary<string, object?> arguments, HttpRequest request, IActionResult? result = null, Exception? error = null)
    {
        var controller = new PageController { TempData = new TempData() };
        var descriptor = new ControllerActionDescriptor { MethodInfo = typeof(Actions).GetMethod(action)!, ActionName = action };
        var actionContext = new ActionContext(request.HttpContext, new RouteData(), descriptor);
        var executing = new ActionExecutingContext(actionContext, [], arguments, controller);
        var executed = new ActionExecutedContext(actionContext, [], controller) { Result = result, Exception = error };

        await new ProjectActionFilter(new FixedClock()).OnActionExecutionAsync(executing, () => Task.FromResult(executed));
        return (executed, (TempData)controller.TempData);
    }

    private static RouteValueDictionary Target(ActionExecutedContext executed)
    {
        var redirect = Assert.IsType<RedirectToActionResult>(executed.Result);
        Assert.Equal("Details", redirect.ActionName);
        Assert.Equal("Projects", redirect.ControllerName);
        return redirect.RouteValues!;
    }

    // ---------------------------------------------------------- Q7: the page it ends on

    [Fact]
    public void Without_a_return_address_the_action_ends_on_its_tab()
    {
        var values = ProjectActionFilter.RouteValues(Attribute(nameof(Actions.OnRisks)), Project, null, Form());

        Assert.Equal(Project, values["id"]);
        Assert.Equal(ProjectTabs.Risks, values["tab"]);
        Assert.Null(values["sub"]);
    }

    // The Overview is the project's own address, /Projects/Details/{id}, and not a tab called "overview"
    [Fact]
    public async Task An_Overview_action_without_a_return_address_ends_on_the_projects_own_address()
    {
        var arguments = new Dictionary<string, object?> { ["projectId"] = Project };

        var (worked, _) = await RunAsync(nameof(Actions.OnOverview), arguments, Form(), Done());
        var (failed, tempData) = await RunAsync(nameof(Actions.OnOverview), arguments, Form(), error: new DomainException("Choose a class"));

        Assert.Equal(Project, Target(worked)["id"]);
        Assert.Null(Target(worked)["tab"]);
        Assert.Null(Target(worked)["sub"]);
        Assert.Equal(Target(worked), Target(failed));
        Assert.Equal("Choose a class", tempData[DomainExceptionFilter.TempDataKey]);
    }

    [Fact]
    public void The_forms_return_address_wins_over_the_tab()
    {
        var values = ProjectActionFilter.RouteValues(Attribute(nameof(Actions.OnRisks)), Project, null,
            Form(("back", "requirement"), ("sub", "cra"), ("req", "I.2(d)")));

        Assert.Equal(ProjectTabs.Compliance, values["tab"]);
        Assert.Equal("cra", values["sub"]);
        Assert.Equal("I.2(d)", values["req"]);
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("nonsense")]
    [InlineData("")]
    public void An_unknown_return_page_is_ignored(string back)
    {
        var values = ProjectActionFilter.RouteValues(Attribute(nameof(Actions.OnRisks)), Project, null, Form(("back", back)));

        Assert.Equal(ProjectTabs.Risks, values["tab"]);
    }

    [Fact]
    public void On_the_Compliance_tab_a_requirement_code_falls_back_to_its_page()
    {
        var values = ProjectActionFilter.RouteValues(Attribute(nameof(Actions.OnCompliance)), Project, "cra", Form(("req", "I.2(d)")));

        Assert.Equal(ProjectTabs.Compliance, values["tab"]);
        Assert.Equal("cra", values["sub"]);
        Assert.Equal("I.2(d)", values["req"]);
    }

    [Fact]
    public void On_the_Compliance_tab_without_a_code_the_frameworks_list_keeps_its_filter()
    {
        var values = ProjectActionFilter.RouteValues(Attribute(nameof(Actions.OnCompliance)), Project, "cra", Form(("show", "not-covered")));

        Assert.Equal("cra", values["sub"]);
        Assert.Equal("not-covered", values["show"]);
        Assert.False(values.ContainsKey("req"));
    }

    [Theory]
    [InlineData(ProjectTabs.Nis2Scope, ProjectTabs.Nis2Scope)]
    [InlineData(ProjectTabs.Overview, null)] // the Overview is the project's own address
    [InlineData(ProjectTabs.Frameworks, null)]
    [InlineData("https://evil.example", null)]
    [InlineData("", null)]
    public void An_action_on_two_tabs_ends_on_one_of_them_only(string sent, string? expected)
    {
        var values = ProjectActionFilter.RouteValues(Attribute(nameof(Actions.OnTwoTabs)), Project, null, Form(("tab", sent), ("back", "evidence")));

        Assert.Equal(expected, values["tab"]);
    }

    // ---------------------------------------------------------- The same page after success and after a broken rule

    [Fact]
    public async Task Done_ends_on_the_page_and_shows_the_message()
    {
        var piece = Guid.NewGuid();

        var (executed, tempData) = await RunAsync(nameof(Actions.OnEvidence), new() { ["projectId"] = Project, ["evidenceId"] = piece }, Form(),
            Done("The evidence is added"));

        var values = Target(executed);
        Assert.Equal(ProjectTabs.Evidence, values["tab"]);
        Assert.Equal(piece.ToString(), values["sub"]);
        Assert.Equal("The evidence is added", tempData[ProjectActionFilter.SuccessKey]);
    }

    [Fact]
    public async Task A_broken_rule_ends_on_the_same_page_with_the_error()
    {
        var request = Form(("back", "requirement"), ("sub", "cra"), ("req", "I.2(d)"));
        var arguments = new Dictionary<string, object?> { ["projectId"] = Project, ["sub"] = "cra" };

        var (worked, _) = await RunAsync(nameof(Actions.OnCompliance), arguments, request, Done());
        var (failed, tempData) = await RunAsync(nameof(Actions.OnCompliance), arguments, request, error: new DomainException("Choose a reason"));

        Assert.Equal(Target(worked), Target(failed));
        Assert.True(failed.ExceptionHandled);
        Assert.Equal("Choose a reason", tempData[DomainExceptionFilter.TempDataKey]);
    }

    [Fact]
    public async Task The_undo_goes_back_to_the_page_the_removal_was_made_on()
    {
        var undo = new ProjectUndo("Removed the link", "Projects", "LinkRequirement", new() { ["projectId"] = Project.ToString() });

        var (_, tempData) = await RunAsync(nameof(Actions.OnCompliance), new() { ["projectId"] = Project, ["sub"] = "cra" },
            Form(("back", "requirement"), ("sub", "cra"), ("req", "I.2(d)")), Done(undo: undo));

        var offer = UndoOffer.From(tempData[UndoOffer.Key])!;
        Assert.Equal("Removed the link", offer.Text);
        Assert.Equal("requirement", offer.Fields["back"]);
        Assert.Equal("I.2(d)", offer.Fields["req"]);
        Assert.Equal(Now + UndoOffer.Window, offer.UntilUtc);
    }

    // ---------------------------------------------------------- Q9: what the filter leaves alone

    [Fact]
    public async Task A_result_the_action_chose_itself_is_left_as_it_is()
    {
        var own = new RedirectToActionResult("Details", "Risks", new { id = Guid.NewGuid() });

        var (executed, _) = await RunAsync(nameof(Actions.OnRisks), new() { ["projectId"] = Project }, Form(), own);

        Assert.Same(own, executed.Result);
    }

    [Fact]
    public async Task An_action_without_the_attribute_is_left_as_it_is()
    {
        var (executed, _) = await RunAsync(nameof(Actions.Elsewhere), new() { ["projectId"] = Project }, Form(), error: new DomainException("No"));

        Assert.False(executed.ExceptionHandled);
        Assert.Null(executed.Result);
    }

    [Fact]
    public async Task An_error_that_is_not_a_broken_rule_is_left_as_it_is()
    {
        var (executed, _) = await RunAsync(nameof(Actions.OnRisks), new() { ["projectId"] = Project }, Form(), error: new InvalidOperationException("Bug"));

        Assert.False(executed.ExceptionHandled);
    }

    [Fact]
    public async Task Done_without_the_attribute_is_a_mistake_that_shows()
    {
        var context = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor { DisplayName = "Elsewhere" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => Done().ExecuteResultAsync(context));
    }
}
