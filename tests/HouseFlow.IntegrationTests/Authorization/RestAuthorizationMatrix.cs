using HouseFlow.Application.Common;
using static HouseFlow.IntegrationTests.Authorization.Actor;

namespace HouseFlow.IntegrationTests.Authorization;

/// <summary>
/// THE declarative table of the REST authorization rules (#529): for every operation of
/// <c>specs/openapi.yaml</c> and each of the nine <see cref="Actor"/>s, the status the rule gives.
/// <para>
/// The rules, by family (a rule is written here and nowhere else; the cases are generated from it):
/// </para>
/// <list type="bullet">
/// <item><b>House operations</b>: a role below the one the operation needs → 403; anonymous → 401; a
/// ReadOnly API key on a write → 403 (#406); a user who is not a member of the house (and the platform
/// administrator, who is not one either) → <b>404</b>, so that nothing tells whether the house exists.
/// An unknown id gives the same 404 (see <c>UnknownIdCases</c>).</item>
/// <item><b>User operations</b>: they only concern the signed-in user, so the house roles are not applicable.
/// Authenticated operations that accept an API key answer a key like the user (a ReadOnly key on a write → 403);
/// the ones reserved to the JWT (<c>/users/*</c>, <c>/oauth/*</c>) answer a key 401, because the Bearer scheme does
/// not recognize it; <c>/admin/*</c> answers 403 to any non-administrator and to any API key (a key never carries the
/// administrator role), 401 without authentication.</item>
/// <item><b>Public / by token operations</b>: <c>/auth/*</c> and <c>GET /invitations/{token}</c> do not look at who
/// calls. The API key filter still refuses a ReadOnly key on a write, anonymous operations included.</item>
/// </list>
/// <para>
/// Cells where the API does not follow the rule are <see cref="Expect.KnownGap"/>: they keep the value the RULE
/// expects and name the issue that tracks the gap (see <see cref="NonMemberIssue"/>).
/// </para>
/// </summary>
public static class RestAuthorizationMatrix
{
    /// <summary>
    /// Tracks the gap « a non-member of an existing house gets 403, the rule says 404 ». The code and the published
    /// contract follow another convention (403 when the resource exists, 404 when it does not). Changing it is a
    /// contract decision for BarbeRouss; until the follow-up issue exists the gap is tracked on #529 itself.
    /// </summary>
    public const int NonMemberIssue = 529;

    private const string NonMemberReason =
        "rule: a non-member gets 404 (no leak of existence); code and contract answer 403 when the resource exists";

    private static readonly Expect NonMemberGap = Expect.Gap(404, NonMemberIssue, NonMemberReason);

    private const string UserRoleNa = "house role irrelevant: the operation only concerns the signed-in user";
    private const string PublicRoleNa = "public operation: who is signed in does not matter, see the anonymous and signed-in columns";

    // ------------------------------------------------------------------------------------------ rules

    /// <summary>The lowest role that may do an operation of a house.</summary>
    private enum Access
    {
        /// <summary>Any member: owner, RW, RO, tenant.</summary>
        Viewer,
        /// <summary>Whoever may log an intervention: owner, RW, tenant (while the owner leaves the right on).</summary>
        Logger,
        /// <summary>Owner and RW collaborator.</summary>
        Editor,
        /// <summary>Whoever may handle invitations: owner, and RW for tenant invitations.</summary>
        Inviter,
        OwnerOnly
    }

    private enum UserAuth
    {
        /// <summary>Default scheme: a JWT or an API key.</summary>
        JwtOrKey,
        /// <summary>Bearer scheme only: an API key is not recognized.</summary>
        JwtOnly
    }

    private static Dictionary<Actor, Expect> HouseRule(Access access, bool write, int ok)
    {
        Expect Allowed(bool allowed) => Expect.Is(allowed ? ok : 403);
        return new()
        {
            [Owner] = Expect.Is(ok),
            [CollaboratorRW] = Allowed(access != Access.OwnerOnly),
            [CollaboratorRO] = Allowed(access == Access.Viewer),
            [Tenant] = Allowed(access is Access.Viewer or Access.Logger),
            [NonMember] = NonMemberGap,
            [Anonymous] = Expect.Is(401),
            [ApiKeyReadOnly] = write ? Expect.Is(403) : Expect.Is(ok),
            [ApiKeyReadWrite] = Expect.Is(ok),
            [PlatformAdmin] = NonMemberGap
        };
    }

