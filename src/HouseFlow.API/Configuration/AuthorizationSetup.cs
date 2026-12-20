using Microsoft.AspNetCore.Authorization;

namespace HouseFlow.API.Configuration;

/// <summary>Authorization policies of the API, registered in one place and shared with the tests that exercise them.</summary>
public static class AuthorizationSetup
{
    /// <summary>
    /// Authenticated by default (issue #542): the <b>fallback policy</b> requires a signed-in user on
    /// every endpoint that declares no authorization of its own, so a route added without
    /// <c>[Authorize]</c> answers 401 instead of running anonymously. A public route says so with an
    /// explicit <c>[AllowAnonymous]</c> / <c>.AllowAnonymous()</c> (the list is in <c>SECURITY.md</c>).
    /// The policy names no scheme: it authenticates with the default scheme (<c>MultiAuth</c>), like
    /// a bare <c>[Authorize]</c>; endpoints that pin a scheme or a policy are not touched by it.
    /// </summary>
    public static IServiceCollection AddHouseFlowAuthorization(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return services;
    }
}
