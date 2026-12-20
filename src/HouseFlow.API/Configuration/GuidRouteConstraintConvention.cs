using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace HouseFlow.API.Configuration;

/// <summary>
/// Adds the <c>:guid</c> constraint to the route parameter of the few operations that have always had it, which the
/// generated routes (<c>specs/openapi.yaml</c> carries no route constraint) do not: a malformed identifier does not
/// match the route and is a 404 <c>not_found</c> problem, not a binding 400 (<c>RouteConstraintMismatch_Is404ProblemJson_WithCode</c>).
/// Closed list, on purpose: constraining the other routes would change their 400 into a 404.
/// </summary>
public sealed class GuidRouteConstraintConvention : IApplicationModelConvention
{
    /// <summary>Route name (the OpenAPI <c>operationId</c>) → name of the route parameter that is a Guid.</summary>
    public static readonly IReadOnlyDictionary<string, string> Operations = new Dictionary<string, string>
    {
        ["cancelInvitation"] = "invitationId",
        ["resendInvitation"] = "invitationId",
    };

    public void Apply(ApplicationModel application)
    {
        foreach (var selector in application.Controllers.SelectMany(controller => controller.Actions).SelectMany(action => action.Selectors))
        {
            var route = selector.AttributeRouteModel;
            if (route?.Name is not { } name || route.Template is not { } template
                || !Operations.TryGetValue(name, out var parameter))
                continue;

            route.Template = template.Replace($"{{{parameter}}}", $"{{{parameter}:guid}}", StringComparison.Ordinal);
        }
    }
}
