namespace HouseFlow.Application.DTOs;

/// <summary>
/// An OAuth client as shown on the consent screen. <see cref="RedirectHosts"/> (hosts of the
/// registered redirect URIs, see <c>RedirectUriPolicy.DisplayHost</c>) is where the user is sent
/// back — the only trustworthy identity of a dynamically registered client, whose name is self-declared.
/// <see cref="VerifiedClientOrigin"/> is set for a client identified by a metadata document (#308)
/// whose request sends the user to the host of its <c>client_id</c>.
/// </summary>
public record OAuthClientInfoDto(
    string ClientId,
    string ClientName,
    string? ClientUri,
    IReadOnlyList<string> RedirectHosts,
    IReadOnlyList<string> Scopes,
    string? VerifiedClientOrigin = null);

/// <summary>
/// A valid consent of the user to an OAuth client (a permanent OpenIddict authorization), with the
/// redirect hosts it was given for — where the client receives access, which « Applications
/// connectées » shows besides the self-declared name.
/// </summary>
public record OAuthAuthorizationDto(
    string Id,
    string ClientId,
    string ClientName,
    IReadOnlyList<string> RedirectHosts,
    IReadOnlyList<string> Scopes,
    DateTime CreatedAt);

// GrantOAuthAuthorizationRequestDto → HouseFlow.Contracts.GrantOAuthAuthorizationRequest (the controller reads the contract type, #551)
