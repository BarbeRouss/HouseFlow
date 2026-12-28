using System.Net;
using System.Net.Http.Json;
using HouseFlow.Web.Api.Generated;
using HouseFlow.Web.Rules;

namespace HouseFlow.Web.Api;

/// <summary>
/// The front's API façade (all paths under /api/v1): a thin layer over the clients generated from specs/openapi.yaml
/// (Api/Generated, #553 and #554). The HTTP call and the types come from the contract, this class only turns the client's
/// <see cref="GeneratedApiException"/> into the front's <see cref="ApiException"/> (<see cref="ApiErrorMapper"/>) and adds the
/// user's calendar day (<c>today</c>). The one hand-written call is the data export (a file, not a JSON).
/// Session, refresh and retry are not here: <c>AuthMessageHandler</c> sits on the HttpClient of every call.
/// </summary>
public sealed class ApiService
{
    private readonly HttpClient _http;
    private readonly IAuthClient _auth;
    private readonly IHousesClient _houses;
    private readonly IDevicesClient _devices;
    private readonly IMaintenancesClient _maintenances;
    private readonly IInterventionsClient _interventions;
    private readonly IMembersClient _members;
    private readonly IInvitationsClient _invitations;
    private readonly IUsersClient _users;
    private readonly IAdminClient _admin;
    private readonly IApiKeysClient _apiKeys;
    private readonly IOAuthClient _oauth;

    public ApiService(
        HttpClient http, IAuthClient auth, IHousesClient houses, IDevicesClient devices, IMaintenancesClient maintenances,
        IInterventionsClient interventions, IMembersClient members, IInvitationsClient invitations,
        IUsersClient users, IAdminClient admin, IApiKeysClient apiKeys, IOAuthClient oauth)
    {
        _http = http;
        _auth = auth;
        _houses = houses;
        _devices = devices;
        _maintenances = maintenances;
        _interventions = interventions;
        _members = members;
        _invitations = invitations;
        _users = users;
        _admin = admin;
        _apiKeys = apiKeys;
        _oauth = oauth;
    }

    // ---------- Auth ----------
    public Task<AuthResponse> RegisterAsync(RegisterRequest req, string? invitationToken = null) =>
        CallAsync(ct => _auth.RegisterAsync(req, string.IsNullOrEmpty(invitationToken) ? null : invitationToken, ct));

    public Task<AuthResponse> LoginAsync(LoginRequest req) => CallAsync(ct => _auth.LoginAsync(req, ct));

    // POST /auth/refresh is not here: Auth/SessionRefresher owns it (single-flight, retry on 429/5xx/network).

    /// <summary>
    /// Best-effort server-side revocation: the caller clears the local session whatever happens, so a
    /// network failure here is deliberately not surfaced (the refresh cookie expires on its own).
    /// </summary>
    public async Task LogoutAsync()
    {
        try { await _auth.LogoutAsync(); }
        catch (HttpRequestException) { /* best-effort: session is cleared locally anyway */ }
        catch (GeneratedApiException) { /* an error status is not surfaced either */ }
    }

    // ---------- Houses ----------
    // Every operation that computes a status or checks a date carries `today` (specs/openapi.yaml, parameter « today »):
    // the user's own calendar day, since the API has no business clock. Passed once per call, from ClientDate.
    public Task<HousesListResponse> GetHousesAsync() => CallAsync(ct => _houses.GetHousesAsync(ClientDate.Today, ct));
    /// <summary>
    /// <paramref name="includeArchived"/> fills <c>ArchivedDevices</c> (P09 « Appareils archivés »): one call, so the page's
    /// skeleton covers it. The archived devices stay out of <c>Devices</c>, the counters and the statuses either way.
    /// </summary>
    public Task<HouseDetail> GetHouseAsync(Guid id, bool includeArchived = false) =>
        CallAsync(ct => _houses.GetHouseAsync(id, ClientDate.Today, includeArchived ? true : null, ct));
    public Task<House> CreateHouseAsync(CreateHouseRequest req) => CallAsync(ct => _houses.CreateHouseAsync(req, ct));
    public Task UpdateHouseAsync(Guid id, UpdateHouseRequest req) => CallAsync(ct => _houses.UpdateHouseAsync(req, id, ct));
    public Task DeleteHouseAsync(Guid id) => CallAsync(ct => _houses.DeleteHouseAsync(id, ct));

