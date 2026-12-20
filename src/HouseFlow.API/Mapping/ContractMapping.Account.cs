using HouseFlow.Application.DTOs;
using HouseFlow.Application.OAuth;
using C = HouseFlow.Contracts;

namespace HouseFlow.API.Mapping;

/// <summary>
/// Account perimeter (#551): authentication, profile, settings, administration, API keys, OAuth consents.
/// Same rule as the house perimeter: the services keep their DTOs (strings for the theme, the language, the key scope,
/// the OAuth scopes), the controller answers with the contract type and reads the body in the contract type.
/// </summary>
public static partial class ContractMapping
{
    // ---------------------------------------------------------------------------------------- auth

    /// <remarks>
    /// <c>refreshToken</c> is never in a body: the browser gets it as an HttpOnly cookie. The mapping leaves it out
    /// whatever the service returned, so a controller that forgets to blank it cannot leak it.
    /// </remarks>
    public static C.AuthResponse ToContract(this AuthResponseDto source) => new(
        accessToken: source.AccessToken,
        expiresIn: source.ExpiresIn,
        joinedHouseId: source.JoinedHouseId,
        refreshToken: null,
        user: source.User.ToContract());

    public static C.User ToContract(this UserDto source) => new(
        consentRequired: source.ConsentRequired,
        email: source.Email,
        firstName: source.FirstName,
        id: source.Id,
        isAdmin: source.IsAdmin,
        language: ParseRequired<C.UserLanguage>(source.Language),
        lastName: source.LastName,
        theme: ParseRequired<C.UserTheme>(source.Theme));

    // ---------------------------------------------------------------------------------------- users

    public static C.UserProfile ToContract(this UserProfileDto source) => new(
        consentGivenAt: source.ConsentGivenAt,
        consentPolicyVersion: source.ConsentPolicyVersion,
        consentRequired: source.ConsentRequired,
        createdAt: source.CreatedAt,
        email: source.Email,
        firstName: source.FirstName,
        id: source.Id,
        language: ParseRequired<C.UserProfileLanguage>(source.Language),
        lastName: source.LastName,
        theme: ParseRequired<C.UserProfileTheme>(source.Theme));

    public static C.ConsentStatus ToContract(this ConsentStatusDto source) => new(
        consentGivenAt: source.ConsentGivenAt,
        consentPolicyVersion: source.ConsentPolicyVersion,
        consentRequired: source.ConsentRequired,
        currentPolicyVersion: source.CurrentPolicyVersion);

    public static C.UserSettings ToContract(this UserSettingsDto source) => new(
        language: ParseRequired<C.UserSettingsLanguage>(source.Language),
        theme: ParseRequired<C.UserSettingsTheme>(source.Theme));

    /// <summary>The theme and the language travel as the lower-case strings the service stores (<c>dark</c>, <c>fr</c>).</summary>
    public static UpdateUserSettingsDto ToApplication(this C.UserSettings body) => new(
        Theme: body.Theme.ToString().ToLowerInvariant(),
        Language: body.Language.ToString().ToLowerInvariant());

    // ---------------------------------------------------------------------------------------- admin

    public static C.AdminStats ToContract(this AdminStatsDto source) => new(
        admins: source.Admins,
        devices: source.Devices,
        houses: source.Houses,
        interventions: source.Interventions,
        users: source.Users);

    public static C.AdminUser ToContract(this AdminUserDto source) => new(
        createdAt: source.CreatedAt,
        email: source.Email,
        firstName: source.FirstName,
        housesCount: source.HousesCount,
        id: source.Id,
        isAdmin: source.IsAdmin,
        lastName: source.LastName);

    public static C.AdminUsersPage ToContract(this AdminUsersPageDto source) => new(
        page: source.Page,
        pageSize: source.PageSize,
        total: source.Total,
        users: Map(source.Users, ToContract));

    // ---------------------------------------------------------------------------------------- API keys

    public static C.CreateApiKeyResponse ToContract(this CreateApiKeyResponseDto source) => new(
        createdAt: source.CreatedAt,
        expiresAt: source.ExpiresAt,
        id: source.Id,
        key: source.Key,
        name: source.Name,
        prefix: source.Prefix,
        scope: ParseRequired<C.CreateApiKeyResponseScope>(source.Scope));

    public static C.ApiKeyDto ToContract(this ApiKeyDto source) => new(
        createdAt: source.CreatedAt,
        expiresAt: source.ExpiresAt,
        id: source.Id,
        lastUsedAt: source.LastUsedAt,
        name: source.Name,
        prefix: source.Prefix,
        scope: ParseRequired<C.ApiKeyDtoScope>(source.Scope));

    /// <remarks>
    /// The duration is the contract's closed choice (30, 90, 365). The enum reader accepts any integer, so another value
    /// reaches the service as is, which refuses it (400): the check stays in one place.
    /// </remarks>
    public static CreateApiKeyRequestDto ToApplication(this C.CreateApiKeyRequest body) => new(
        Name: body.Name,
        Scope: body.Scope?.ToString() ?? nameof(C.CreateApiKeyRequestScope.ReadWrite),
        ExpiresInDays: body.ExpiresInDays is { } days ? (int)days : null);

    // ---------------------------------------------------------------------------------------- OAuth

    public static C.OAuthClientInfo ToContract(this OAuthClientInfoDto source) => new(
        clientId: source.ClientId,
        clientName: source.ClientName,
        clientUri: source.ClientUri,
        redirectHosts: source.RedirectHosts.ToList(),
        scopes: Map(source.Scopes, ToOAuthScope),
        verifiedClientOrigin: source.VerifiedClientOrigin);

    public static C.OAuthAuthorization ToContract(this OAuthAuthorizationDto source) => new(
        clientId: source.ClientId,
        clientName: source.ClientName,
        createdAt: source.CreatedAt,
        id: source.Id,
        redirectHosts: source.RedirectHosts.ToList(),
        scopes: Map(source.Scopes, ToOAuthScope));

    /// <summary>The scope strings of the consent (<c>houses:read</c>…), in the order the body listed them.</summary>
    public static List<string> ToWire(this IEnumerable<C.OAuthScope> scopes) => Map(scopes, ScopeToWire);

    private static C.OAuthScope ToOAuthScope(string scope) => scope switch
    {
        OAuthScopes.HousesRead => C.OAuthScope.HousesRead,
        OAuthScopes.HousesWrite => C.OAuthScope.HousesWrite,
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Not a grantable OAuth scope."),
    };

    private static string ScopeToWire(C.OAuthScope scope) => scope switch
    {
        C.OAuthScope.HousesRead => OAuthScopes.HousesRead,
        C.OAuthScope.HousesWrite => OAuthScopes.HousesWrite,
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Not a grantable OAuth scope."),
    };
}
