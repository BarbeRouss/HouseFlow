using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.Application.DTOs;
using Microsoft.EntityFrameworkCore;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Users;

/// <summary>Optional expiry of API keys (#540): contract, 401 indistinguishable from an unknown key, listing.</summary>
[Collection("Integration")]
public class ApiKeyExpiryTests
{
    private const string Password = "Password123!";
    private const string KeysUrl = "/api/v1/users/api-keys";
    private readonly IntegrationTestFixture _fixture;

    public ApiKeyExpiryTests(IntegrationTestFixture fixture) => _fixture = fixture;

    private async Task<HttpClient> RegisterAsync()
    {
        var client = _fixture.CreateApiClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequestDto(email: $"expiry-{Guid.NewGuid():N}@example.com", firstName: "Key", lastName: "Expiry",
                password: Password, consentAccepted: true));
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    private static async Task<CreateApiKeyResponseDto> CreateAsync(HttpClient owner, string body)
    {
        var response = await owner.PostAsync(KeysUrl, new StringContent(body, System.Text.Encoding.UTF8, "application/json"));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadAsJsonAsync<CreateApiKeyResponseDto>())!;
    }

    private async Task ExpireAsync(Guid keyId, TimeSpan ago)
    {
        await using var context = await _fixture.CreateDbContextAsync();
        await context.ApiKeys.Where(k => k.Id == keyId)
            .ExecuteUpdateAsync(s => s.SetProperty(k => k.ExpiresAt, DateTime.UtcNow - ago));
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

    [Fact]
    public async Task Create_ReturnsExpiresAtComputedByTheServer_AndListShowsIt()
    {
        var owner = await RegisterAsync();
        var before = DateTime.UtcNow;

        var year = await CreateAsync(owner, """{"name":"year","expiresInDays":365}""");
        var month = await CreateAsync(owner, """{"name":"month","scope":"ReadOnly","expiresInDays":30}""");
        var never = await CreateAsync(owner, """{"name":"never","expiresInDays":null}""");
        var omitted = await CreateAsync(owner, """{"name":"omitted"}""");

        year.ExpiresAt.Should().BeCloseTo(before.AddDays(365), TimeSpan.FromMinutes(5));
        month.ExpiresAt.Should().BeCloseTo(before.AddDays(30), TimeSpan.FromMinutes(5));
        never.ExpiresAt.Should().BeNull();
        omitted.ExpiresAt.Should().BeNull();

        var listed = (await (await owner.GetAsync(KeysUrl)).Content.ReadAsJsonAsync<List<ApiKeyDto>>())!;
        listed.Single(k => k.Id == year.Id).ExpiresAt.Should().BeCloseTo(year.ExpiresAt!.Value, TimeSpan.FromMilliseconds(1));
        listed.Single(k => k.Id == never.Id).ExpiresAt.Should().BeNull();
    }

    [Theory]
    [InlineData("""{"name":"bad","expiresInDays":45}""")]
    [InlineData("""{"name":"bad","expiresInDays":0}""")]
    [InlineData("""{"name":"bad","expiresInDays":-30}""")]
    [InlineData("""{"name":"bad","expiresInDays":366}""")]
    public async Task Create_WithADurationOutsideThe30_90_365_Choices_Is400(string body)
    {
        var owner = await RegisterAsync();

        var response = await owner.PostAsync(KeysUrl, new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        (await owner.GetFromJsonAsync<List<ApiKeyDto>>(KeysUrl)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExpiredKey_Is401_IdenticalToAnUnknownKey_AndLeavesLastUsedAtUntouched(bool asBearer)
    {
        var owner = await RegisterAsync();
        var created = await CreateAsync(owner, """{"name":"short","expiresInDays":30}""");
        (await KeyClient(created.Key, asBearer).GetAsync("/api/v1/houses")).StatusCode.Should().Be(HttpStatusCode.OK);
        var lastUsed = (await owner.GetFromJsonAsync<List<ApiKeyDto>>(KeysUrl))!.Single().LastUsedAt;
        lastUsed.Should().NotBeNull();

        await ExpireAsync(created.Id, TimeSpan.FromSeconds(1));
        var expired = await KeyClient(created.Key, asBearer).GetAsync("/api/v1/houses");
        var unknown = await KeyClient("hf_" + new string('Z', 40), asBearer).GetAsync("/api/v1/houses");

        expired.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        unknown.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        expired.Content.Headers.ContentType?.MediaType.Should().Be(unknown.Content.Headers.ContentType?.MediaType);
        (await Normalized(expired)).Should().Be(await Normalized(unknown), "nothing tells that the key ever existed");
        expired.Headers.WwwAuthenticate.Select(h => h.ToString())
            .Should().BeEquivalentTo(unknown.Headers.WwwAuthenticate.Select(h => h.ToString()));

        var after = (await owner.GetFromJsonAsync<List<ApiKeyDto>>(KeysUrl))!.Single();
        after.LastUsedAt.Should().Be(lastUsed, "a refused key does not update its last use");
    }

    [Fact]
    public async Task ExpiredKey_StaysListed_IsRevocable_AndFreesASlotOfTheLimit()
    {
        var owner = await RegisterAsync();
        var keys = new List<CreateApiKeyResponseDto>();
        for (var i = 0; i < 5; i++) keys.Add(await CreateAsync(owner, $$"""{"name":"k{{i}}","expiresInDays":30}"""));
        (await owner.PostAsJsonAsync(KeysUrl, new CreateApiKeyRequestDto("sixth"))).StatusCode
            .Should().Be(HttpStatusCode.BadRequest, "five unexpired keys fill the limit");

        await ExpireAsync(keys[0].Id, TimeSpan.FromDays(1));

        var listed = (await owner.GetFromJsonAsync<List<ApiKeyDto>>(KeysUrl))!;
        listed.Should().HaveCount(5, "an expired key stays visible");
        listed.Single(k => k.Id == keys[0].Id).ExpiresAt.Should().BeBefore(DateTime.UtcNow);

        (await owner.PostAsJsonAsync(KeysUrl, new CreateApiKeyRequestDto("sixth"))).StatusCode
            .Should().Be(HttpStatusCode.Created, "an expired key no longer counts");

        (await owner.DeleteAsync($"{KeysUrl}/{keys[0].Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await owner.GetFromJsonAsync<List<ApiKeyDto>>(KeysUrl))!.Select(k => k.Id).Should().NotContain(keys[0].Id);
    }

    [Fact]
    public async Task KeyWithoutExpiration_KeepsWorking()
    {
        var owner = await RegisterAsync();
        var created = await CreateAsync(owner, """{"name":"forever"}""");

        (await KeyClient(created.Key, asBearer: false).GetAsync("/api/v1/houses")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>Body without the per-request <c>traceId</c>, which is the only legitimate difference between two 401.</summary>
    private static async Task<string> Normalized(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(text)) return text;
        using var doc = JsonDocument.Parse(text);
        var props = doc.RootElement.EnumerateObject()
            .Where(p => !string.Equals(p.Name, "traceId", StringComparison.OrdinalIgnoreCase))
            .Select(p => $"{p.Name}={p.Value.GetRawText()}");
        return string.Join("|", props);
    }
}