    // ---------- Devices ----------
    public Task<DeviceDetail> GetDeviceAsync(Guid id) => CallAsync(ct => _devices.GetDeviceAsync(id, ClientDate.Today, ct));
    public Task<Device> CreateDeviceAsync(Guid houseId, CreateDeviceRequest req) =>
        CallAsync(ct => _devices.CreateDeviceAsync(req, houseId, ClientDate.Today, ct));
    public Task UpdateDeviceAsync(Guid id, UpdateDeviceRequest req) => CallAsync(ct => _devices.UpdateDeviceAsync(req, id, ct));
    public Task DeleteDeviceAsync(Guid id) => CallAsync(ct => _devices.DeleteDeviceAsync(id, ct));
    /// <summary>P10 « Archiver l'appareil »: decommissioned, the history is kept (idempotent). Owner and RW.</summary>
    public Task<Device> ArchiveDeviceAsync(Guid id) => CallAsync(ct => _devices.ArchiveDeviceAsync(id, ct));
    /// <summary>P10 « Réactiver »: the device is back in the lists, with its due dates derived from the history (idempotent).</summary>
    public Task<Device> UnarchiveDeviceAsync(Guid id) => CallAsync(ct => _devices.UnarchiveDeviceAsync(id, ct));

    // ---------- Maintenance ----------
    public Task<Maintenance> CreateMaintenanceAsync(Guid deviceId, CreateMaintenanceRequest req) =>
        CallAsync(ct => _maintenances.CreateMaintenanceAsync(req, deviceId, ClientDate.Today, ct));
    /// <summary>
    /// Due date and status the given maintenances would have if they were created now (M4, P06 previews): nothing is written, the
    /// API alone applies the due-date rules (ADR-004). Same order as <paramref name="items"/>.
    /// </summary>
    public async Task<List<MaintenancePreviewResult>> PreviewMaintenancesAsync(
        IReadOnlyList<MaintenancePreviewItem> items, CancellationToken ct = default) =>
        (await CallAsync(c => _maintenances.PreviewMaintenancesAsync(
            new MaintenancePreviewRequest { Items = items.ToList() }, ClientDate.Today, c), ct)).Items;
    public Task<InterventionsResponse> GetDeviceInterventionsAsync(Guid deviceId) =>
        CallAsync(ct => _interventions.GetDeviceInterventionsAsync(deviceId, ct));
    public Task<InterventionCreated> CreateInterventionAsync(Guid maintenanceId, CreateInterventionRequest req) =>
        CallAsync(ct => _interventions.CreateInterventionAsync(req, maintenanceId, ClientDate.Today, ct));
    /// <summary>P07: every task to handle (no limit) + R3 counters + next up-to-date task.</summary>
    public Task<Dashboard> GetDashboardAsync() => CallAsync(ct => _maintenances.GetDashboardAsync(ClientDate.Today, ct));

    /// <summary>M4 edit (partial). Changing the interval recalculates the next due date.</summary>
    public Task<Maintenance> UpdateMaintenanceAsync(Guid maintenanceId, UpdateMaintenanceRequest req) =>
        CallAsync(ct => _maintenances.UpdateMaintenanceAsync(req, maintenanceId, ClientDate.Today, ct));

    public Task DeleteMaintenanceAsync(Guid maintenanceId) => CallAsync(ct => _maintenances.DeleteMaintenanceAsync(maintenanceId, ct));

    /// <summary>M3 edit (owner, RW, tenant).</summary>
    public Task<Intervention> UpdateInterventionAsync(Guid interventionId, UpdateInterventionRequest req) =>
        CallAsync(ct => _interventions.UpdateInterventionAsync(req, interventionId, ClientDate.Today, ct));

    /// <summary>M3 « Supprimer » / C5 « Annuler » (owner, RW). The due date is recalculated (R2).</summary>
    public Task DeleteInterventionAsync(Guid interventionId) => CallAsync(ct => _interventions.DeleteInterventionAsync(interventionId, ct));

