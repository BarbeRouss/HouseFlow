using System.Net;
using System.Text.Json;
using FluentAssertions;

namespace HouseFlow.IntegrationTests.Authorization;

/// <summary>
/// The real API under the fallback policy (#542): every route that is public by design answers something
/// else than 401 to an anonymous caller (one line per route), the protected ones still answer 401, and the
/// OpenIddict discovery documents stay reachable without a token.
/// </summary>
[Collection("Integration")]
public class PublicRoutesTests
{
    private readonly IntegrationTestFixture _fixture;

    public PublicRoutesTests(IntegrationTestFixture fixture) => _fixture = fixture;

    /// <summary>
    /// The routes that are public by design, each with an explicit <c>[AllowAnonymous]</c> /
    /// <c>.AllowAnonymous()</c> (or served by OpenIddict before authorization). Anonymous, with no body,
    /// they may answer 200, 400, 404, 405, 415… — never 401.
    /// </summary>
    public static IEnumerable<object[]> PublicRoutes =>
    [
        ["POST", "/api/v1/auth/register"],
        ["POST", "/api/v1/auth/login"],
        ["POST", "/api/v1/auth/refresh"],
        ["GET", "/api/v1/invitations/unknown-token"],
        ["GET", "/connect/authorize"],
        ["POST", "/connect/authorize"],
        ["POST", "/connect/token"],
        ["POST", "/connect/register"],
        ["GET", "/health"],
        ["GET", "/alive"],
        ["GET", "/.well-known/oauth-authorization-server"],
        ["GET", "/.well-known/openid-configuration"],
        ["GET", "/.well-known/oauth-protected-resource"],
        ["GET", "/.well-known/oauth-protected-resource/mcp"],
        ["POST", "/mcp-docs"],
    ];

    [Theory]
    [MemberData(nameof(PublicRoutes))]
    public async Task PublicRoute_IsNotAnswered401ToAnAnonymousCaller(string method, string path)
    {
        using var client = _fixture.CreateApiClient();

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        response.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized, $"{method} {path} is public by design");
    }

    [Fact]
    public async Task OpenIddictDiscoveryAndKeys_AreReachableWithoutAToken()
    {
        using var client = _fixture.CreateApiClient();

        var discovery = await client.GetAsync("/.well-known/openid-configuration");
        discovery.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await discovery.Content.ReadAsStringAsync());
        var jwksUri = document.RootElement.GetProperty("jwks_uri").GetString()!;

        var keys = await client.GetAsync(new Uri(jwksUri).PathAndQuery);

        keys.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("GET", "/api/v1/houses")]
    [InlineData("POST", "/api/v1/auth/logout")]
    [InlineData("GET", "/connect/userinfo")]
    [InlineData("POST", "/mcp")]
    public async Task ProtectedRoute_AnswersA401_NeverARedirect_ToAnAnonymousCaller(string method, string path)
    {
        using var client = _fixture.CreateApiClient();

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.Location.Should().BeNull();
    }
}
