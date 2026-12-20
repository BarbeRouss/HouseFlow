using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.IntegrationTests.OAuth;

namespace HouseFlow.IntegrationTests.Authorization;

/// <summary>
/// What the MCP matrix (#530) runs on: the data set of the REST matrix (<see cref="MatrixWorld"/>: one house with a member
/// of each role, a device, a maintenance, an intervention, the API keys of the owner) plus the real OAuth access tokens of
/// its users, obtained once through the real authorization flow (registration, consent, PKCE, code exchange): no simulated
/// handler. Cases that write get a house of their own (<see cref="IdsForAsync"/>), so the result of a case never depends on
/// the order they run in.
/// </summary>
public sealed class McpWorld
{
    private static readonly object CacheLock = new();
    private static (IntegrationTestFixture Fixture, Task<McpWorld> World)? _cache;

    public static async Task<McpWorld> GetAsync(IntegrationTestFixture fixture)
    {
        // First: it renews the REST JWT of the users, which the consent of a new token needs.
        var matrix = await MatrixWorld.GetAsync(fixture);
        Task<McpWorld> world;
        lock (CacheLock)
        {
            if (_cache is { } cache && ReferenceEquals(cache.Fixture, fixture)) world = cache.World;
            else
            {
                world = new McpWorld(fixture, matrix).InitializeAsync();
                _cache = (fixture, world);
            }
        }

        var ready = await world;
        await ready.RenewTokensIfNeededAsync();
        return ready;
    }

    /// <summary>Access tokens live 15 minutes (<c>OAuth:AccessTokenLifetimeMinutes</c>).</summary>
    private static readonly TimeSpan TokenAge = TimeSpan.FromMinutes(7);

    private readonly IntegrationTestFixture _fixture;
    private readonly HttpClient _http;
    private readonly SemaphoreSlim _tokenGate = new(1, 1);
    private readonly Dictionary<McpActor, string> _tokens = [];
    private DateTime _tokensIssuedAt;
    private Task<Ids>? _foreign;

    public MatrixWorld World { get; }

    private McpWorld(IntegrationTestFixture fixture, MatrixWorld world)
    {
        _fixture = fixture;
        _http = fixture.CreateApiClient();
        World = world;
    }

    private async Task<McpWorld> InitializeAsync()
    {
        await IssueTokensAsync();
        return this;
    }

    private async Task RenewTokensIfNeededAsync()
    {
        if (DateTime.UtcNow - _tokensIssuedAt < TokenAge) return;
        await _tokenGate.WaitAsync();
        try
        {
            if (DateTime.UtcNow - _tokensIssuedAt < TokenAge) return;
            await IssueTokensAsync();
        }
        finally
        {
            _tokenGate.Release();
        }
    }

    // ---------------------------------------------------------------- tokens

    private async Task IssueTokensAsync()
    {
        var oauth = new OAuthTestClient(_fixture);

        async Task<string> TokenAsync(Account account, string label, string scope)
        {
            var clientId = await oauth.RegisterClientAsync($"Matrix MCP {label}");
            var tokens = await oauth.ConnectAsync(new TestUser(account.Id, account.Jwt), clientId, scope);
            return tokens.AccessToken;
        }

        _tokens[McpActor.Owner] = await TokenAsync(World.Owner, "owner", OAuthTestClient.BothScopes);
        _tokens[McpActor.CollaboratorRO] = await TokenAsync(World.CollaboratorRO, "ro", OAuthTestClient.BothScopes);
        _tokens[McpActor.CollaboratorRW] = await TokenAsync(World.CollaboratorRW, "rw", OAuthTestClient.BothScopes);
        _tokens[McpActor.Tenant] = await TokenAsync(World.Tenant, "tenant", OAuthTestClient.BothScopes);
        _tokens[McpActor.NonMember] = await TokenAsync(World.NonMember, "nonmember", OAuthTestClient.BothScopes);
        _tokens[McpActor.OwnerReadScopeOnly] = await TokenAsync(World.Owner, "owner-read", "houses:read");
        _tokens[McpActor.OwnerWithoutReadScope] = await TokenAsync(World.Owner, "owner-write-only", "houses:write");
        _tokensIssuedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// The ways an actor presents its credential: one, except for an API key, which is sent both as
    /// <c>X-API-Key</c> and as <c>Authorization: Bearer hf_...</c> (the two forms the REST API accepts).
    /// </summary>
    public static IReadOnlyList<string> FormsOf(McpActor actor) =>
        actor is McpActor.ApiKeyReadOnly or McpActor.ApiKeyReadWrite ? ["X-API-Key", "Bearer"] : ["default"];

    private Action<HttpRequestMessage> Credential(McpActor actor, string form) => request =>
    {
        void Bearer(string token) => request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        switch (actor)
        {
            case McpActor.Anonymous:
                break;
            case McpActor.RestJwt:
                Bearer(World.Owner.Jwt);
                break;
            case McpActor.ApiKeyReadOnly:
            case McpActor.ApiKeyReadWrite:
                var key = actor == McpActor.ApiKeyReadOnly ? World.OwnerKeyReadOnly : World.OwnerKeyReadWrite;
                if (form == "Bearer") Bearer(key);
                else request.Headers.Add("X-API-Key", key);
                break;
            default:
                Bearer(_tokens[actor]);
                break;
        }
    };

    // ---------------------------------------------------------------- calls

    public Task<McpReply> CallAsync(McpEndpoint endpoint, string tool, object arguments, McpActor actor, string form = "default") =>
        CallWithAsync(endpoint, tool, arguments, Credential(actor, form));

    public Task<McpReply> CallWithAsync(McpEndpoint endpoint, string tool, object arguments, Action<HttpRequestMessage> credential) =>
        SendAsync(endpoint, new
        {
            jsonrpc = "2.0", id = 1, method = "tools/call",
            @params = new { name = tool, arguments }
        }, credential);

    public Task<McpReply> ListToolsAsync(McpEndpoint endpoint, McpActor actor) =>
        SendAsync(endpoint, new { jsonrpc = "2.0", id = 1, method = "tools/list" }, Credential(actor, "default"));

    private async Task<McpReply> SendAsync(McpEndpoint endpoint, object body, Action<HttpRequestMessage> credential)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, endpoint.PathOf())
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        credential(request);

