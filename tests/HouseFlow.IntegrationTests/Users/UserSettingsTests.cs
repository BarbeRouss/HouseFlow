using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.Application.DTOs;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Users;

/// <summary>
/// <c>PUT /api/v1/users/settings</c> (thème et langue). Les préférences sont relues via
/// <c>GET /api/v1/users/me</c> : il n'existe pas de lecture dédiée.
/// </summary>
[Collection("Integration")]
public class UserSettingsTests
{
    private readonly IntegrationTestFixture _fixture;

    public UserSettingsTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private async Task<HttpClient> RegisterAsync()
    {
        var client = _fixture.CreateApiClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequestDto(
            email: $"settings-{Guid.NewGuid()}@example.com", firstName: "Test", lastName: "User",
            password: "Password123!", consentAccepted: true));
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    [Fact]
    public async Task UpdateSettings_WithValidValues_Returns200_AndTheNewValuesAreReadBackOnMe()
    {
        var client = await RegisterAsync();

        var response = await client.PutAsJsonAsync("/api/v1/users/settings", new { theme = "dark", language = "en" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var saved = await response.Content.ReadFromJsonAsync<JsonElement>();
        saved.GetProperty("theme").GetString().Should().Be("dark");
        saved.GetProperty("language").GetString().Should().Be("en");

        var me = await (await client.GetAsync("/api/v1/users/me")).Content.ReadFromJsonAsync<JsonElement>();
        me.GetProperty("theme").GetString().Should().Be("dark");
        me.GetProperty("language").GetString().Should().Be("en");
    }

    [Fact]
    public async Task UpdateSettings_WithInvalidTheme_Returns400_AndKeepsThePreviousValues()
    {
        var client = await RegisterAsync();
        (await client.PutAsJsonAsync("/api/v1/users/settings", new { theme = "dark", language = "en" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var response = await client.PutAsJsonAsync("/api/v1/users/settings", new { theme = "blue", language = "fr" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var me = await (await client.GetAsync("/api/v1/users/me")).Content.ReadFromJsonAsync<JsonElement>();
        me.GetProperty("theme").GetString().Should().Be("dark");
        me.GetProperty("language").GetString().Should().Be("en");
    }

    [Fact]
    public async Task UpdateSettings_WithoutAuthentication_Returns401()
    {
        var client = _fixture.CreateApiClient();

        var response = await client.PutAsJsonAsync("/api/v1/users/settings", new { theme = "dark", language = "en" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
