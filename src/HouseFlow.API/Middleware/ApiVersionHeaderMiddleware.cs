namespace HouseFlow.API.Middleware;

/// <summary>
/// The version of the public API contract (ADR-003 §5, #425). The single source of truth in the code
/// is <see cref="Version"/>; a unit test keeps it equal to <c>info.version</c> of
/// <c>specs/openapi.yaml</c>, so a version bump touches both files.
/// </summary>
public static class ApiContract
{
    /// <summary>Name of the response header carrying <see cref="Version"/>.</summary>
    public const string VersionHeader = "HouseFlow-Api-Version";

    /// <summary>The path prefix of the versioned API; the header is set on this prefix only.</summary>
    public static readonly PathString PathPrefix = new("/api/v1");

    /// <summary><c>info.version</c> of <c>specs/openapi.yaml</c>.</summary>
    public const string Version = "0.11.0";
}

/// <summary>
/// Adds <c>HouseFlow-Api-Version: &lt;info.version&gt;</c> to every response under <c>/api/v1</c>, errors
/// included (401, 403, 404, 429, 5xx, ProblemDetails). The header is set when the response starts, so it
/// survives an exception handler that clears the response. Routes outside the contract (<c>/connect</c>,
/// <c>/.well-known</c>, <c>/mcp</c>, <c>/health</c>) are not touched.
/// </summary>
public class ApiVersionHeaderMiddleware
{
    private readonly RequestDelegate _next;

    public ApiVersionHeaderMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments(ApiContract.PathPrefix))
        {
            context.Response.OnStarting(static state =>
            {
                var response = (HttpResponse)state;
                response.Headers[ApiContract.VersionHeader] = ApiContract.Version;
                return Task.CompletedTask;
            }, context.Response);
        }

        return _next(context);
    }
}
