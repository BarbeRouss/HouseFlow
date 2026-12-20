using HouseFlow.API.Authentication;
using HouseFlow.API.Configuration;
using HouseFlow.API.Extensions;
using HouseFlow.API.Filters;
using HouseFlow.API.Generated;
using HouseFlow.API.Mapping;
using HouseFlow.API.OAuth;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using C = HouseFlow.Contracts;

namespace HouseFlow.API.Controllers;

// Verbs and routes come from the generated base (specs/openapi.yaml): never repeated here.
[ApiController]
// Credential checks (login, register): 5/min per client. The session endpoints below override it
// with RateLimitPolicies.Session — see there.
[EnableRateLimiting(RateLimitPolicies.Credentials)]
public class AuthController : AuthControllerBase
{
    private readonly IAuthService _authService;
    private readonly SameSiteMode _cookieSameSite;
    private readonly ILogger<AuthController> _logger;

    public AuthController(IAuthService authService, IConfiguration configuration, ILogger<AuthController> logger)
    {
        _authService = authService;
        _logger = logger;
        _cookieSameSite = RefreshTokenCookie.ResolveSameSite(configuration);
    }

    [AllowAnonymous]
    [ProducesResponseType(typeof(C.AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public override async Task<ActionResult<C.AuthResponse>> Register(
        [FromBody] RegisterRequestDto body, [FromQuery] string? invitationToken = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var ipAddress = GetIpAddress();
            var response = await _authService.RegisterAsync(body, ipAddress, invitationToken);

            // Set refresh token in HttpOnly cookie (and forget the OAuth session, see StartSession)
            StartSession(response);

            // The refresh token never goes in the response body (security): ToContract leaves it out, it travels in the cookie.
            return Ok(response.ToContract());
        }
        catch (ConflictException ex)
        {
            return ApiProblem.FromException(HttpContext, StatusCodes.Status409Conflict, ex);
        }
        catch (InvalidOperationException ex)
        {
            return ApiProblem.FromException(HttpContext, StatusCodes.Status400BadRequest, ex);
        }
    }

    [AllowAnonymous]
    [ProducesResponseType(typeof(C.AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public override async Task<ActionResult<C.AuthResponse>> Login(
        [FromBody] LoginRequestDto body, CancellationToken cancellationToken = default)
    {
        try
        {
            var ipAddress = GetIpAddress();
            var response = await _authService.LoginAsync(body, ipAddress);

            // Set refresh token in HttpOnly cookie (and forget the OAuth session, see StartSession)
            StartSession(response);

            // The refresh token never goes in the response body (security): ToContract leaves it out, it travels in the cookie.
            return Ok(response.ToContract());
        }
        catch (UnauthorizedAccessException ex)
        {
            return ApiProblem.FromException(HttpContext, StatusCodes.Status401Unauthorized, ex);
        }
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Session)]
    [ProducesResponseType(typeof(C.AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public override async Task<ActionResult<C.AuthResponse>> RefreshToken(CancellationToken cancellationToken = default)
    {
        try
        {
            // A browser can hold two refreshToken cookies (the pre-2026-09-11 one, path "/", next to the
            // current one): the first that the service accepts wins, in Cookie header order (#381).
            var candidates = RefreshTokenCookie.ReadAll(Request);

            if (candidates.Count == 0)
            {
                // The only refusal the service cannot log (it never sees the request): without it, a
                // browser that does not send its cookie back is invisible in production (#381).
                // No personal data: no user is known here.
                _logger.LogInformation("Refresh without cookie (origin present: {HasOrigin})",
                    Request.Headers.ContainsKey("Origin"));
                return ApiProblem.Create(HttpContext, StatusCodes.Status401Unauthorized,
                    "Refresh token not found", ErrorCodes.InvalidRefreshToken);
            }

            if (candidates.Count > 1)
            {
                // Counts the browsers that still hold the legacy cookie, to know when it is safe to
                // forget this case. No personal data.
                _logger.LogWarning("Refresh with {Count} refreshToken cookies (legacy path cookie suspected)",
                    candidates.Count);
            }

            var ipAddress = GetIpAddress();
            AuthResponseDto? response = null;
            UnauthorizedAccessException? lastRefusal = null;
            foreach (var candidate in candidates)
            {
                try
                {
                    response = await _authService.RefreshTokenAsync(candidate, ipAddress);
                    break;
                }
                catch (UnauthorizedAccessException ex)
                {
                    lastRefusal = ex;
                }
            }

            if (response is null)
            {
                // Even a refused refresh forgets the legacy cookie, otherwise it would be refused again.
                RefreshTokenCookie.ClearLegacyIfPresent(Response, _cookieSameSite);
                return ApiProblem.FromException(HttpContext, StatusCodes.Status401Unauthorized, lastRefusal!);
            }

            // Set new refresh token in HttpOnly cookie
            SetRefreshTokenCookie(response.RefreshToken!, response.RefreshCookieExpiresAt);

            // The refresh token never goes in the response body (security): ToContract leaves it out, it travels in the cookie.
            return Ok(response.ToContract());
        }
        catch (UnauthorizedAccessException ex)
        {
            return ApiProblem.FromException(HttpContext, StatusCodes.Status401Unauthorized, ex);
        }
    }

    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Session)]
    [ProducesResponseType(typeof(C.MessageResponse), StatusCodes.Status200OK)]
    public override async Task<ActionResult<C.MessageResponse>> Logout(CancellationToken cancellationToken = default)
    {
        try
        {
            // Get refresh token from cookie and revoke it
            // Every refreshToken the browser holds (see RefreshToken): the legacy one must not survive a logout.
            var ipAddress = GetIpAddress();
            foreach (var refreshToken in RefreshTokenCookie.ReadAll(Request))
            {
                try { await _authService.RevokeTokenAsync(refreshToken, ipAddress); }
                catch (InvalidOperationException) { /* unknown or already revoked: the others still count */ }
            }

            // Clear refresh token cookie (and the OAuth session, see ClearSessionCookies)
            ClearSessionCookies();

            return Ok(new C.MessageResponse("Logged out successfully"));
        }
        catch
        {
            // Even if revoke fails, clear the cookies
            ClearSessionCookies();
            return Ok(new C.MessageResponse("Logged out successfully"));
        }
    }

    /// <summary>
    /// The refresh cookie, and the OAuth session cookie (<c>oauthSession</c>, 10 min): on a shared
    /// browser, the next person to start an OAuth authorization must not be taken for the one who
    /// just logged out — an application they had authorized would get a code for their account.
    /// </summary>
    private void ClearSessionCookies()
    {
        RefreshTokenCookie.Clear(Response, _cookieSameSite);
        OAuthSessionCookie.Clear(Response, _cookieSameSite);
    }

    /// <summary>
    /// A login or a registration: a new identity in this browser. The OAuth session cookie of the
    /// previous one (<c>oauthSession</c>, up to 10 min) is cleared before the refresh cookie is set:
    /// on a shared browser, an application the new user connects would otherwise be handed a code
    /// for the previous user's account.
    /// </summary>
    private void StartSession(AuthResponseDto response)
    {
        OAuthSessionCookie.Clear(Response, _cookieSameSite);
        SetRefreshTokenCookie(response.RefreshToken!, response.RefreshCookieExpiresAt);
    }

    /// <param name="expires">
    /// Expiration d'un cookie persistant (« se souvenir de moi ») ; null pour un cookie de session.
    /// </param>
    private void SetRefreshTokenCookie(string refreshToken, DateTime? expires) =>
        RefreshTokenCookie.Append(Response, refreshToken, _cookieSameSite, expires);

    private string? GetIpAddress() => HttpContext.GetClientIp();
}
