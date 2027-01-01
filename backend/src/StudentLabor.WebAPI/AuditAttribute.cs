using System.Runtime.ExceptionServices;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using StudentLabor.Application.Features.Activities;
using StudentLabor.Application.Features.Audit;

namespace StudentLabor.WebAPI;

/// <summary>
/// Runs the action and its audit entry in one transaction, so a failed action leaves no entry.
/// Only the "Reason" field of the request, or a note set by the action, is stored: never passwords, codes or tokens.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AuditAttribute(string category, string action, string targetType) : Attribute, IAsyncActionFilter
{
    /// <summary>HttpContext item an action may set when its target can no longer be looked up afterwards.</summary>
    public const string NoteKey = "AuditNote";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var services = context.HttpContext.RequestServices;
        var transaction = services.GetRequiredService<ITransaction>();
        var audit = services.GetRequiredService<AuditService>();
        var actor = Guid.Parse(context.HttpContext.User.FindFirstValue("sub")!);

        await transaction.RunAsync(async token =>
        {
            var executed = await next();
            if (executed.Exception is { } error && !executed.ExceptionHandled)
                ExceptionDispatchInfo.Capture(error).Throw();
            if (executed.Result is ObjectResult response && !AuditService.ChangedSomething(response.Value))
                return true;

            var target = RouteId(context, "registrationId") ?? RouteId(context, "id")
                ?? (executed.Result is ObjectResult { Value: { } value } ? Read(value, "Id") as Guid? : null);
            var reason = context.ActionArguments.Values.Where(x => x is not null)
                .Select(x => Read(x!, "Reason") as string).FirstOrDefault(x => x is not null)
                ?? context.HttpContext.Items[NoteKey] as string;
            await audit.RecordAsync(actor, category, action, targetType, target, reason, token);
            return true;
        }, context.HttpContext.RequestAborted);
    }

    private static Guid? RouteId(ActionExecutingContext context, string key) =>
        Guid.TryParse(context.RouteData.Values[key]?.ToString(), out var id) ? id : null;

    private static object? Read(object source, string property) => source.GetType().GetProperty(property)?.GetValue(source);
}