        using var response = await _http.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        var challenge = response.Headers.WwwAuthenticate.ToString();
        if ((int)response.StatusCode != 200) return new McpReply((int)response.StatusCode, challenge, text, null);

        // The answer is plain JSON or a server-sent event.
        var data = text.Split('\n').FirstOrDefault(l => l.StartsWith("data:", StringComparison.Ordinal))?[5..] ?? text;
        using var json = JsonDocument.Parse(data);
        return new McpReply(200, challenge, text, json.RootElement.TryGetProperty("result", out var result) ? result.Clone() : null);
    }

    // ---------------------------------------------------------------- resources

    /// <summary>The house the actor is a member of (when it is a house role) and what the case needs: shared for a read, of its own for a write.</summary>
    public async Task<Ids> IdsForAsync(McpRow row, McpActor actor)
    {
        if (!row.Write) return World.Shared;
        var member = actor switch
        {
            McpActor.CollaboratorRO => Actor.CollaboratorRO,
            McpActor.CollaboratorRW => Actor.CollaboratorRW,
            McpActor.Tenant => Actor.Tenant,
            _ => Actor.Anonymous
        };
        return await World.FreshHouseAsync(member, row.Needs);
    }

    /// <summary>The state a write tool changes, as the owner reads it through the REST API.</summary>
    public async Task<string> SnapshotAsync(string path, string jwt)
    {
        using var response = await World.SendAsync(HttpMethod.Get, path, jwt);
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK, $"reading {path} to compare the state: {text}");
        return text;
    }

    /// <summary>A house, a device, a maintenance and an intervention that belong to another owner than the shared one.</summary>
    public Task<Ids> ForeignIdsAsync() => _foreign ??= CreateForeignAsync();

    public string ForeignJwt => World.OtherOwner.Jwt;

    private async Task<Ids> CreateForeignAsync()
    {
        var jwt = World.OtherOwner.Jwt;
        async Task<Guid> CreateAsync(string path, object body)
        {
            using var response = await World.SendAsync(HttpMethod.Post, path, jwt, body);
            var text = await response.Content.ReadAsStringAsync();
            response.StatusCode.Should().Be(System.Net.HttpStatusCode.Created, $"setting up the foreign house: POST {path} -> {text}");
            using var doc = JsonDocument.Parse(text);
            return Guid.Parse(doc.RootElement.GetProperty("id").GetString()!);
        }

        var house = await CreateAsync("/houses", new { name = "Foreign matrix house" });
        var device = await CreateAsync($"/houses/{house}/devices", new { name = "Foreign matrix device", type = "Chaudière" });
        var maintenance = await CreateAsync($"/devices/{device}/maintenances", new { name = "Foreign matrix maintenance", intervalMonths = 12 });
        var intervention = await CreateAsync($"/maintenances/{maintenance}/interventions",
            new { date = TestHelpers.Today, cost = 100m, provider = "Foreign provider", notes = "Foreign" });
        return new Ids(house, device, maintenance, intervention, Guid.Empty, Guid.Empty, "");
    }
}