    private static Dictionary<Actor, Expect> UserRule(UserAuth auth, bool write, int ok)
    {
        var na = Expect.NA(UserRoleNa);
        return new()
        {
            [Owner] = na,
            [CollaboratorRO] = na,
            [CollaboratorRW] = na,
            [Tenant] = na,
            [PlatformAdmin] = na,
            [NonMember] = Expect.Is(ok),
            [Anonymous] = Expect.Is(401),
            [ApiKeyReadOnly] = auth == UserAuth.JwtOnly ? Expect.Is(401) : write ? Expect.Is(403) : Expect.Is(ok),
            [ApiKeyReadWrite] = auth == UserAuth.JwtOnly ? Expect.Is(401) : Expect.Is(ok)
        };
    }

    private static Dictionary<Actor, Expect> AdminRule(int ok) => new()
    {
        [Owner] = Expect.Is(403),
        [CollaboratorRO] = Expect.Is(403),
        [CollaboratorRW] = Expect.Is(403),
        [Tenant] = Expect.Is(403),
        [NonMember] = Expect.Is(403),
        [Anonymous] = Expect.Is(401),
        [ApiKeyReadOnly] = Expect.Is(403),
        [ApiKeyReadWrite] = Expect.Is(403),
        [PlatformAdmin] = Expect.Is(ok)
    };

    private static Dictionary<Actor, Expect> PublicRule(bool write, int ok)
    {
        var na = Expect.NA(PublicRoleNa);
        return new()
        {
            [Owner] = na,
            [CollaboratorRO] = na,
            [CollaboratorRW] = na,
            [Tenant] = na,
            [PlatformAdmin] = na,
            [NonMember] = Expect.Is(ok),
            [Anonymous] = Expect.Is(ok),
            [ApiKeyReadOnly] = write ? Expect.Is(403) : Expect.Is(ok),
            [ApiKeyReadWrite] = Expect.Is(ok)
        };
    }

    // ------------------------------------------------------------------------------------------ builders

    private static string Url(string path) => MatrixWorld.Api + path;

    /// <summary>An operation of a house. <paramref name="dedicated"/>: it destroys or changes what it runs on, so each case gets a house of its own.</summary>
    private static Row HouseOp(
        HttpMethod method, string path, Access access, int ok, Func<Ids, string> url, string rule,
        Func<Ids, object?>? body = null, Needs needs = Needs.None, bool dedicated = false)
    {
        var write = method != HttpMethod.Get;
        return new Row(method.Method, path, Family.House, rule, HouseRule(access, write, ok),
            Prepare: async (w, actor) =>
            {
                // A case that must be refused before reaching the resource never gets one of its own (and never touches the shared one).
                var ids = !dedicated ? w.Shared
                    : actor is Anonymous or ApiKeyReadOnly ? Ids.Unknown()
                    : await w.FreshHouseAsync(actor, needs);
                return new Prepared(method, Url(url(ids)), w.CredentialsOf(actor), body?.Invoke(ids));
            },
            PrepareUnknownId: w =>
            {
                var ids = Ids.Unknown();
                return Task.FromResult(new Prepared(method, Url(url(ids)), w.CredentialsOf(Owner), body?.Invoke(ids)));
            });
    }

    private static Row UserOp(
        HttpMethod method, string path, UserAuth auth, int ok, string rule,
        Func<MatrixWorld, Actor, Task<Prepared>> prepare, Func<MatrixWorld, Task<Prepared>>? unknown = null) =>
        new(method.Method, path, Family.User, rule, UserRule(auth, method != HttpMethod.Get, ok), prepare, unknown);

    /// <summary>An operation without a resource, sent as the shared identity of the actor.</summary>
    private static Row SimpleUserOp(HttpMethod method, string path, UserAuth auth, int ok, string rule, object? body = null) =>
        UserOp(method, path, auth, ok, rule,
            (w, actor) => Task.FromResult(new Prepared(method, Url(path), w.CredentialsOf(actor), body)));