    // ---------- Members / Invitations ----------
    public Task<List<HouseMember>> GetMembersAsync(Guid houseId) => CallAsync(ct => _members.GetHouseMembersAsync(houseId, ct));
    /// <summary>P14 : members and pending invitations of every house the caller owns (200 with no house otherwise).</summary>
    public Task<AllCollaboratorsResponse> GetAllCollaboratorsAsync() => CallAsync(ct => _members.GetAllCollaboratorsAsync(ct));
    public Task<List<Invitation>> GetInvitationsAsync(Guid houseId) => CallAsync(ct => _invitations.GetHouseInvitationsAsync(houseId, ct));
    public Task<Invitation> CreateInvitationAsync(Guid houseId, string email, HouseRole role) =>
        CallAsync(ct => _invitations.CreateInvitationAsync(new CreateInvitationRequest { Email = email, Role = role.Wire() }, houseId, ct));
    public Task<InvitationInfo> GetInvitationInfoAsync(string token) => CallAsync(ct => _invitations.GetInvitationInfoAsync(token, ct));
    public Task<AcceptInvitationResponse> AcceptInvitationAsync(string token) => CallAsync(ct => _invitations.AcceptInvitationAsync(token, ct));
    /// <summary>P04 « Refuser » (the invitee).</summary>
    public Task DeclineInvitationAsync(string token) => CallAsync(ct => _invitations.DeclineInvitationAsync(token, ct));
    /// <summary>M5 « Renvoyer » (owner): new token + expiry reset — the previous link stops working.</summary>
    public Task<Invitation> ResendInvitationAsync(Guid invitationId) => CallAsync(ct => _invitations.ResendInvitationAsync(invitationId, ct));
    /// <summary>M5 « Annuler l'invitation » (owner).</summary>
    public Task RevokeInvitationAsync(Guid invitationId) => CallAsync(ct => _invitations.CancelInvitationAsync(invitationId, ct));
    public Task UpdateMemberRoleAsync(Guid memberId, HouseRole role) =>
        CallAsync(ct => _members.UpdateMemberRoleAsync(new UpdateMemberRoleRequest { Role = role.Wire() }, memberId, ct));
    public Task UpdateMemberPermissionsAsync(Guid memberId, bool? canLogInterventions, bool? canViewCosts) =>
        CallAsync(ct => _members.UpdateMemberPermissionsAsync(
            new UpdateMemberPermissionsRequest { CanLogInterventions = canLogInterventions, CanViewCosts = canViewCosts }, memberId, ct));
    public Task RemoveMemberAsync(Guid memberId) => CallAsync(ct => _members.RemoveMemberAsync(memberId, ct));

    // ---------- Settings / API keys ----------
    public Task<UserSettings> UpdateUserSettingsAsync(UserSettings settings) => CallAsync(ct => _users.UpdateUserSettingsAsync(settings, ct));
    public Task<List<ApiKeyDto>> GetApiKeysAsync() => CallAsync(ct => _apiKeys.ListApiKeysAsync(ct));
    public Task<CreateApiKeyResponse> CreateApiKeyAsync(CreateApiKeyRequest req) => CallAsync(ct => _apiKeys.CreateApiKeyAsync(req, ct));
    public Task RevokeApiKeyAsync(Guid id) => CallAsync(ct => _apiKeys.RevokeApiKeyAsync(id, ct));

    // ---------- Account (RGPD) ----------
    /// <summary>RGPD Art. 15 — profil de l'utilisateur connecté.</summary>
    public Task<UserProfile> GetMyProfileAsync() => CallAsync(ct => _users.GetMyProfileAsync(ct));

    /// <summary>RGPD Art. 16 — rectification du prénom, du nom et de l'email.</summary>
    public Task<UserProfile> UpdateMyProfileAsync(UpdateProfileRequest req) => CallAsync(ct => _users.UpdateMyProfileAsync(req, ct));

    /// <summary>RGPD Art. 17 — suppression définitive du compte.</summary>
    public Task DeleteMyAccountAsync(string password) =>
        CallAsync(ct => _users.DeleteMyAccountAsync(new DeleteAccountRequest { Password = password }, ct));

    /// <summary>
    /// RGPD Art. 15 + 20 — télécharge l'export des données. <paramref name="format"/>
    /// vaut <c>json</c> ou <c>csv</c> (archive ZIP). Le nom de fichier est lu dans
    /// l'en-tête Content-Disposition renvoyé par l'API.
    /// Appel écrit à la main : la réponse du contrat est soit un JSON, soit un ZIP (content negotiation), ce que le
    /// client généré ne sait pas rendre (il ne lit que le JSON) ; le fichier est transmis tel quel.
    /// </summary>
    public async Task<DataExportFile> ExportMyDataAsync(string format)
    {
        using var resp = await _http.GetAsync(Today($"/api/v1/users/me/export?format={Uri.EscapeDataString(format)}"));
        if (!resp.IsSuccessStatusCode) throw await ApiErrorMapper.FromResponseAsync(resp);

        var contentType = resp.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        var fileName = resp.Content.Headers.ContentDisposition?.FileNameStar
            ?? resp.Content.Headers.ContentDisposition?.FileName?.Trim('"')
            ?? $"houseflow-data-export.{(format == "csv" ? "zip" : "json")}";

        return new DataExportFile
        {
            Content = await resp.Content.ReadAsByteArrayAsync(),
            FileName = fileName,
            ContentType = contentType
        };
    }

