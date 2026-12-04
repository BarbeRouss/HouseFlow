using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HouseFlow.API.Filters;

/// <summary>
/// Global filter that enforces ReadWrite scope for API key authenticated write operations.
/// GET/HEAD/OPTIONS requests are always allowed. POST/PUT/DELETE/PATCH require ReadWrite scope.
/// JWT-authenticated requests (no api_key_scope claim) are not affected.
/// API key management (/api/v1/users/api-keys) is JWT-only, so a key never reaches this filter there.
/// </summary>
public class ApiKeyScopeEnforcementFilter : IAuthorizationFilter
{
    private static readonly HashSet<string> ReadOnlyMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "GET", "HEAD", "OPTIONS"
    };

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        // Only enforce on write methods
        if (ReadOnlyMethods.Contains(context.HttpContext.Request.Method))
            return;

        var scopeClaim = context.HttpContext.User.FindFirst("api_key_scope");

        // No scope claim means JWT auth — allow
        if (scopeClaim == null)
            return;

        if (scopeClaim.Value == "ReadOnly")
        {
            // ProblemDetails with code `forbidden`, like every other 403 of the API (specs/openapi.yaml, ApiKeyAuth).
            context.Result = ApiProblem.Create(context.HttpContext, StatusCodes.Status403Forbidden,
                "This API key has read-only access. A ReadWrite key is required for this operation.");
        }
    }
}
