using System.Security.Claims;
using HouseFlow.API.Configuration;
using HouseFlow.API.Filters;
using HouseFlow.API.Generated;
using HouseFlow.API.Mapping;
using HouseFlow.API.OAuth;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using C = HouseFlow.Contracts;

namespace HouseFlow.API.Controllers;

/// <summary>
/// The front end's side of the OAuth flow (issue #304): opening the <c>oauthSession</c> used by
/// <c>/connect/authorize</c>, the consent screen, and the « Applications connectées » settings.
/// Verbs and routes come from the generated base (specs/openapi.yaml): never repeated here.
/// </summary>
[ApiController]
// Granting a third party access to the account is a personal act: like the RGPD actions, it only
// travels in the app's JWT — never in an API key handed to an integration.
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[EnableRateLimiting(RateLimitPolicies.Session)]
public class OAuthController : OAuthControllerBase
{
    private readonly OAuthConsentService _consents;
    private readonly OAuthSessionCookie _sessionCookie;
    private readonly ILogger<OAuthController> _logger;

    public OAuthController(
        OAuthConsentService consents, OAuthSessionCookie sessionCookie, ILogger<OAuthController> logger)
    {
        _consents = consents;
        _sessionCookie = sessionCookie;
        _logger = logger;
    }

    /// <summary>Opens the OAuth session of the logged-in user: the <c>oauthSession</c> cookie (10 min, path /connect).</summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public override Task<IActionResult> CreateOAuthSession(CancellationToken cancellationToken = default)
    {
        _sessionCookie.Append(Response, GetUserId());
        return Task.FromResult<IActionResult>(NoContent());
    }

    /// <summary>
    /// The client shown on the consent screen. <paramref name="redirectUri"/> is the <c>redirect_uri</c>
    /// of the request on screen, which decides whether the client's origin is shown as verified.
    /// The <c>client_id</c> of a metadata document is a URL: it travels in the query string, never in
    /// the path — the production ingress decodes <c>%2F</c> before Kestrel, which loses the route.
    /// </summary>
    [ProducesResponseType(typeof(C.OAuthClientInfo), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.OAuthClientInfo>> GetOAuthClient(
        [FromQuery] string clientId, [FromQuery] string? redirectUri = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(clientId))
            return ApiProblem.Create(HttpContext, StatusCodes.Status400BadRequest,
                "clientId is required", ErrorCodes.ValidationFailed);

        var application = await _consents.FindClientAsync(clientId, cancellationToken);
        if (application is null)
            return ApiProblem.Create(HttpContext, StatusCodes.Status404NotFound, "Unknown OAuth client", ErrorCodes.NotFound);

        return Ok((await _consents.DescribeClientAsync(application, redirectUri, cancellationToken)).ToContract());
    }

    /// <summary>The applications the user has authorized (valid consents), most recent first.</summary>
    [ProducesResponseType(typeof(List<C.OAuthAuthorization>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public override async Task<ActionResult<IEnumerable<C.OAuthAuthorization>>> ListOAuthAuthorizations(
        CancellationToken cancellationToken = default) =>
        Ok((await _consents.ListAsync(GetUserId(), cancellationToken)).Select(authorization => authorization.ToContract()).ToList());

    /// <summary>
    /// « Autoriser » on the consent screen: records the checked scopes (they replace those of an
    /// existing consent — withdrawing one revokes the tokens issued under it) for the host of the
    /// redirect URI on screen, and refreshes the <c>oauthSession</c> cookie for the return to
    /// <c>/connect/authorize</c>, naming the client just consented to: that return issues the code
    /// instead of showing the consent screen again.
    /// </summary>
    [ProducesResponseType(typeof(C.OAuthAuthorization), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.OAuthAuthorization>> GrantOAuthAuthorization(
        [FromBody] C.GrantOAuthAuthorizationRequest body, CancellationToken cancellationToken = default)
    {
        var application = await _consents.FindClientAsync(body.ClientId, cancellationToken);
        if (application is null)
            return ApiProblem.Create(HttpContext, StatusCodes.Status404NotFound, "Unknown OAuth client", ErrorCodes.NotFound);

        var clientScopes = await _consents.GetClientScopesAsync(application, cancellationToken);
        var scopes = body.Scopes.ToWire().Distinct(StringComparer.Ordinal).ToList();
        if (scopes.Count == 0 || !scopes.All(scope => clientScopes.Contains(scope, StringComparer.Ordinal)))
            return ApiProblem.Create(HttpContext, StatusCodes.Status400BadRequest,
                $"scopes must be a non-empty subset of the client's scopes ({string.Join(' ', clientScopes)})",
                ErrorCodes.ValidationFailed);

        // The redirect URI of the request on screen: one the client registered, by the rule the
        // authorization endpoint applies. The consent covers its host — not the client's others.
        if (!Uri.TryCreate(body.RedirectUri, UriKind.Absolute, out var redirectUri)
            || !await _consents.IsRedirectUriOfAsync(application, body.RedirectUri, cancellationToken))
            return ApiProblem.Create(HttpContext, StatusCodes.Status400BadRequest,
                "redirectUri must be one of the client's redirect URIs", ErrorCodes.ValidationFailed);

        var userId = GetUserId();
        var authorization = await _consents.GrantAsync(userId, application, scopes, redirectUri, cancellationToken);

        _logger.LogInformation("OAuth consent granted to client {ClientId} by user {UserId}", body.ClientId, userId);

        _sessionCookie.Append(Response, userId, consentedClientId: body.ClientId);
        return StatusCode(StatusCodes.Status201Created, authorization.ToContract());
    }

    /// <summary>« Révoquer » in the settings: the consent and every token issued under it stop working at once.</summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<IActionResult> RevokeOAuthAuthorization(string id, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        if (!await _consents.RevokeAsync(userId, id, cancellationToken))
            return ApiProblem.Create(HttpContext, StatusCodes.Status404NotFound, "Unknown OAuth authorization", ErrorCodes.NotFound);

        _logger.LogInformation("OAuth authorization {AuthorizationId} revoked by user {UserId}", id, userId);
        return NoContent();
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier) ?? User.FindFirst("sub");
        return Guid.Parse(userIdClaim!.Value);
    }
}
