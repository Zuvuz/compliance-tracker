using ComplianceTracker.Application.Compliance;
using ComplianceTracker.Domain.Common;
using ComplianceTracker.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using System.Reflection;

namespace ComplianceTracker.Web.Filters
{
    // US-237: an action on a project page. Tab is the tab it belongs to; the page it ends on, after it worked and after a
    // broken rule, is decided by ProjectActionFilter in one place (Q2, Q7). IdFrom names the parameter that holds the
    // project's id, SubFrom the one that holds the sub-tab or sub-page (e.g. a framework's slug or an evidence id).
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ProjectActionAttribute : Attribute
    {
        public ProjectActionAttribute(string tab)
        {
            Tab = tab;
        }

        public string Tab { get; }
        public string IdFrom { get; init; } = "projectId";
        public string? SubFrom { get; init; }

        // Another tab with the same form (NIS2 on or off): the form's "tab" field says when it was sent from that one.
        // The action then ends on one of these two tabs and nowhere else.
        public string? AlsoOn { get; init; }
    }

    // US-237 Q5, Q6: what an action returns when it worked: the message of the last action (US-171) and, after a small
    // removal, the Undo (US-174). The filter turns it into the redirect.
    public sealed class ProjectActionDone : IActionResult
    {
        internal ProjectActionDone(string? message, ProjectUndo? undo)
        {
            Message = message;
            Undo = undo;
        }

        public string? Message { get; }
        public ProjectUndo? Undo { get; }

        // Only ProjectActionFilter turns it into a redirect; an action without [ProjectAction] that returns it is a mistake
        public Task ExecuteResultAsync(ActionContext context)
            => throw new InvalidOperationException($"{context.ActionDescriptor.DisplayName} returns Done() but has no [ProjectAction]");
    }

    // US-174: the form that makes the removed link again; the filter adds the page the removal was made on (US-228 R5)
    public sealed record ProjectUndo(string Text, string Controller, string Action, Dictionary<string, string> Fields);

    // US-237: `using static` in a controller, so an action says `return Done();`
    public static class ProjectActionResults
    {
        public static ProjectActionDone Done(string? message = null, ProjectUndo? undo = null) => new(message, undo);
    }

    // US-237: the one place that decides where a project action ends (Q7). The form's return address (US-228) when it names
    // a known page, otherwise the tab's fallback; the same page after the action worked and after a broken rule. A
    // result the action chose itself (e.g. a redirect to the new item) is left as it is (Q9).
    public class ProjectActionFilter : IAsyncActionFilter
    {
        public const string SuccessKey = "Success"; // US-171: _Messages.cshtml

        private readonly TimeProvider _clock;

        public ProjectActionFilter(TimeProvider clock)
        {
            _clock = clock;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var executed = await next();
            var action = (context.ActionDescriptor as ControllerActionDescriptor)?.MethodInfo.GetCustomAttribute<ProjectActionAttribute>();
            if (action is null || context.Controller is not Controller controller
                || !context.ActionArguments.TryGetValue(action.IdFrom, out var id) || id is not Guid projectId)
            {
                return;
            }

            var sub = action.SubFrom is not null && context.ActionArguments.TryGetValue(action.SubFrom, out var value) ? value?.ToString() : null;
            var routeValues = RouteValues(action, projectId, sub, context.HttpContext.Request);
            if (action.AlsoOn is null && (executed.Exception is DomainException || executed.Result is ProjectActionDone)
                && ReturnAddress.From(context.HttpContext.Request) is { Page: ReturnPage.Evidence } from)
            {
                // A removed piece's page is a 404, which would lose the message
                var evidence = context.HttpContext.RequestServices.GetRequiredService<EvidenceQueries>();
                routeValues = (await from.OrListWhenRemovedAsync(projectId, evidence, context.HttpContext.RequestAborted)).RouteValues(projectId);
            }

            if (executed.Exception is DomainException error && !executed.ExceptionHandled)
            {
                controller.TempData[DomainExceptionFilter.TempDataKey] = error.Message;
                executed.Result = new RedirectToActionResult("Details", "Projects", routeValues);
                executed.ExceptionHandled = true;
                return;
            }

            if (executed.Result is ProjectActionDone done)
            {
                if (done.Message is not null)
                {
                    controller.TempData[SuccessKey] = done.Message;
                }

                if (done.Undo is { } undo)
                {
                    var fields = new Dictionary<string, string>(undo.Fields);
                    if (ReturnAddressOf(action, sub, context.HttpContext.Request) is { } address)
                    {
                        address.AddTo(fields); // US-228 R5
                    }

                    UndoOffer.Offer(controller.TempData, _clock.GetUtcNow().UtcDateTime, undo.Text, undo.Controller, undo.Action, fields);
                }

                executed.Result = new RedirectToActionResult("Details", "Projects", routeValues);
            }
        }

        // Q7: the form's page, or the tab with its sub-page; on the Compliance tab the fallback is the requirement's page
        // when the form sent its code, otherwise the framework's list (US-153 R4, US-228)
        public static RouteValueDictionary RouteValues(ProjectActionAttribute action, Guid projectId, string? sub, HttpRequest request)
            => action.AlsoOn is { } other
                ? TabValues(projectId, Field(request, "tab") == other ? other : action.Tab, sub)
                : ReturnAddressOf(action, sub, request)?.RouteValues(projectId) ?? TabValues(projectId, action.Tab, sub);

        // The Overview is the project's own address, without a tab
        private static RouteValueDictionary TabValues(Guid projectId, string tab, string? sub)
            => new() { ["id"] = projectId, ["tab"] = tab == ProjectTabs.Overview ? null : tab, ["sub"] = sub };

        // US-228: the form's page, or, on the pages a form can come from, the tab's own fallback; null for the other tabs
        public static ReturnAddress? ReturnAddressOf(ProjectActionAttribute action, string? sub, HttpRequest request)
            => ReturnAddress.From(request)
               ?? (action.Tab == ProjectTabs.Compliance
                   ? ReturnAddress.FallbackToCompliance(sub, Field(request, ReturnAddress.ReqField), Field(request, ReturnAddress.ShowField))
                   : action.Tab == ProjectTabs.Evidence
                       ? ReturnAddress.ForEvidence(Guid.TryParse(sub, out var evidenceId) ? evidenceId : null)
                       : null);

        private static string? Field(HttpRequest request, string name)
            => request.HasFormContentType && request.Form.TryGetValue(name, out var formValue) ? formValue.ToString()
                : request.Query.TryGetValue(name, out var queryValue) ? queryValue.ToString()
                : null;
    }
}
