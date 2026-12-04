using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Users;

/// <summary>
/// API key management (<c>/users/api-keys</c>) is an account operation: user session (JWT) only (#406).
/// A key, whatever its scope and whichever header carries it, can neither create, list nor revoke keys.
/// </summary>
[Collection("Integration")]
public class ApiKeyManagementAuthTests
{
    private const string Password = "Password123!";
    private const string KeysUrl = "/api/v1/users/api-keys";
    private readonly IntegrationTestFixture _fixture;

    public ApiKeyManagementAuthTests(IntegrationTestFixture fixture) => _fixture = fixture;

    private async Task<HttpClient> RegisterAsync()
    {
        var client = _fixture.CreateApiClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequestDto(email: $"keys-{Guid.NewGuid():N}@example.com", firstName: "Key", lastName: "Owner",
                password: Password, consentAccepted: true));
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    private static async Task<CreateApiKeyResponseDto> CreateKeyAsync(HttpClient jwtClient, string scope)
    {
        var response = await jwtClient.PostAsJsonAsync(KeysUrl, new CreateApiKeyRequestDto($"Mgmt {scope}", scope));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadAsJsonAsync<CreateApiKeyResponseDto>())!;
    }

    private HttpClient KeyClient(string key, bool asBearer)
    {
        var client = _fixture.CreateApiClient();
        if (asBearer)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        else
            client.DefaultRequestHeaders.Add("X-API-Key", key);
        return client;
    }

    private static async Task ShouldBeUnauthorizedProblemAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("code").GetString().Should().Be(ErrorCodes.Unauthorized);
    }

    [Theory]
    [InlineData("ReadOnly", false)]
    [InlineData("ReadOnly", true)]
    [InlineData("ReadWrite", false)]
    [InlineData("ReadWrite", true)]
    public async Task ApiKey_CannotCreateListNorRevokeKeys(string scope, bool asBearer)
    {
        var owner = await RegisterAsync();
        var used = await CreateKeyAsync(owner, scope);
        var target = await CreateKeyAsync(owner, "ReadOnly");
        var attacker = KeyClient(used.Key, asBearer);

        await ShouldBeUnauthorizedProblemAsync(await attacker.PostAsJsonAsync(KeysUrl,
            new CreateApiKeyRequestDto("Escalation", "ReadWrite")));
        await ShouldBeUnauthorizedProblemAsync(await attacker.GetAsync(KeysUrl));
        await ShouldBeUnauthorizedProblemAsync(await attacker.DeleteAsync($"{KeysUrl}/{target.Id}"));
        // Whatever the casing of the path
        await ShouldBeUnauthorizedProblemAsync(await attacker.DeleteAsync($"/API/v1/Users/Api-Keys/{target.Id}"));

        // Nothing was created nor revoked: still the two keys the owner made, both active.
        var keys = await (await owner.GetAsync(KeysUrl)).Content.ReadAsJsonAsync<List<ApiKeyDto>>();
        keys!.Select(k => k.Id).Should().BeEquivalentTo(new[] { used.Id, target.Id });
        (await KeyClient(target.Key, asBearer: false).GetAsync("/api/v1/houses")).StatusCode
            .Should().Be(HttpStatusCode.OK, "the targeted key is still active");
    }

    [Fact]
    public async Task NoAuthentication_Is401()
    {
        var client = _fixture.CreateApiClient();

        await ShouldBeUnauthorizedProblemAsync(await client.GetAsync(KeysUrl));
    }

    [Fact]
    public async Task Jwt_CreatesListsAndRevokesKeys()
    {
        var owner = await RegisterAsync();

        var created = await owner.PostAsJsonAsync(KeysUrl, new CreateApiKeyRequestDto("Session key", "ReadWrite"));
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var key = (await created.Content.ReadAsJsonAsync<CreateApiKeyResponseDto>())!;

        var listed = await owner.GetAsync(KeysUrl);
        listed.StatusCode.Should().Be(HttpStatusCode.OK);
        (await listed.Content.ReadAsJsonAsync<List<ApiKeyDto>>())!.Should().ContainSingle(k => k.Id == key.Id);

        (await owner.DeleteAsync($"{KeysUrl}/{key.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await owner.DeleteAsync($"{KeysUrl}/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await KeyClient(key.Key, asBearer: false).GetAsync("/api/v1/houses")).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized, "a revoked key is refused");
    }
}
