using HouseFlow.API.Configuration;

namespace HouseFlow.API.Middleware;

/// <summary>
/// Refuses (400) every request whose <c>Host</c> header is not one of <see cref="HttpEdgeOptions.AllowedHosts"/>
/// (issue #542): the consent page and the protected-resource metadata build URLs from
/// <c>Request.Host</c>, which an unknown host name must not be able to steer.
/// <para>
/// Why not ASP.NET Core's own <c>AllowedHosts</c> filter: it runs before any routing and has no
/// exemption. The health probes must always pass — Azure Container Apps probes with the pod IP as
/// <c>Host</c> (unpredictable), the homelab previews with <c>localhost:8080</c> — and a probe that
/// fails restarts the container in a loop. So <see cref="ExemptPaths"/> skip the check; they expose
/// nothing but the health status.
/// </para>
/// </summary>
public sealed class HostFilterMiddleware(RequestDelegate next, HttpEdgeOptions options)
{
    /// <summary>Probe endpoints, always reachable whatever the <c>Host</c> header says.</summary>
    public static readonly string[] ExemptPaths = ["/alive", "/health"];

    private readonly string[] _allowed = options.ResolveAllowedHosts();

    public Task InvokeAsync(HttpContext context)
    {
        if (IsAllowed(context.Request.Host.Host) || IsExempt(context.Request.Path))
            return next(context);

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return Task.CompletedTask;
    }

    private static bool IsExempt(PathString path) =>
        ExemptPaths.Any(exempt => path.Equals(exempt, StringComparison.OrdinalIgnoreCase));

    private bool IsAllowed(string host) => HostMatcher.IsAllowed(_allowed, host);
}

/// <summary>Host-name comparison: case-insensitive, port ignored (the caller passes the bare host), <c>*.domain</c> wildcards.</summary>
public static class HostMatcher
{
    public static bool IsAllowed(IReadOnlyList<string> allowed, string host)
    {
        if (string.IsNullOrEmpty(host)) return false;

        foreach (var pattern in allowed)
        {
            if (pattern == "*") return true;
            if (pattern.StartsWith("*.", StringComparison.Ordinal))
            {
                // "*.example.com" matches "api.example.com" (any depth), not "example.com" itself.
                if (host.EndsWith(pattern[1..], StringComparison.OrdinalIgnoreCase) && host.Length > pattern.Length - 1)
                    return true;
            }
            else if (string.Equals(host, pattern, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
