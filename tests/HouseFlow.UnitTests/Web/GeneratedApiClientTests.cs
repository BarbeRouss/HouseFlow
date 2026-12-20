using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.Web.Api;
using HouseFlow.Web.Api.Generated;
using ApiException = HouseFlow.Web.Api.ApiException;

namespace HouseFlow.UnitTests.Web;

/// <summary>
/// #553 — the front's client and DTOs are generated from specs/openapi.yaml (nswag-web-client.json). The generated code must
/// (de)serialise the contract (enums, <see cref="DateOnly"/>, nullable fields) and its errors must map to the same
/// <see cref="ApiException"/> as the hand-written calls did, whichever way they were produced.
/// </summary>
public class GeneratedApiClientTests
{
    /// <summary>Answers every request with the given status / body, and keeps the request it received.</summary>
    private sealed class FakeHandler(HttpStatusCode status, string? body, string contentType = "application/json",
        Action<HttpResponseMessage>? configure = null) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            var response = new HttpResponseMessage(status);
            if (body is not null) response.Content = new StringContent(body, Encoding.UTF8, contentType);
            configure?.Invoke(response);
            return response;
        }
    }

    // The base address of the app's HttpClient: the server URL of the contract, trailing slash included.
    private static HttpClient Http(FakeHandler handler) => new(handler) { BaseAddress = new Uri("http://api.test/api/v1/") };

    // ---------- Round-trip: enums, DateOnly, nullable fields ----------

    [Fact]
    public async Task Response_DeserialisesEnumDateOnlyAndNullableFields()
    {
        var handler = new FakeHandler(HttpStatusCode.OK,
            """{"items":[{"nextDueDate":"2027-01-15","daysUntilDue":3,"status":"up_to_date"},{"nextDueDate":null,"daysUntilDue":null,"status":"to_fill"}]}""");

        var result = await new MaintenancesClient(Http(handler)).PreviewMaintenancesAsync(new HouseFlow.Web.Api.Generated.MaintenancePreviewRequest());

        result.Items.Should().HaveCount(2);
        result.Items[0].NextDueDate.Should().Be(new DateOnly(2027, 1, 15));
        result.Items[0].DaysUntilDue.Should().Be(3);
        result.Items[0].Status.Should().Be(MaintenancePreviewResultStatus.Up_to_date); // not « Up_to_date » on the wire
        result.Items[1].NextDueDate.Should().BeNull();
        result.Items[1].DaysUntilDue.Should().BeNull();
        result.Items[1].Status.Should().Be(MaintenancePreviewResultStatus.To_fill);
    }

    [Fact]
    public async Task Profile_DeserialisesInstantsEnumsAndNullables()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """
            {"id":"6f9619ff-8b86-d011-b42d-00c04fc964ff","firstName":"Ada","lastName":"Lovelace","email":"ada@example.test",
             "theme":"dark","language":"en","createdAt":"2026-03-01T10:30:00Z","consentGivenAt":null,
             "consentPolicyVersion":null,"consentRequired":true}
            """);

        var profile = await new UsersClient(Http(handler)).GetMyProfileAsync();

        profile.Id.Should().Be(Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff"));
        profile.Theme.Should().Be(UserProfileTheme.Dark);
        profile.Language.Should().Be(UserProfileLanguage.En);
        profile.CreatedAt.Should().Be(new DateTime(2026, 3, 1, 10, 30, 0, DateTimeKind.Utc));
        profile.ConsentGivenAt.Should().BeNull();
        profile.ConsentPolicyVersion.Should().BeNull();
        profile.ConsentRequired.Should().BeTrue();
        handler.Request!.RequestUri!.AbsolutePath.Should().Be("/api/v1/users/me");
    }

    [Fact]
    public async Task Request_SerialisesTheContractValues()
    {
        var handler = new FakeHandler(HttpStatusCode.Created,
            """{"id":"6f9619ff-8b86-d011-b42d-00c04fc964ff","name":"CI","key":"hf_x","prefix":"hf_x","scope":"ReadOnly","createdAt":"2026-03-01T10:30:00Z","expiresAt":"2027-03-01T10:30:00Z"}""");

        var created = await new ApiKeysClient(Http(handler)).CreateApiKeyAsync(new CreateApiKeyRequest
        {
            Name = "CI",
            Scope = ContractValues.ToRequestScope("ReadOnly"),
            ExpiresInDays = ContractValues.ToExpiresInDays(90),
        });

        using var sent = JsonDocument.Parse(handler.RequestBody!);
        sent.RootElement.GetProperty("name").GetString().Should().Be("CI");
        sent.RootElement.GetProperty("scope").GetString().Should().Be("ReadOnly");
        sent.RootElement.GetProperty("expiresInDays").GetInt32().Should().Be(90);
        handler.Request!.Method.Should().Be(HttpMethod.Post);
        handler.Request.RequestUri!.AbsolutePath.Should().Be("/api/v1/users/api-keys");
        created.Scope.Should().Be(CreateApiKeyResponseScope.ReadOnly);
        created.ExpiresAt.Should().Be(new DateTime(2027, 3, 1, 10, 30, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Request_NeverExpiringKey_SendsNoExpiry()
    {
        var handler = new FakeHandler(HttpStatusCode.Created,
            """{"id":"6f9619ff-8b86-d011-b42d-00c04fc964ff","name":"CI","key":"hf_x","prefix":"hf_x","scope":"ReadWrite","createdAt":"2026-03-01T10:30:00Z","expiresAt":null}""");

        var created = await new ApiKeysClient(Http(handler)).CreateApiKeyAsync(new CreateApiKeyRequest
        {
            Name = "CI",
            ExpiresInDays = ContractValues.ToExpiresInDays(null),
        });

        using var sent = JsonDocument.Parse(handler.RequestBody!);
        sent.RootElement.GetProperty("scope").GetString().Should().Be("ReadWrite");
        (sent.RootElement.TryGetProperty("expiresInDays", out var days) ? days.ValueKind : JsonValueKind.Null).Should().Be(JsonValueKind.Null);
        created.ExpiresAt.Should().BeNull();
    }

    [Fact]
    public async Task Query_UsesTheOperationPathAndEscapesParameters()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """{"users":[],"total":0,"page":2,"pageSize":20}""");

        var page = await new AdminClient(Http(handler)).ListAdminUsersAsync("a&b c", 2, 20);

        handler.Request!.RequestUri!.PathAndQuery.Should().Be("/api/v1/admin/users?search=a%26b%20c&page=2&pageSize=20");
        page.Page.Should().Be(2);
    }

    [Theory]
    [InlineData("light", UserSettingsTheme.Light)]
    [InlineData("dark", UserSettingsTheme.Dark)]
    [InlineData("system", UserSettingsTheme.System)]
    [InlineData(null, UserSettingsTheme.System)]
    public async Task Settings_RoundTripTheTheme(string? wire, UserSettingsTheme expected)
    {
        var handler = new FakeHandler(HttpStatusCode.OK, """{"theme":"light","language":"fr"}""");

        await new UsersClient(Http(handler)).UpdateUserSettingsAsync(new UserSettings
        {
            Theme = ContractValues.ToSettingsTheme(wire),
            Language = ContractValues.ToSettingsLanguage("en"),
        });

        ContractValues.ToSettingsTheme(wire).Should().Be(expected);
        using var sent = JsonDocument.Parse(handler.RequestBody!);
        sent.RootElement.GetProperty("theme").GetString().Should().Be(expected.ToString().ToLowerInvariant());
        sent.RootElement.GetProperty("language").GetString().Should().Be("en");
    }

    [Fact]
    public void OAuthScope_WireValuesRoundTrip()
    {
        ContractValues.ToOAuthScope("houses:read").Should().Be(OAuthScope.HousesRead);
        ContractValues.ToOAuthScope("houses:write").Should().Be(OAuthScope.HousesWrite);
        new[] { OAuthScope.HousesWrite, OAuthScope.HousesRead }.Wire().Should().Equal("houses:write", "houses:read");
        FluentActions.Invoking(() => ContractValues.ToOAuthScope("offline_access")).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task OAuthClient_DeserialisesScopeEnums()
    {
        var handler = new FakeHandler(HttpStatusCode.OK,
            """{"clientId":"c","clientName":"Claude","clientUri":null,"redirectHosts":["claude.ai"],"scopes":["houses:read","houses:write"],"verifiedClientOrigin":null}""");

        var client = await new OAuthClient(Http(handler)).GetOAuthClientAsync("https://c.test/meta.json", "https://c.test/cb");

        client.Scopes.Should().Equal(OAuthScope.HousesRead, OAuthScope.HousesWrite);
        client.ClientUri.Should().BeNull();
        handler.Request!.RequestUri!.PathAndQuery.Should().Be("/api/v1/oauth/clients?clientId=https%3A%2F%2Fc.test%2Fmeta.json&redirectUri=https%3A%2F%2Fc.test%2Fcb");
    }

    [Fact]
    public void EnumsUsedAsListItems_HaveAConverter()
    {
        // NSwag only puts a converter on enum properties: an enum used as a list item needs one in GeneratedClientSettings.cs.
        var items = typeof(OAuthClient).Assembly.GetTypes()
            .Where(t => t.Namespace == "HouseFlow.Web.Api.Generated" && t.IsClass)
            .SelectMany(t => t.GetProperties())
            .Select(p => p.PropertyType)
            .Where(t => t.IsGenericType && Nullable.GetUnderlyingType(t) is null && t.GetGenericArguments().Length == 1 && t.GetGenericArguments()[0].IsEnum)
            .Select(t => t.GetGenericArguments()[0])
            .Distinct();

        items.Should().BeEquivalentTo([typeof(OAuthScope)]);
    }

    // ---------- Error mapping: GeneratedApiException -> ApiException ----------

    private static async Task<ApiException> GeneratedErrorAsync(HttpStatusCode status, string? body, string contentType = "application/json",
        Action<HttpResponseMessage>? configure = null)
    {
        try
        {
            await new AuthClient(Http(new FakeHandler(status, body, contentType, configure))).LoginAsync(new LoginRequest { Email = "a@b.c", Password = "x" });
        }
        catch (GeneratedApiException ex)
        {
            return ApiErrorMapper.FromGenerated(ex);
        }
        throw new InvalidOperationException("The call should have failed.");
    }

    /// <summary>The hand-written path of ApiService for the same response (the behaviour before #553).</summary>
    private static Task<ApiException> HandWrittenErrorAsync(HttpStatusCode status, string? body, string contentType = "application/json",
        Action<HttpResponseMessage>? configure = null)
    {
        var response = new HttpResponseMessage(status);
        if (body is not null) response.Content = new StringContent(body, Encoding.UTF8, contentType);
        configure?.Invoke(response);
        return ApiErrorMapper.FromResponseAsync(response);
    }

    [Fact]
    public async Task Error_ProblemDetails_CarriesStatusCodeAndDetail()
    {
        const string body = """{"type":"about:blank","title":"Unauthorized","status":401,"detail":"Invalid email or password.","code":"invalid_credentials"}""";

        var error = await GeneratedErrorAsync(HttpStatusCode.Unauthorized, body, "application/problem+json");

        error.StatusCode.Should().Be(401);
        error.Code.Should().Be(ApiErrorCodes.InvalidCredentials);
        error.Message.Should().Be("Invalid email or password.");
        error.RetryAfter.Should().BeNull();
    }

    [Fact]
    public async Task Error_RateLimited_ReadsTheRetryAfterHeader()
    {
        const string body = """{"title":"Too many requests","status":429,"code":"login_throttled","retryAfter":60}""";

        var error = await GeneratedErrorAsync(HttpStatusCode.TooManyRequests, body, configure: r => r.Headers.RetryAfter = new(TimeSpan.FromSeconds(42)));

        error.StatusCode.Should().Be(429);
        error.Code.Should().Be(ApiErrorCodes.LoginThrottled);
        error.RetryAfter.Should().Be(TimeSpan.FromSeconds(42)); // the header wins over the body
    }

    [Fact]
    public async Task Error_RateLimited_FallsBackToTheBodyRetryAfter()
    {
        const string body = """{"title":"Too many requests","status":429,"code":"rate_limited","retryAfter":30}""";

        var error = await GeneratedErrorAsync(HttpStatusCode.TooManyRequests, body);

        error.RetryAfter.Should().Be(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task Error_RetryAfterAsHttpDate_IsADelay()
    {
        var error = await GeneratedErrorAsync(HttpStatusCode.TooManyRequests, """{"code":"rate_limited"}""",
            configure: r => r.Headers.RetryAfter = new(DateTimeOffset.UtcNow.AddSeconds(90)));

        error.RetryAfter.Should().BeGreaterThan(TimeSpan.FromSeconds(60)).And.BeLessThanOrEqualTo(TimeSpan.FromSeconds(90));
    }

    [Fact]
    public async Task Error_EmptyBody_KeepsTheStatusAndNoCode()
    {
        var error = await GeneratedErrorAsync(HttpStatusCode.ServiceUnavailable, body: null);

        error.StatusCode.Should().Be(503);
        error.Code.Should().BeNull();
        error.Message.Should().Be("Service Unavailable");
    }

    [Fact]
    public async Task Error_NotJson_KeepsTheStatusAndNoCode()
    {
        var error = await GeneratedErrorAsync(HttpStatusCode.BadGateway, "<html>Bad gateway</html>", "text/html");

        error.StatusCode.Should().Be(502);
        error.Code.Should().BeNull();
    }

    [Fact]
    public async Task Error_MalformedJson_KeepsTheStatusAndNoCode()
    {
        // 400 is declared by the contract: the client tries to read it as an ErrorResponse and fails.
        var error = await GeneratedErrorAsync(HttpStatusCode.BadRequest, "{not json");

        error.StatusCode.Should().Be(400);
        error.Code.Should().BeNull();
    }

    [Fact]
    public async Task Error_LegacyBodies_StillParse()
    {
        var error = await GeneratedErrorAsync(HttpStatusCode.Conflict, """{"error":"Email already used","code":"email_taken"}""");

        error.StatusCode.Should().Be(409);
        error.Code.Should().Be(ApiErrorCodes.EmailTaken);
        error.Message.Should().Be("Email already used");
    }

    [Fact]
    public async Task Error_SuccessWithoutBody_IsAnEmptyResponse()
    {
        // 200 declared with a body: the API sent « null ».
        try
        {
            await new AuthClient(Http(new FakeHandler(HttpStatusCode.OK, "null"))).LoginAsync(new LoginRequest { Email = "a@b.c", Password = "x" });
            throw new InvalidOperationException("The call should have failed.");
        }
        catch (GeneratedApiException ex)
        {
            var error = ApiErrorMapper.FromGenerated(ex);
            error.StatusCode.Should().Be(200);
            error.Message.Should().Be("Empty response");
        }
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, """{"title":"Bad request","detail":"Validation failed.","code":"validation_failed"}""", null)]
    [InlineData(HttpStatusCode.Unauthorized, """{"code":"invalid_credentials","detail":"Nope"}""", null)]
    [InlineData(HttpStatusCode.Forbidden, """{"title":"Forbidden","code":"account_restricted"}""", null)]
    [InlineData(HttpStatusCode.NotFound, """{"title":"Not Found","status":404}""", null)]
    [InlineData(HttpStatusCode.Conflict, """{"detail":"Email taken","code":"email_taken"}""", null)]
    [InlineData(HttpStatusCode.UnprocessableEntity, """{"message":"Cannot process"}""", null)]
    [InlineData(HttpStatusCode.TooManyRequests, """{"code":"rate_limited","retryAfter":12}""", "7")]
    [InlineData(HttpStatusCode.InternalServerError, """{"title":"Server error"}""", null)]
    [InlineData(HttpStatusCode.InternalServerError, "", null)]
    public async Task Error_SameMappingAsTheHandWrittenCalls(HttpStatusCode status, string body, string? retryAfterSeconds)
    {
        void Configure(HttpResponseMessage r)
        {
            if (retryAfterSeconds is not null) r.Headers.RetryAfter = new(TimeSpan.FromSeconds(int.Parse(retryAfterSeconds)));
        }

        var generated = await GeneratedErrorAsync(status, body, configure: Configure);
        var handWritten = await HandWrittenErrorAsync(status, body, configure: Configure);

        generated.StatusCode.Should().Be(handWritten.StatusCode);
        generated.Code.Should().Be(handWritten.Code);
        generated.RetryAfter.Should().Be(handWritten.RetryAfter);
        if (body.Length > 0) generated.Message.Should().Be(handWritten.Message);
    }
}
