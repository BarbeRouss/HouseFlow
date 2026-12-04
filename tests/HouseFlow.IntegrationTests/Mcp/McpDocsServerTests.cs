using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.Application.DTOs;
using HouseFlow.ApiDocs;
using HouseFlow.IntegrationTests.OAuth;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Mcp;

/// <summary>
/// The MCP documentation server (#396): Streamable HTTP on /mcp-docs, anonymous and read-only, serving the content of the
/// public API documentation. The data server (/mcp) keeps its OAuth protection and its own tools.
/// </summary>
[Collection("Integration")]
public class McpDocsServerTests
{
    private readonly IntegrationTestFixture _fixture;
    private readonly OAuthTestClient _oauth;

    public McpDocsServerTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
        _oauth = new OAuthTestClient(fixture);
    }

    private static readonly string[] DocsTools = ["list_operations", "get_operation", "search_documentation", "get_authentication_guide"];

    private Task<HttpResponseMessage> PostAsync(string path, object body, Action<HttpRequestMessage>? configure = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        configure?.Invoke(request);
        return _oauth.Http.SendAsync(request);
    }

    private static object ToolCall(string name, object? arguments = null) => new
    {
        jsonrpc = "2.0", id = 1, method = "tools/call",
        @params = new { name, arguments = arguments ?? new { } }
    };

    private static readonly object ToolsList = new { jsonrpc = "2.0", id = 1, method = "tools/list" };

    private static async Task<JsonElement> ResultAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);
        var data = text.Split('\n').FirstOrDefault(l => l.StartsWith("data:", StringComparison.Ordinal))?[5..] ?? text;
        using var json = JsonDocument.Parse(data);
        return json.RootElement.GetProperty("result").Clone();
    }

    private static JsonElement Content(JsonElement result)
    {
        (result.TryGetProperty("isError", out var isError) && isError.GetBoolean()).Should().BeFalse(result.ToString());
        return JsonDocument.Parse(result.GetProperty("content")[0].GetProperty("text").GetString()!).RootElement.Clone();
    }

    private async Task<JsonElement> CallAsync(string tool, object? arguments = null) =>
        await ResultAsync(await PostAsync("/mcp-docs", ToolCall(tool, arguments)));

    /// <summary>The operations of the published contract: the ones that accept an API key, as the documentation page lists them.</summary>
    private static List<(string Id, string Method, string Path)> ContractOperations()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "specs", "openapi.yaml"))) dir = dir.Parent;
        dir.Should().NotBeNull();
        var spec = ApiDocsGenerator.Load(File.ReadAllText(Path.Combine(dir!.FullName, "specs", "openapi.yaml")));
        return ApiDocsGenerator.Select(spec)
            .Select(o => (o.Operation["operationId"]!.GetValue<string>(), o.Method.ToUpperInvariant(), o.Path)).ToList();
    }

    private async Task<List<JsonElement>> AllListedOperationsAsync()
    {
        var all = new List<JsonElement>();
        for (int? page = 1; page is not null;)
        {
            var list = Content(await CallAsync("list_operations", new { page, pageSize = 50 }));
            all.AddRange(list.GetProperty("items").EnumerateArray());
            page = list.GetProperty("nextPage").ValueKind == JsonValueKind.Null ? null : list.GetProperty("nextPage").GetInt32();
        }
        return all;
    }

    // ---------------------------------------------------------------- anonymous access, identity, tools

    [Fact]
    public async Task Anonymous_ListsExactlyTheDocumentationTools_ReadOnly_WithEnglishDescriptions()
    {
        var result = await ResultAsync(await PostAsync("/mcp-docs", ToolsList));

        var tools = result.GetProperty("tools").EnumerateArray().ToList();
        tools.Select(t => t.GetProperty("name").GetString()).Should().BeEquivalentTo(DocsTools);
        tools.Should().OnlyContain(t => t.GetProperty("description").GetString()!.Length > 40);
        tools.Should().OnlyContain(t => t.GetProperty("annotations").GetProperty("readOnlyHint").GetBoolean()
                                        && !t.GetProperty("annotations").GetProperty("destructiveHint").GetBoolean());
    }

    [Fact]
    public async Task EachServer_AnnouncesItsOwnNameAndDescription()
    {
        var init = new
        {
            jsonrpc = "2.0", id = 1, method = "initialize",
            @params = new { protocolVersion = "2025-06-18", capabilities = new { }, clientInfo = new { name = "test", version = "1" } }
        };

        var docs = await ResultAsync(await PostAsync("/mcp-docs", init));
        var docsInfo = docs.GetProperty("serverInfo");
        docsInfo.GetProperty("name").GetString().Should().Be("houseflow-api-docs");
        docsInfo.GetProperty("title").GetString().Should().Contain("API documentation").And.Contain("no user data");
        docsInfo.GetProperty("description").GetString().Should().Contain("gives no access to any user's data");
        docs.GetProperty("instructions").GetString().Should().Contain("public");

        var token = await ConnectedTokenAsync();
        var data = await ResultAsync(await PostAsync("/mcp", init, r => r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token)));
        var dataInfo = data.GetProperty("serverInfo");
        dataInfo.GetProperty("name").GetString().Should().Be("houseflow");
        dataInfo.GetProperty("title").GetString().Should().Be("HouseFlow: my houses");
    }

    private async Task<string> ConnectedTokenAsync()
    {
        var user = await _oauth.RegisterUserAsync();
        var clientId = await _oauth.RegisterClientAsync();
        return (await _oauth.ConnectAsync(user, clientId, "houses:read")).AccessToken;
    }

    [Fact]
    public async Task DataServer_StillAnswers401WithoutAToken_AndExposesNoDocumentationTool()
    {
        (await PostAsync("/mcp", ToolsList)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var token = await ConnectedTokenAsync();
        var result = await ResultAsync(await PostAsync("/mcp", ToolsList, r => r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token)));
        var names = result.GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("name").GetString()).ToList();
        names.Should().HaveCount(10).And.NotContain(DocsTools);
    }

    [Fact]
    public async Task DocsServer_Exposes_NoDataTool_AndRefusesToCallOne()
    {
        var response = await PostAsync("/mcp-docs", ToolCall("list_houses"));

        var text = await response.Content.ReadAsStringAsync();
        // Not a tool of this server: a protocol error or an error result, never houses (and never 401: it is public).
        response.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized);
        text.Should().NotContain("\"houses\"").And.Contain("list_houses");
    }

    [Fact]
    public async Task DocsServer_IsNotAnOAuthResource_AndDoesNotChallenge()
    {
        var client = _fixture.CreateApiClient();

        var metadata = await client.GetAsync("/.well-known/oauth-protected-resource/mcp-docs");
        var anonymous = await PostAsync("/mcp-docs", ToolsList);

        metadata.StatusCode.Should().NotBe(HttpStatusCode.OK, "the documentation server is not listed as an OAuth resource");
        anonymous.StatusCode.Should().Be(HttpStatusCode.OK);
        anonymous.Headers.WwwAuthenticate.Should().BeEmpty();
    }

    // ---------------------------------------------------------------- content = the published contract

    [Fact]
    public async Task ListOperations_IsExactlyTheApiKeyOperationsOfTheContract()
    {
        var listed = await AllListedOperationsAsync();
        var expected = ContractOperations();

        listed.Select(o => o.GetProperty("operationId").GetString()).Should().BeEquivalentTo(expected.Select(e => e.Id));
        listed.Select(o => (o.GetProperty("method").GetString()!, o.GetProperty("path").GetString()!))
            .Should().BeEquivalentTo(expected.Select(e => (e.Method, e.Path)));
        listed.Should().OnlyContain(o => !o.GetProperty("path").GetString()!.StartsWith("/users/me")
                                         && !o.GetProperty("path").GetString()!.StartsWith("/admin")
                                         && !o.GetProperty("path").GetString()!.StartsWith("/oauth"));
    }

    [Fact]
    public async Task GetOperation_ReturnsTheFullOperation_MatchingTheContract()
    {
        var (id, method, path) = ContractOperations().First(o => o.Method == "POST");

        var operation = Content(await CallAsync("get_operation", new { operationId = id }));

        operation.GetProperty("operationId").GetString().Should().Be(id);
        operation.GetProperty("method").GetString().Should().Be(method);
        operation.GetProperty("path").GetString().Should().Be(path);
        operation.GetProperty("requiredScope").GetString().Should().Be("ReadWrite");
        operation.GetProperty("url").GetString().Should().EndWith(path).And.StartWith("https://");
        operation.GetProperty("responses").EnumerateObject().Should().NotBeEmpty();
        operation.GetProperty("summary").GetProperty("en").GetString().Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task GetOperation_OfAReadOperation_NeedsTheReadOnlyScope()
    {
        var (id, _, _) = ContractOperations().First(o => o.Method == "GET");

        var operation = Content(await CallAsync("get_operation", new { operationId = id }));

        operation.GetProperty("requiredScope").GetString().Should().Be("ReadOnly");
    }

    [Fact]
    public async Task OperationsThatRefuseApiKeys_AreNeitherListedSearchedNorReturned()
    {
        var listed = (await AllListedOperationsAsync()).Select(o => o.GetProperty("operationId").GetString()).ToList();
        listed.Should().NotContain("getMe").And.NotContain("createApiKey");

        var search = await CallAsync("search_documentation", new { query = "api-keys" });
        Content(search).GetProperty("items").EnumerateArray()
            .Should().NotContain(o => o.GetProperty("path").GetString()!.Contains("/users/api-keys"));

        var get = await CallAsync("get_operation", new { operationId = "createApiKey" });
        get.GetProperty("isError").GetBoolean().Should().BeTrue();
        get.GetProperty("content")[0].GetProperty("text").GetString().Should().Contain("not found");
    }

    [Fact]
    public async Task AuthenticationGuide_GivesTheHeaderTheScopesAndTheBaseUrl()
    {
        var guide = Content(await CallAsync("get_authentication_guide"));

        guide.GetProperty("baseUrl").GetString().Should().StartWith("https://");
        var authentication = guide.GetProperty("authentication");
        authentication.GetProperty("header").GetString().Should().Be("X-API-Key");
        authentication.GetProperty("description").GetString().Should().Contain("hf_");
        authentication.GetProperty("scopes").EnumerateArray().Select(s => s.GetString()).Should().Equal("ReadOnly", "ReadWrite");
    }

    // ---------------------------------------------------------------- explicit errors, empty states, bounds

    [Fact]
    public async Task UnknownOperation_IsAClearToolError_NotAServerError()
    {
        var response = await PostAsync("/mcp-docs", ToolCall("get_operation", new { operationId = "doesNotExist" }));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await ResultAsync(response);
        result.GetProperty("isError").GetBoolean().Should().BeTrue();
        result.GetProperty("content")[0].GetProperty("text").GetString().Should()
            .Be("Operation 'doesNotExist' not found. Use list_operations or search_documentation to find a valid operationId.");
    }

    [Fact]
    public async Task SearchWithNoMatch_IsAnEmptyListWithAMessage()
    {
        var result = Content(await CallAsync("search_documentation", new { query = "zzzzqqqq" }));

        result.GetProperty("items").GetArrayLength().Should().Be(0);
        result.GetProperty("total").GetInt32().Should().Be(0);
        result.GetProperty("message").GetString().Should().Be("No operation matches 'zzzzqqqq'.");
    }

    [Fact]
    public async Task Search_FindsOperationsByKeyword_IgnoringCase()
    {
        var result = Content(await CallAsync("search_documentation", new { query = "HOUSES" }));

        result.GetProperty("total").GetInt32().Should().BeGreaterThan(0);
        result.GetProperty("items").EnumerateArray().Should().OnlyContain(o => o.GetProperty("operationId").GetString() != null);
    }

    [Fact]
    public async Task Pagination_IsBounded_WithADocumentedDefaultAndMaximum()
    {
        var total = ContractOperations().Count;

        var byDefault = Content(await CallAsync("list_operations"));
        byDefault.GetProperty("pageSize").GetInt32().Should().Be(20);
        byDefault.GetProperty("items").GetArrayLength().Should().Be(Math.Min(20, total));
        byDefault.GetProperty("total").GetInt32().Should().Be(total);

        var clamped = Content(await CallAsync("list_operations", new { pageSize = 100000 }));
        clamped.GetProperty("pageSize").GetInt32().Should().Be(50);
        clamped.GetProperty("items").GetArrayLength().Should().BeLessThanOrEqualTo(50);

        var small = Content(await CallAsync("list_operations", new { pageSize = 3 }));
        small.GetProperty("items").GetArrayLength().Should().Be(3);
        small.GetProperty("nextPage").GetInt32().Should().Be(2);

        var tools = await ResultAsync(await PostAsync("/mcp-docs", ToolsList));
        tools.GetProperty("tools").EnumerateArray()
            .First(t => t.GetProperty("name").GetString() == "list_operations")
            .GetProperty("description").GetString().Should().Contain("defaults to 20").And.Contain("maximum 50");
    }

    [Fact]
    public async Task BlankSearchQuery_IsAClearToolError()
    {
        var result = await CallAsync("search_documentation", new { query = "   " });

        result.GetProperty("isError").GetBoolean().Should().BeTrue();
        result.GetProperty("content")[0].GetProperty("text").GetString().Should().StartWith("'query' is required");
    }

    // ---------------------------------------------------------------- no credential used, no user data

    [Fact]
    public async Task ACredential_IsServedAsAnonymous_AndNeverUsed()
    {
        var user = await _oauth.RegisterUserAsync();
        var api = _fixture.CreateApiClient();
        api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", user.AccessToken);
        var created = await api.PostAsJsonAsync("/api/v1/users/api-keys", new CreateApiKeyRequestDto("Docs MCP test", "ReadOnly"));
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var key = (await created.Content.ReadAsJsonAsync<CreateApiKeyResponseDto>())!.Key;

        async Task<DateTime?> LastUsedAsync()
        {
            var keys = await api.GetFromJsonAsync<JsonElement>("/api/v1/users/api-keys");
            var entry = keys.EnumerateArray().Single(k => k.GetProperty("name").GetString() == "Docs MCP test");
            return entry.GetProperty("lastUsedAt").ValueKind == JsonValueKind.Null ? null : entry.GetProperty("lastUsedAt").GetDateTime();
        }

        (await LastUsedAsync()).Should().BeNull();

        // A valid key in each header, a valid user JWT as Bearer, and a refresh cookie: all answered, none used.
        foreach (var credential in new Action<HttpRequestMessage>[]
        {
            r => r.Headers.Add("X-API-Key", key),
            r => r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key),
            r => r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", user.AccessToken),
            r => r.Headers.Add("Cookie", "refreshToken=abc"),
        })
        {
            var result = await ResultAsync(await PostAsync("/mcp-docs", ToolsList, credential));
            result.GetProperty("tools").GetArrayLength().Should().Be(4);
        }
        (await LastUsedAsync()).Should().BeNull("the documentation server never validates a key");

        // Control: the same key does authenticate on the REST API, so the check above is meaningful.
        var rest = _fixture.CreateApiClient();
        rest.DefaultRequestHeaders.Add("X-API-Key", key);
        (await rest.GetAsync("/api/v1/houses")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await LastUsedAsync()).Should().NotBeNull();
    }

    [Fact]
    public async Task ABadCredential_IsNotRejected_ItIsIgnored()
    {
        var result = await ResultAsync(await PostAsync("/mcp-docs", ToolsList, r =>
        {
            r.Headers.Add("X-API-Key", "hf_not-a-real-key");
            r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "garbage");
        }));

        result.GetProperty("tools").GetArrayLength().Should().Be(4);
    }
}