    private static Row PublicOp(
        HttpMethod method, string path, int ok, string rule,
        Func<MatrixWorld, Actor, Task<Prepared>> prepare, Func<MatrixWorld, Task<Prepared>>? unknown = null) =>
        new(method.Method, path, Family.Public, rule, PublicRule(method != HttpMethod.Get, ok), prepare, unknown);

    private static Row AdminOp(
        HttpMethod method, string path, int ok, string rule, Func<MatrixWorld, Actor, Prepared> prepare, Func<MatrixWorld, Prepared>? unknown = null) =>
        new(method.Method, path, Family.User, rule, AdminRule(ok),
            (w, actor) => Task.FromResult(prepare(w, actor)),
            unknown is null ? null : w => Task.FromResult(unknown(w)));

    private static string UniqueEmail() => $"matrix-{Guid.NewGuid():N}@example.com";

    // ------------------------------------------------------------------------------------------ the table

    public static readonly IReadOnlyList<Row> Rows =
    [
        // ---- houses
        HouseOp(HttpMethod.Get, "/houses/{houseId}", Access.Viewer, 200, i => $"/houses/{i.House}",
            "any member reads a house"),
        HouseOp(HttpMethod.Put, "/houses/{houseId}", Access.OwnerOnly, 200, i => $"/houses/{i.House}",
            "only the owner edits the house (R5)", body: _ => new { name = "Matrix house" }),
        HouseOp(HttpMethod.Delete, "/houses/{houseId}", Access.OwnerOnly, 204, i => $"/houses/{i.House}",
            "only the owner deletes the house (R5)", dedicated: true),

        // ---- devices
        HouseOp(HttpMethod.Post, "/houses/{houseId}/devices", Access.Editor, 201, i => $"/houses/{i.House}/devices",
            "owner and RW add a device (R5)", body: _ => new { name = "Matrix device", type = "Chaudière" }),
        HouseOp(HttpMethod.Get, "/devices/{deviceId}", Access.Viewer, 200, i => $"/devices/{i.Device}",
            "any member reads a device"),
        HouseOp(HttpMethod.Put, "/devices/{deviceId}", Access.Editor, 200, i => $"/devices/{i.Device}",
            "owner and RW edit a device (R5)", body: _ => new { name = "Matrix device" }),
        HouseOp(HttpMethod.Delete, "/devices/{deviceId}", Access.Editor, 204, i => $"/devices/{i.Device}",
            "owner and RW delete a device (R5)", needs: Needs.Device, dedicated: true),
        HouseOp(HttpMethod.Get, "/devices/{deviceId}/interventions", Access.Viewer, 200, i => $"/devices/{i.Device}/interventions",
            "any member reads the interventions of a device"),
        // Archiving changes what every other row does with the device (writes are refused): each case gets a device of its own.
        HouseOp(HttpMethod.Post, "/devices/{deviceId}/archive", Access.Editor, 200, i => $"/devices/{i.Device}/archive",
            "owner and RW archive a device (same right as editing it)", needs: Needs.Device, dedicated: true),
        HouseOp(HttpMethod.Post, "/devices/{deviceId}/unarchive", Access.Editor, 200, i => $"/devices/{i.Device}/unarchive",
            "owner and RW unarchive a device (same right as editing it)", needs: Needs.Device, dedicated: true),

        // ---- maintenances
        HouseOp(HttpMethod.Post, "/devices/{deviceId}/maintenances", Access.Editor, 201, i => $"/devices/{i.Device}/maintenances",
            "owner and RW add a maintenance (R5)", body: _ => new { name = "Matrix maintenance", intervalMonths = 12 }),
        HouseOp(HttpMethod.Put, "/maintenances/{maintenanceId}", Access.Editor, 200, i => $"/maintenances/{i.Maintenance}",
            "owner and RW edit a maintenance (R5)", body: _ => new { name = "Matrix maintenance" }),
        HouseOp(HttpMethod.Delete, "/maintenances/{maintenanceId}", Access.Editor, 204, i => $"/maintenances/{i.Maintenance}",
            "owner and RW delete a maintenance (R5)", needs: Needs.Maintenance, dedicated: true),

        // ---- interventions
        HouseOp(HttpMethod.Post, "/maintenances/{maintenanceId}/interventions", Access.Logger, 201, i => $"/maintenances/{i.Maintenance}/interventions",
            "owner, RW and a tenant allowed to log record an intervention (R5)",
            body: _ => new { date = TestHelpers.Today, cost = 10m, provider = "Matrix provider", notes = "Matrix" }),
        HouseOp(HttpMethod.Put, "/interventions/{interventionId}", Access.Logger, 200, i => $"/interventions/{i.Intervention}",
            "whoever may log a record may edit one (R5)",
            body: _ => new { cost = 100m, provider = "Matrix provider", notes = "Matrix" }),
        HouseOp(HttpMethod.Delete, "/interventions/{interventionId}", Access.Editor, 204, i => $"/interventions/{i.Intervention}",
            "owner and RW delete an intervention, a tenant does not (R5)", needs: Needs.Intervention, dedicated: true),

        // ---- members
        HouseOp(HttpMethod.Get, "/houses/{houseId}/members", Access.Viewer, 200, i => $"/houses/{i.House}/members",
            "any member lists the members"),
        HouseOp(HttpMethod.Put, "/members/{memberId}/role", Access.OwnerOnly, 200, i => $"/members/{i.Member}/role",
            "only the owner changes a role (R5)", body: _ => new { role = "CollaboratorRO" }, needs: Needs.Member, dedicated: true),
        HouseOp(HttpMethod.Put, "/members/{memberId}/permissions", Access.OwnerOnly, 204, i => $"/members/{i.Member}/permissions",
            "only the owner sets a tenant's rights (R5)", body: _ => new { canViewCosts = true }, needs: Needs.Member, dedicated: true),
        HouseOp(HttpMethod.Delete, "/members/{memberId}", Access.OwnerOnly, 204, i => $"/members/{i.Member}",
            "only the owner removes a member (R5)", needs: Needs.Member, dedicated: true),

        // ---- invitations of a house (the RW collaborator handles tenant invitations only: see the targeted cases)
        HouseOp(HttpMethod.Post, "/houses/{houseId}/invitations", Access.Inviter, 201, i => $"/houses/{i.House}/invitations",
            "owner, and RW for a tenant, invite (R5)", body: _ => new { email = UniqueEmail(), role = "Tenant" }),
        HouseOp(HttpMethod.Get, "/houses/{houseId}/invitations", Access.Inviter, 200, i => $"/houses/{i.House}/invitations",
            "owner, and RW for tenant invitations, list the invitations (R5)"),
        HouseOp(HttpMethod.Delete, "/invitations/{invitationId}", Access.Inviter, 204, i => $"/invitations/{i.Invitation}",
            "owner, and RW for a tenant invitation, cancel (R5)", needs: Needs.Invitation, dedicated: true),
        HouseOp(HttpMethod.Post, "/invitations/{invitationId}/resend", Access.Inviter, 200, i => $"/invitations/{i.Invitation}/resend",
            "owner, and RW for a tenant invitation, re-send (R5)", needs: Needs.Invitation, dedicated: true),

        // ---- by token (accept and decline need a signed-in user holding the invitee e-mail)
        PublicOp(HttpMethod.Get, "/invitations/{token}", 200,
            "the link holder reads the invitation: no credential decides",
            (w, actor) => Task.FromResult(new Prepared(HttpMethod.Get, Url($"/invitations/{w.Shared.Token}"), w.CredentialsOf(actor))),
            unknown: w => Task.FromResult(new Prepared(HttpMethod.Get, Url($"/invitations/{Ids.Unknown().Token}"), Credentials.None))),
        TokenOp("/invitations/{token}/accept", 200, "the invitee (signed in with the invitation e-mail) accepts"),
        TokenOp("/invitations/{token}/decline", 204, "the invitee (signed in with the invitation e-mail) declines"),

        // ---- the signed-in user (JWT or API key)
        SimpleUserOp(HttpMethod.Get, "/houses", UserAuth.JwtOrKey, 200, "lists the houses of the caller"),
        SimpleUserOp(HttpMethod.Post, "/houses", UserAuth.JwtOrKey, 201, "creates a house for the caller", new { name = "Matrix user house" }),
        SimpleUserOp(HttpMethod.Get, "/dashboard", UserAuth.JwtOrKey, 200, "the dashboard of the caller"),
        SimpleUserOp(HttpMethod.Get, "/collaborators", UserAuth.JwtOrKey, 200, "the collaborators of the houses the caller owns"),
        SimpleUserOp(HttpMethod.Post, "/auth/logout", UserAuth.JwtOrKey, 200, "ends the session of the caller"),
        SimpleUserOp(HttpMethod.Post, "/maintenances/preview", UserAuth.JwtOrKey, 200, "pure computation for any signed-in caller",
            new { items = new[] { new { intervalMonths = 12 } } }),
        SimpleUserOp(HttpMethod.Put, "/users/settings", UserAuth.JwtOrKey, 200, "the caller's own settings", new { theme = "light", language = "fr" }),

        // ---- the signed-in user, JWT only (an API key is not recognized by the Bearer scheme: 401)
        SimpleUserOp(HttpMethod.Post, "/users/api-keys", UserAuth.JwtOnly, 201, "key management is reserved to the JWT",
            new { name = "Matrix key", scope = "ReadOnly" }),
        SimpleUserOp(HttpMethod.Get, "/users/api-keys", UserAuth.JwtOnly, 200, "key management is reserved to the JWT"),
        UserOp(HttpMethod.Delete, "/users/api-keys/{id}", UserAuth.JwtOnly, 204, "key management is reserved to the JWT",
            async (w, actor) =>
            {
                var id = actor == NonMember ? (await w.CreateApiKeyWithIdAsync(w.NonMember.Jwt, "ReadOnly")).Id : Guid.NewGuid();
                return new Prepared(HttpMethod.Delete, Url($"/users/api-keys/{id}"), w.CredentialsOf(actor));
            },
            unknown: w => Task.FromResult(new Prepared(HttpMethod.Delete, Url($"/users/api-keys/{Guid.NewGuid()}"), w.CredentialsOf(NonMember)))),
        SimpleUserOp(HttpMethod.Post, "/oauth/session", UserAuth.JwtOnly, 204, "granting a third party access is a personal act: JWT only"),
        UserOp(HttpMethod.Get, "/oauth/clients", UserAuth.JwtOnly, 200, "the consent screen is the signed-in user's: JWT only",
            (w, actor) => Task.FromResult(new Prepared(HttpMethod.Get,
                Url($"/oauth/clients?clientId={Uri.EscapeDataString(w.OAuthClientId)}"), w.CredentialsOf(actor)))),
        SimpleUserOp(HttpMethod.Get, "/oauth/authorizations", UserAuth.JwtOnly, 200, "the user's connected applications: JWT only"),
        UserOp(HttpMethod.Post, "/oauth/authorizations", UserAuth.JwtOnly, 201, "granting a third party access is a personal act: JWT only",
            (w, actor) => Task.FromResult(new Prepared(HttpMethod.Post, Url("/oauth/authorizations"), w.CredentialsOf(actor),
                new { clientId = w.OAuthClientId, scopes = new[] { "houses:read" }, redirectUri = w.OAuthRedirectUri }))),
        UserOp(HttpMethod.Delete, "/oauth/authorizations/{id}", UserAuth.JwtOnly, 204, "revoking a consent is a personal act: JWT only",
            async (w, actor) =>
            {
                var id = actor == NonMember ? await w.GrantOAuthAuthorizationAsync(w.NonMember.Jwt) : Guid.NewGuid().ToString();
                return new Prepared(HttpMethod.Delete, Url($"/oauth/authorizations/{id}"), w.CredentialsOf(actor));
            },
            unknown: w => Task.FromResult(new Prepared(HttpMethod.Delete, Url($"/oauth/authorizations/{Guid.NewGuid()}"), w.CredentialsOf(NonMember)))),
        SimpleUserOp(HttpMethod.Get, "/users/me", UserAuth.JwtOnly, 200, "RGPD: the profile travels in the JWT only"),
        UserOp(HttpMethod.Put, "/users/me", UserAuth.JwtOnly, 200, "RGPD: the profile travels in the JWT only",
            (w, actor) => Task.FromResult(new Prepared(HttpMethod.Put, Url("/users/me"), w.CredentialsOf(actor),
                new { firstName = w.NonMember.FirstName, lastName = w.NonMember.LastName, email = w.NonMember.Email }))),
        UserOp(HttpMethod.Delete, "/users/me", UserAuth.JwtOnly, 204, "RGPD: erasure travels in the JWT only (runs on a user of its own)",
            async (w, actor) =>
            {
                var user = await w.NewUserAsync();
                return new Prepared(HttpMethod.Delete, Url("/users/me"), await w.CredentialsOfAsync(user, actor),
                    new { password = MatrixWorld.Password });
            }),
        UserOp(HttpMethod.Get, "/users/me/export", UserAuth.JwtOnly, 200, "RGPD: the export travels in the JWT only (runs on a user of its own: one export per hour)",
            async (w, actor) =>
            {
                var user = await w.NewUserAsync();
                return new Prepared(HttpMethod.Get, Url("/users/me/export"), await w.CredentialsOfAsync(user, actor));
            }),
        SimpleUserOp(HttpMethod.Post, "/users/me/consent", UserAuth.JwtOnly, 200, "accepting the terms is a personal act: JWT only",
            new { accepted = true, policyVersion = GdprPolicy.CurrentPolicyVersion }),

        // ---- platform administration (JWT with the admin role; a key never carries it)
        AdminOp(HttpMethod.Get, "/admin/stats", 200, "administrators only",
            (w, actor) => new Prepared(HttpMethod.Get, Url("/admin/stats"), w.CredentialsOf(actor))),
        AdminOp(HttpMethod.Get, "/admin/users", 200, "administrators only",
            (w, actor) => new Prepared(HttpMethod.Get, Url("/admin/users"), w.CredentialsOf(actor))),
        AdminOp(HttpMethod.Put, "/admin/users/{id}/admin", 200, "administrators only",
            (w, actor) => new Prepared(HttpMethod.Put, Url($"/admin/users/{w.NonMember.Id}/admin"), w.CredentialsOf(actor), new { isAdmin = false }),
            unknown: w => new Prepared(HttpMethod.Put, Url($"/admin/users/{Guid.NewGuid()}/admin"), w.CredentialsOf(PlatformAdmin), new { isAdmin = false })),

        // ---- public (the credential, when there is one, does not decide)
        PublicOp(HttpMethod.Post, "/auth/register", 200, "anyone registers; a ReadOnly key is still refused on a write",
            (w, actor) => Task.FromResult(new Prepared(HttpMethod.Post, Url("/auth/register"), w.CredentialsOf(actor),
                new { firstName = "Matrix", lastName = "Register", email = UniqueEmail(), password = MatrixWorld.Password, consentAccepted = true }))),
        PublicOp(HttpMethod.Post, "/auth/login", 200, "anyone with valid credentials logs in; a ReadOnly key is still refused on a write",
            (w, actor) => Task.FromResult(new Prepared(HttpMethod.Post, Url("/auth/login"), w.CredentialsOf(actor),
                new { email = w.Owner.Email, password = MatrixWorld.Password, rememberMe = false }))),
        PublicOp(HttpMethod.Post, "/auth/refresh", 200, "the refresh cookie is the credential; a ReadOnly key is still refused on a write",
            async (w, actor) => new Prepared(HttpMethod.Post, Url("/auth/refresh"), w.CredentialsOf(actor), Cookie: await w.NewRefreshCookieAsync()))
    ];

    /// <summary>Accept / decline an invitation: a signed-in user, the invitation addressed to their e-mail.</summary>
    private static Row TokenOp(string path, int ok, string rule)
    {
        var action = path.EndsWith("/accept", StringComparison.Ordinal) ? "accept" : "decline";
        return new Row(HttpMethod.Post.Method, path, Family.Public, rule, UserRule(UserAuth.JwtOrKey, write: true, ok),
            Prepare: async (w, actor) =>
            {
                // The invitation is for the e-mail of whoever signs in as the actor; the others never reach it.
                var token = actor is NonMember or ApiKeyReadWrite ? await w.InvitationTokenForAsync(actor) : Ids.Unknown().Token;
                return new Prepared(HttpMethod.Post, Url($"/invitations/{token}/{action}"), w.CredentialsOf(actor));
            },
            PrepareUnknownId: w => Task.FromResult(new Prepared(HttpMethod.Post,
                Url($"/invitations/{Ids.Unknown().Token}/{action}"), w.CredentialsOf(NonMember))));
    }
}
