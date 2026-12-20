using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.IntegrationTests.OAuth;

namespace HouseFlow.IntegrationTests.Authorization;

/// <summary>A user created for the matrix: its JWT is the one issued at registration (or login), renewed before it expires.</summary>
public sealed class Account(Guid id, string email, string firstName, string lastName, string jwt)
{
    public Guid Id { get; } = id;
    public string Email { get; } = email;
    public string FirstName { get; } = firstName;
    public string LastName { get; } = lastName;
    public string Jwt { get; set; } = jwt;
}

/// <summary>
/// The data set shared by every case of the matrix (#529), created once through the real API: one house
/// with a member of each role, a device, a maintenance, an intervention and a pending invitation, plus the
/// users and the API keys of the nine actors. Cases that destroy or change it never touch it: they build
/// their own resources on the fly (<see cref="FreshHouseAsync"/>, <see cref="NewUserAsync"/>), so the result
/// of a case does not depend on the order the cases run in.
/// </summary>
public sealed class MatrixWorld
{
    public const string Password = "Password123!";
    public const string Api = "/api/v1";

    /// <summary>Must match an entry of Admin:BootstrapEmails in src/HouseFlow.API/appsettings.json (as <c>AdminTests</c>).</summary>
    private const string BootstrapAdminEmail = "julienrousselle@outlook.be";

    private static readonly object CacheLock = new();
    private static (IntegrationTestFixture Fixture, Task<MatrixWorld> World)? _cache;

    public static async Task<MatrixWorld> GetAsync(IntegrationTestFixture fixture)
    {
        Task<MatrixWorld> world;
        lock (CacheLock)
        {
            if (_cache is { } cache && ReferenceEquals(cache.Fixture, fixture)) world = cache.World;
            else
            {
                world = new MatrixWorld(fixture).InitializeAsync();
                _cache = (fixture, world);
            }
        }

        var ready = await world;
        await ready.RenewTokensIfNeededAsync();
        return ready;
    }

    /// <summary>Access tokens live 15 minutes; the world outlives them when other test classes run in between.</summary>
    private static readonly TimeSpan TokenAge = TimeSpan.FromMinutes(8);
    private readonly SemaphoreSlim _renewGate = new(1, 1);
    private DateTime _tokensIssuedAt = DateTime.UtcNow;

    private async Task RenewTokensIfNeededAsync()
    {
        if (DateTime.UtcNow - _tokensIssuedAt < TokenAge) return;
        await _renewGate.WaitAsync();
        try
        {
            if (DateTime.UtcNow - _tokensIssuedAt < TokenAge) return;
            foreach (var account in new[] { Owner, CollaboratorRO, CollaboratorRW, Tenant, NonMember, PlatformAdmin, TargetTenant, OtherOwner })
            {
                var auth = await SendOkAsync(HttpMethod.Post, "/auth/login", null,
                    new { email = account.Email, password = Password, rememberMe = false }, HttpStatusCode.OK);
                account.Jwt = auth.GetProperty("accessToken").GetString()!;
            }
            _tokensIssuedAt = DateTime.UtcNow;
        }
        finally
        {
            _renewGate.Release();
        }
    }

    private readonly IntegrationTestFixture _fixture;
    private readonly HttpClient _http;

    public Account Owner { get; private set; } = null!;
    public Account CollaboratorRO { get; private set; } = null!;
    public Account CollaboratorRW { get; private set; } = null!;
    public Account Tenant { get; private set; } = null!;
    public Account NonMember { get; private set; } = null!;
    public Account PlatformAdmin { get; private set; } = null!;
    /// <summary>The tenant the member operations (role, permissions, removal) act on.</summary>
    public Account TargetTenant { get; private set; } = null!;
    /// <summary>Owns the houses the invitations of the « by token » operations come from.</summary>
    public Account OtherOwner { get; private set; } = null!;

    public string OwnerKeyReadOnly { get; private set; } = null!;
    public string OwnerKeyReadWrite { get; private set; } = null!;

    /// <summary>The shared house and what it holds (the member and the invitation are the target tenant's and a pending tenant invitation).</summary>
    public Ids Shared { get; private set; } = null!;

    public string OAuthClientId { get; private set; } = null!;
    public string OAuthRedirectUri => OAuthTestClient.RedirectUri;

    private MatrixWorld(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
        _http = fixture.CreateApiClient();
    }

