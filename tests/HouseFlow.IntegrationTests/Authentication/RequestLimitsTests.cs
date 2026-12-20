using System.Net;
using System.Net.Http.Json;
using System.Text;
using FluentAssertions;
using HouseFlow.Application.DTOs;
using HouseFlow.Core.Entities;
using Microsoft.EntityFrameworkCore;
using static HouseFlow.IntegrationTests.TestHelpers;
using BCryptNet = BCrypt.Net.BCrypt;

namespace HouseFlow.IntegrationTests.Authentication;

/// <summary>
/// Request size limits (issue #538): 1 MB global body limit, e-mail 255, new password 72 characters and
/// 72 UTF-8 bytes, password to verify 1024. Every refusal is a 400 <c>validation_failed</c> from model
/// validation, before any account lookup.
/// </summary>
[Collection("Integration")]
public class RequestLimitsTests
{
    private const string ValidationFailed = "validation_failed";
    private const string ValidPassword = "Password123!";

    private readonly IntegrationTestFixture _fixture;

    public RequestLimitsTests(IntegrationTestFixture fixture) => _fixture = fixture;

    private static string NewEmail() => $"limits-{Guid.NewGuid():N}@example.com";

    // A password that meets the policy (lower, upper, digit, special) padded to the wanted length.
    private static string PasswordOf(int length, char filler = 'a') =>
        "Aa1!" + new string(filler, length - 4);

    private static RegisterRequestDto Register(string email, string password) =>
        new(email: email, firstName: "Test", lastName: "User", password: password, consentAccepted: true);

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    // ------------------------------------------------------------------ global body limit

    [Fact]
    public async Task Login_WithABodyOverOneMegabyte_Returns413()
    {
        var client = _fixture.CreateApiClient();
        var body = $$"""{"email":"a@example.com","password":"x","padding":"{{new string('p', 1_200_000)}}"}""";

        var response = await client.PostAsync("/api/v1/auth/login", Json(body));

        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("Exception");
    }

    [Fact]
    public async Task Login_WithABodyJustUnderOneMegabyte_IsNotRefusedForItsSize()
    {
        var client = _fixture.CreateApiClient();
        var body = $$"""{"email":"nobody@example.com","password":"x","padding":"{{new string('p', 1_000_000)}}"}""";

        var response = await client.PostAsync("/api/v1/auth/login", Json(body));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "the body is read and the credentials are simply wrong");
    }

    [Fact]
    public async Task ClientRegistration_KeepsItsStricterSixteenKilobyteLimit()
    {
        var client = _fixture.CreateApiClient();
        var body = $$"""{"client_name":"{{new string('n', 17 * 1024)}}","redirect_uris":["https://claude.ai/api/mcp/auth_callback"]}""";

        var response = await client.PostAsync("/connect/register", Json(body));

        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
    }

    // ------------------------------------------------------------------ registration

    [Fact]
    public async Task Register_WithEmailOf255Characters_Succeeds()
    {
        var client = _fixture.CreateApiClient();
        var email = new string('e', 255 - "@example.com".Length) + "@example.com";

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", Register(email, ValidPassword));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Register_WithEmailOver255Characters_Returns400ValidationFailed()
    {
        var client = _fixture.CreateApiClient();
        var email = new string('e', 256 - "@example.com".Length) + "@example.com";

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", Register(email, ValidPassword));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadErrorCodeAsync()).Should().Be(ValidationFailed);
    }

    [Fact]
    public async Task Register_WithPasswordOf72Bytes_Succeeds()
    {
        var client = _fixture.CreateApiClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", Register(NewEmail(), PasswordOf(72)));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Register_WithPasswordOver72Characters_Returns400ValidationFailed()
    {
        var client = _fixture.CreateApiClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", Register(NewEmail(), PasswordOf(73)));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadErrorCodeAsync()).Should().Be(ValidationFailed);
    }

    [Fact]
    public async Task Register_WithPasswordOf72CharactersButOver72Bytes_Returns400ValidationFailed()
    {
        var client = _fixture.CreateApiClient();
        // 72 characters, 2 bytes each for the accented ones: 140 bytes.
        var password = "Aa1!" + new string('é', 68);
        password.Length.Should().Be(72);

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", Register(NewEmail(), password));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadErrorCodeAsync()).Should().Be(ValidationFailed);
    }

    [Fact]
    public async Task Register_WithTakenEmailAndTooLongPassword_AnswersValidationFailed_NotEmailTaken()
    {
        var client = _fixture.CreateApiClient();
        var email = NewEmail();
        (await client.PostAsJsonAsync("/api/v1/auth/register", Register(email, ValidPassword))).EnsureSuccessStatusCode();

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", Register(email, PasswordOf(100)));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadErrorCodeAsync()).Should().Be(ValidationFailed);
    }

    // ------------------------------------------------------------------ login

    [Fact]
    public async Task Login_WithEmailOver255Characters_Returns400ValidationFailed()
    {
        var client = _fixture.CreateApiClient();
        var email = new string('e', 256 - "@example.com".Length) + "@example.com";

        var response = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequestDto(email: email, password: ValidPassword, rememberMe: false));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadErrorCodeAsync()).Should().Be(ValidationFailed);
    }

    [Fact]
    public async Task Login_WithPasswordOver1024Characters_Returns400ValidationFailed()
    {
        var client = _fixture.CreateApiClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequestDto(email: NewEmail(), password: new string('x', 1025), rememberMe: false));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadErrorCodeAsync()).Should().Be(ValidationFailed);
    }

    [Fact]
    public async Task Login_WithAWrongPasswordBetween73And1024Characters_FollowsTheNormalPath()
    {
        var client = _fixture.CreateApiClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequestDto(email: NewEmail(), password: new string('x', 1024), rememberMe: false));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.ReadErrorCodeAsync()).Should().Be("invalid_credentials");
    }

    [Fact]
    public async Task Login_WithAnExistingAccountsPasswordOf100Characters_Succeeds()
    {
        // An account created before the 72 limit: it must still be able to sign in.
        var email = NewEmail();
        var password = PasswordOf(100);
        await using (var db = await _fixture.CreateDbContextAsync())
        {
            db.Users.Add(new User
            {
                Id = Guid.NewGuid(),
                Email = email,
                FirstName = "Legacy",
                LastName = "User",
                PasswordHash = BCryptNet.HashPassword(password),
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var response = await _fixture.CreateApiClient().PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequestDto(email: email, password: password, rememberMe: false));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