    // ---------- OAuth (#304): /oauth pages, P11 « Applications connectées » ----------
    // Credentials are sent like every call (AuthMessageHandler: BrowserRequestCredentials.Include),
    // so the browser stores the oauthSession cookie these answers set (Path=/connect, HttpOnly).

    /// <summary>Sets the oauthSession cookie that identifies the user on /connect/authorize (session cookie, valid 10 min).</summary>
    public Task CreateOAuthSessionAsync() => CallAsync(ct => _oauth.CreateOAuthSessionAsync(ct));

    /// <summary>
    /// The application asking for access; 404 not_found if unknown. The id travels in the query string
    /// (a metadata-document client_id is a URL: never in the path, the production ingress decodes %2F). The request's redirect_uri lets the API tell whether
    /// the application's origin is verified.
    /// </summary>
    public Task<OAuthClientInfo> GetOAuthClientAsync(string clientId, string? redirectUri = null) =>
        CallAsync(ct => _oauth.GetOAuthClientAsync(clientId, string.IsNullOrEmpty(redirectUri) ? null : redirectUri, ct));

    public Task<List<OAuthAuthorization>> GetOAuthAuthorizationsAsync() =>
        CallAsync(ct => _oauth.ListOAuthAuthorizationsAsync(ct));

    /// <summary>
    /// « Autoriser »: records the consent for the request's redirect URI — its host is the one
    /// consented to (another host of the same client asks again), the ticked scopes replace those
    /// granted before (a scope dropped revokes the application's tokens) — and refreshes the
    /// oauthSession cookie. 400 validation_failed if the redirect URI is not registered for the client.
    /// </summary>
    public Task<OAuthAuthorization> GrantOAuthAuthorizationAsync(string clientId, string redirectUri, IEnumerable<string> scopes) =>
        CallAsync(ct => _oauth.GrantOAuthAuthorizationAsync(
            new GrantOAuthAuthorizationRequest { ClientId = clientId, RedirectUri = redirectUri, Scopes = scopes.Select(ContractValues.ToOAuthScope).ToList() }, ct));

    /// <summary>« Révoquer »: the authorization and every token issued under it stop working at once.</summary>
    public Task RevokeOAuthAuthorizationAsync(string id) => CallAsync(ct => _oauth.RevokeOAuthAuthorizationAsync(id, ct));

    // ---------- Consent / legal ----------
    public Task<ConsentStatus> RecordConsentAsync(ConsentRequest req) => CallAsync(ct => _users.RecordConsentAsync(req, ct));

    // ---------- Admin ----------
    public Task<AdminStats> GetAdminStatsAsync() => CallAsync(ct => _admin.GetAdminStatsAsync(ct));
    public Task<AdminUsersPage> GetAdminUsersAsync(string? search = null, int page = 1, int pageSize = 20) =>
        CallAsync(ct => _admin.ListAdminUsersAsync(string.IsNullOrWhiteSpace(search) ? null : search.Trim(), page, pageSize, ct));
    public Task<AdminUser> SetUserAdminAsync(Guid userId, bool isAdmin) =>
        CallAsync(ct => _admin.SetUserAdminAsync(userId, new SetUserAdminRequest { IsAdmin = isAdmin }, ct));

    // ---------- transport ----------
    private static string Today(string url) => ClientDate.WithToday(url);

    /// <summary>
    /// Runs a call of a generated client and maps its error to the front's <see cref="ApiException"/> — the same mapping as
    /// the hand-written calls (<see cref="ApiErrorMapper"/>), so every screen keeps its messages and its branching on
    /// the status and the ProblemDetails <c>code</c>.
    /// </summary>
    private static async Task<T> CallAsync<T>(Func<CancellationToken, Task<T>> call, CancellationToken ct = default)
    {
        try { return await call(ct); }
        catch (GeneratedApiException ex) { throw ApiErrorMapper.FromGenerated(ex); }
    }

    private static async Task CallAsync(Func<CancellationToken, Task> call, CancellationToken ct = default)
    {
        try { await call(ct); }
        catch (GeneratedApiException ex) { throw ApiErrorMapper.FromGenerated(ex); }
    }
}