    private async Task<MatrixWorld> InitializeAsync()
    {
        Owner = await RegisterAsync("Owner");
        CollaboratorRO = await RegisterAsync("RO");
        CollaboratorRW = await RegisterAsync("RW");
        Tenant = await RegisterAsync("Tenant");
        NonMember = await RegisterAsync("NonMember");
        TargetTenant = await RegisterAsync("Target");
        OtherOwner = await RegisterAsync("OtherOwner");
        PlatformAdmin = await GetBootstrapAdminAsync();

        OwnerKeyReadOnly = await CreateApiKeyAsync(Owner.Jwt, "ReadOnly");
        OwnerKeyReadWrite = await CreateApiKeyAsync(Owner.Jwt, "ReadWrite");

        var house = await CreateHouseAsync(Owner);
        var (device, maintenance, intervention) = await CreateDeviceTreeAsync(Owner, house);
        await JoinAsync(house, Owner, CollaboratorRO, "CollaboratorRO");
        await JoinAsync(house, Owner, CollaboratorRW, "CollaboratorRW");
        await JoinAsync(house, Owner, Tenant, "Tenant");
        var member = await JoinAsync(house, Owner, TargetTenant, "Tenant");
        var (invitationId, token) = await CreateTenantInvitationAsync(house);
        Shared = new Ids(house, device, maintenance, intervention, member, invitationId, token);

        OAuthClientId = await new OAuthTestClient(_fixture).RegisterClientAsync("Matrix client");
        _tokensIssuedAt = DateTime.UtcNow;
        return this;
    }

    // ---------------------------------------------------------------- actors

    /// <summary>What the actor sends: the identity (and keys) of the shared data set.</summary>
    public Credentials CredentialsOf(Actor actor) => actor switch
    {
        Actor.Owner => new(Jwt: Owner.Jwt),
        Actor.CollaboratorRO => new(Jwt: CollaboratorRO.Jwt),
        Actor.CollaboratorRW => new(Jwt: CollaboratorRW.Jwt),
        Actor.Tenant => new(Jwt: Tenant.Jwt),
        Actor.NonMember => new(Jwt: NonMember.Jwt),
        Actor.PlatformAdmin => new(Jwt: PlatformAdmin.Jwt),
        Actor.ApiKeyReadOnly => new(ApiKey: OwnerKeyReadOnly),
        Actor.ApiKeyReadWrite => new(ApiKey: OwnerKeyReadWrite),
        _ => Credentials.None
    };

    /// <summary>The shared account behind a house role (the one a fresh house makes a member).</summary>
    private Account? MemberAccount(Actor actor) => actor switch
    {
        Actor.CollaboratorRO => CollaboratorRO,
        Actor.CollaboratorRW => CollaboratorRW,
        Actor.Tenant => Tenant,
        _ => null
    };

    private static string RoleName(Actor actor) => actor switch
    {
        Actor.CollaboratorRO => "CollaboratorRO",
        Actor.CollaboratorRW => "CollaboratorRW",
        _ => "Tenant"
    };

    // ---------------------------------------------------------------- sending

