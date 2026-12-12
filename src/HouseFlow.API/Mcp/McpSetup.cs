using System.Text.Json;
using HouseFlow.API.OAuth;
using HouseFlow.API.Configuration;
using HouseFlow.Application.OAuth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OpenIddict.Validation.AspNetCore;

namespace HouseFlow.API.Mcp;

/// <summary>
/// The MCP servers: one process (one <c>AddMcpServer</c>), two endpoints that announce themselves, and expose their
/// tools, per request (stateless: <c>ConfigureSessionOptions</c> runs on every request).
/// <list type="bullet">
/// <item><c>/mcp</c> (issue #305): the user's data, a resource server of the embedded authorization server (#304). It
/// accepts OAuth access tokens only — never the REST API's own JWTs or API keys — whose audience is the MCP resource
/// and whose scopes cover the tool called.</item>
/// <item><c>/mcp-docs</c> (issue #396): the public API documentation, anonymous and read-only, no user data. A sibling
/// segment, not <c>/mcp/docs</c>: <c>StartsWithSegments("/mcp")</c> (401 challenge, OAuth resource) must not catch it.</item>
/// </list>
/// </summary>
public static class McpSetup
{
    public const string AuthorizationPolicy = "McpRead";
    /// <summary>Path of the documentation server: public, outside the OAuth resource (<c>/mcp</c>) on purpose.</summary>
    public const string DocsPath = "/mcp-docs";

    public const string ProtectedResourceMetadataPath = "/.well-known/oauth-protected-resource";

    public static IServiceCollection AddHouseFlowMcp(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<McpCaller>();

        services.AddAuthorizationBuilder().AddPolicy(AuthorizationPolicy, policy => policy
            .AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.Resource is HttpContext http && McpCaller.IsTokenForThisServer(http, context.User)));

        services.AddSingleton(_ => ApiDocsCatalog.LoadEmbedded());

        services.AddMcpServer()
            .WithHttpTransport(options =>
            {
                options.Stateless = true; // no session to keep: every call re-authenticates
                options.ConfigureSessionOptions = (http, server, _) =>
                {
                    ConfigureServer(server, IsDocsRequest(http.Request));
                    return Task.CompletedTask;
                };
            })
            .WithTools<HouseFlowTools>()
            .WithTools<ApiDocsTools>()
            .WithHouseFlowRequestFilters();

        return services;
    }

    /// <summary>
    /// The call-tool filters, outermost first: the usage measure (#451) goes around the argument validation (#400) so a
    /// validation error is measured too. A test fixes this order.
    /// </summary>
    public static IMcpServerBuilder WithHouseFlowRequestFilters(this IMcpServerBuilder builder) =>
        builder.WithUsageAnalytics().WithArgumentValidation();

    public static bool IsDocsRequest(HttpRequest request) => request.Path.StartsWithSegments(DocsPath);

    /// <summary>
    /// The identity and the tools of the endpoint called: each server announces its own name and description to MCP
    /// clients, and exposes only its own tools (the data tools never answer on <c>/mcp-docs</c>, nor the other way round).
    /// </summary>
    public static void ConfigureServer(McpServerOptions server, bool docs)
    {
        if (docs)
        {
            server.ServerInfo = new Implementation
            {
                Name = "houseflow-api-docs",
                Title = "HouseFlow API documentation (public, no user data)",
                Description = "Public documentation of the HouseFlow REST API. Anonymous and read-only: it gives no access to any user's data.",
                Version = server.ServerInfo?.Version ?? "1.0.0"
            };
            server.ServerInstructions =
                "This server documents the HouseFlow REST API (the operations available with an API key, their parameters and " +
                "schemas, the authentication). It is public and gives no access to anyone's houses or devices. " +
                "Start with get_authentication_guide, then list_operations or search_documentation, then get_operation.";
        }
        else
        {
            server.ServerInfo = new Implementation
            {
                Name = "houseflow",
                Title = "HouseFlow: my houses",
                Description = "The houses, devices and maintenance interventions of the signed-in HouseFlow user (OAuth).",
                Version = server.ServerInfo?.Version ?? "1.0.0"
            };
        }

        if (server.ToolCollection is { } tools)
        {
            foreach (var tool in tools.ToList())
                if (ApiDocsTools.ToolNames.Contains(tool.ProtocolTool.Name) != docs) tools.Remove(tool);
        }
    }

    /// <summary>
    /// Before authentication, on <c>/mcp-docs</c>: drops every credential from the request. The documentation server is
    /// anonymous and uses none, so a key or a token is neither validated (no database lookup, no <c>LastUsedAt</c>),
    /// nor attached to the request, nor logged: it is served as an anonymous request.
    /// </summary>
    public static void UseHouseFlowMcpDocsAnonymous(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (IsDocsRequest(context.Request))
            {
                context.Request.Headers.Remove("Authorization");
                context.Request.Headers.Remove("X-API-Key");
                context.Request.Headers.Remove("Cookie");
            }
            await next();
        });
    }

    /// <summary>Before authentication: the challenge is written by the authorization middleware.</summary>
    public static void UseHouseFlowMcpChallenge(this WebApplication app)
    {
        // A 401 tells the client where to discover the authorization server (RFC 9728 §5.1).
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments(OAuthResources.McpPath))
            {
                context.Response.OnStarting(() =>
                {
                    if (context.Response.StatusCode == StatusCodes.Status401Unauthorized)
                    {
                        var metadata = $"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}{ProtectedResourceMetadataPath}";
                        context.Response.Headers.WWWAuthenticate = $"Bearer resource_metadata=\"{metadata}\"";
                    }
                    return Task.CompletedTask;
                });
            }
            await next();
        });
    }

    public static void MapHouseFlowMcp(this WebApplication app)
    {
        app.MapMcp(OAuthResources.McpPath).RequireAuthorization(AuthorizationPolicy);
        app.MapMcp(DocsPath).AllowAnonymous().RequireRateLimiting(RateLimitPolicies.PublicDocs);

        // RFC 9728: with and without the path suffix of the resource.
        app.MapGet(ProtectedResourceMetadataPath, ProtectedResourceMetadata).AllowAnonymous();
        app.MapGet(ProtectedResourceMetadataPath + OAuthResources.McpPath, ProtectedResourceMetadata).AllowAnonymous();
    }

    private static IResult ProtectedResourceMetadata(HttpRequest request, IOptions<OAuthOptions> options)
    {
        var settings = options.Value;
        var origin = $"{request.Scheme}://{request.Host}{request.PathBase}/";
        var issuer = string.IsNullOrEmpty(settings.Issuer) ? origin : settings.Issuer;

        return Results.Json(new Dictionary<string, object>
        {
            ["resource"] = OAuthResources.Allowed(request, settings)[0],
            ["authorization_servers"] = new[] { issuer },
            ["scopes_supported"] = OAuthScopes.Grantable,
            ["bearer_methods_supported"] = new[] { "header" },
            ["resource_name"] = "HouseFlow"
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }
}