    public async Task<HttpResponseMessage> SendAsync(Prepared prepared)
    {
        var request = new HttpRequestMessage(prepared.Method, prepared.Url);
        if (prepared.Credentials.Jwt is { } jwt) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        if (prepared.Credentials.ApiKey is { } key) request.Headers.Add("X-API-Key", key);
        if (prepared.Cookie is { } cookie) request.Headers.Add("Cookie", cookie);
        if (prepared.Body is { } body) request.Content = JsonContent.Create(body, body.GetType());
        return await _http.SendAsync(request);
    }

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? jwt, object? body = null) =>
        SendAsync(new Prepared(method, Api + path, new Credentials(Jwt: jwt), body));

    /// <summary>Sends as <paramref name="jwt"/>, requires <paramref name="expected"/>, returns the JSON body (or a null element when empty).</summary>
    private async Task<JsonElement> SendOkAsync(HttpMethod method, string path, string? jwt, object? body, HttpStatusCode expected)
    {
        using var response = await SendAsync(method, path, jwt, body);
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, $"setting up the matrix: {method} {path} -> {text}");
        if (string.IsNullOrWhiteSpace(text)) return default;
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }

    private static Guid IdOf(JsonElement element) => Guid.Parse(element.GetProperty("id").GetString()!);

    // ---------------------------------------------------------------- accounts

    private async Task<Account> RegisterAsync(string label, string? email = null)
    {
        email ??= $"matrix-{label.ToLowerInvariant()}-{Guid.NewGuid():N}@example.com";
        var body = new { firstName = label, lastName = "Matrix", email, password = Password, consentAccepted = true };
        var auth = await SendOkAsync(HttpMethod.Post, "/auth/register", null, body, HttpStatusCode.OK);
        return AccountOf(auth, label, "Matrix", email);
    }

    private static Account AccountOf(JsonElement auth, string firstName, string lastName, string email) =>
        new(Guid.Parse(auth.GetProperty("user").GetProperty("id").GetString()!), email, firstName, lastName,
            auth.GetProperty("accessToken").GetString()!);

    private async Task<Account> GetBootstrapAdminAsync()
    {
        var register = new { firstName = "Bootstrap", lastName = "Admin", email = BootstrapAdminEmail, password = Password, consentAccepted = true };
        using var created = await SendAsync(HttpMethod.Post, "/auth/register", null, register);
        var response = created.StatusCode == HttpStatusCode.Conflict
            ? await SendAsync(HttpMethod.Post, "/auth/login", null, new { email = BootstrapAdminEmail, password = Password, rememberMe = false })
            : created;
        using (response)
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK, "the bootstrap administrator must be able to register or log in");
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            doc.RootElement.GetProperty("user").GetProperty("isAdmin").GetBoolean().Should().BeTrue("the bootstrap e-mail is flagged administrator");
            return AccountOf(doc.RootElement, "Bootstrap", "Admin", BootstrapAdminEmail);
        }
    }

    /// <summary>A brand new user (for the cases the operation would destroy or use up: account deletion, the hourly export).</summary>
    public Task<Account> NewUserAsync() => RegisterAsync("Fresh");

    /// <summary>A key of <paramref name="jwt"/>'s user: its id and the secret to send.</summary>
    public async Task<(Guid Id, string Key)> CreateApiKeyWithIdAsync(string jwt, string scope)
    {
        var created = await SendOkAsync(HttpMethod.Post, "/users/api-keys", jwt, new { name = $"matrix {scope}", scope }, HttpStatusCode.Created);
        return (IdOf(created), created.GetProperty("key").GetString()!);
    }

    private async Task<string> CreateApiKeyAsync(string jwt, string scope) => (await CreateApiKeyWithIdAsync(jwt, scope)).Key;

    /// <summary>
    /// What <paramref name="actor"/> sends when the operation is about the signed-in user and must run on a
    /// user of its own: the fresh account's JWT (<see cref="Actor.NonMember"/>) or one of its keys.
    /// </summary>
    public async Task<Credentials> CredentialsOfAsync(Account user, Actor actor) => actor switch
    {
        Actor.NonMember => new(Jwt: user.Jwt),
        Actor.ApiKeyReadOnly => new(ApiKey: await CreateApiKeyAsync(user.Jwt, "ReadOnly")),
        Actor.ApiKeyReadWrite => new(ApiKey: await CreateApiKeyAsync(user.Jwt, "ReadWrite")),
        _ => Credentials.None
    };

    /// <summary>Logs the shared owner in and returns the refresh cookie the API sets (a refresh token is single use).</summary>
    public async Task<string> NewRefreshCookieAsync()
    {
        using var response = await SendAsync(HttpMethod.Post, "/auth/login", null,
            new { email = Owner.Email, password = Password, rememberMe = false });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var setCookie = response.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith("refreshToken=", StringComparison.Ordinal));
        return setCookie.Split(';')[0];
    }

    public async Task<string> GrantOAuthAuthorizationAsync(string jwt)
    {
        var granted = await SendOkAsync(HttpMethod.Post, "/oauth/authorizations", jwt,
            new { clientId = OAuthClientId, scopes = new[] { "houses:read" }, redirectUri = OAuthRedirectUri }, HttpStatusCode.Created);
        return granted.GetProperty("id").GetString()!;
    }

    // ---------------------------------------------------------------- houses

    private async Task<Guid> CreateHouseAsync(Account owner) =>
        IdOf(await SendOkAsync(HttpMethod.Post, "/houses", owner.Jwt, new { name = "Matrix house" }, HttpStatusCode.Created));

    private async Task<(Guid Device, Guid Maintenance, Guid Intervention)> CreateDeviceTreeAsync(Account owner, Guid house, Needs needs = Needs.Intervention)
    {
        var device = IdOf(await SendOkAsync(HttpMethod.Post, $"/houses/{house}/devices", owner.Jwt,
            new { name = "Matrix device", type = "Chaudière" }, HttpStatusCode.Created));
        var maintenance = Guid.Empty;
        var intervention = Guid.Empty;
        if (needs.HasFlag(Needs.Maintenance) || needs.HasFlag(Needs.Intervention))
            maintenance = IdOf(await SendOkAsync(HttpMethod.Post, $"/devices/{device}/maintenances", owner.Jwt,
                new { name = "Matrix maintenance", intervalMonths = 12 }, HttpStatusCode.Created));
        if (needs.HasFlag(Needs.Intervention))
            intervention = IdOf(await SendOkAsync(HttpMethod.Post, $"/maintenances/{maintenance}/interventions", owner.Jwt,
                new { date = TestHelpers.Today, cost = 100m, provider = "Matrix provider", notes = "Matrix" }, HttpStatusCode.Created));
        return (device, maintenance, intervention);
    }

    /// <summary>Invites <paramref name="user"/> (by its account e-mail) with <paramref name="role"/> and has it accept; returns its member id.</summary>
    public async Task<Guid> JoinAsync(Guid house, Account inviter, Account user, string role)
    {
        var invitation = await SendOkAsync(HttpMethod.Post, $"/houses/{house}/invitations", inviter.Jwt,
            new { email = user.Email, role }, HttpStatusCode.Created);
        await SendOkAsync(HttpMethod.Post, $"/invitations/{invitation.GetProperty("token").GetString()}/accept", user.Jwt, null, HttpStatusCode.OK);

        var members = await SendOkAsync(HttpMethod.Get, $"/houses/{house}/members", inviter.Jwt, null, HttpStatusCode.OK);
        return members.EnumerateArray()
            .Single(m => m.GetProperty("userId").GetString() == user.Id.ToString())
            .GetProperty("id").GetGuid();
    }

    private async Task<(Guid Id, string Token)> CreateTenantInvitationAsync(Guid house)
    {
        var invitation = await SendOkAsync(HttpMethod.Post, $"/houses/{house}/invitations", Owner.Jwt,
            new { email = TestHelpers.NewInviteeEmail(), role = "Tenant" }, HttpStatusCode.Created);
        return (IdOf(invitation), invitation.GetProperty("token").GetString()!);
    }

    /// <summary>
    /// A house of its own for one case, owned by the shared owner: holds what <paramref name="needs"/> asks for,
    /// and the actor as a member when it is a house role. For the cases that destroy or change what they run on.
    /// </summary>
    public async Task<Ids> FreshHouseAsync(Actor actor, Needs needs)
    {
        var house = await CreateHouseAsync(Owner);
        if (needs.HasFlag(Needs.Intervention)) needs |= Needs.Maintenance;
        if (needs.HasFlag(Needs.Maintenance)) needs |= Needs.Device;

        var (device, maintenance, intervention) = needs.HasFlag(Needs.Device)
            ? await CreateDeviceTreeAsync(Owner, house, needs)
            : (Guid.Empty, Guid.Empty, Guid.Empty);
        var member = needs.HasFlag(Needs.Member) ? await JoinAsync(house, Owner, TargetTenant, "Tenant") : Guid.Empty;
        var (invitationId, token) = needs.HasFlag(Needs.Invitation) ? await CreateTenantInvitationAsync(house) : (Guid.Empty, "");

        if (MemberAccount(actor) is { } account) await JoinAsync(house, Owner, account, RoleName(actor));
        return new Ids(house, device, maintenance, intervention, member, invitationId, token);
    }

    /// <summary>
    /// A pending invitation (tenant) from the other owner to the e-mail of whoever <paramref name="actor"/> signs in as,
    /// for the operations that act on an invitation by its token (accept, decline).
    /// </summary>
    public async Task<string> InvitationTokenForAsync(Actor actor)
    {
        var invitee = actor == Actor.NonMember ? NonMember.Email : Owner.Email;
        var house = await CreateHouseAsync(OtherOwner);
        var invitation = await SendOkAsync(HttpMethod.Post, $"/houses/{house}/invitations", OtherOwner.Jwt,
            new { email = invitee, role = "Tenant" }, HttpStatusCode.Created);
        return invitation.GetProperty("token").GetString()!;
    }

    /// <summary>Sets what a tenant of <paramref name="house"/> may do (owner's act).</summary>
    public async Task SetTenantPermissionsAsync(Guid house, Account tenant, bool? canLogInterventions, bool? canViewCosts)
    {
        var members = await SendOkAsync(HttpMethod.Get, $"/houses/{house}/members", Owner.Jwt, null, HttpStatusCode.OK);
        var memberId = members.EnumerateArray().Single(m => m.GetProperty("userId").GetString() == tenant.Id.ToString()).GetProperty("id").GetGuid();
        await SendOkAsync(HttpMethod.Put, $"/members/{memberId}/permissions", Owner.Jwt, new { canLogInterventions, canViewCosts }, HttpStatusCode.NoContent);
    }
}
