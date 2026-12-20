using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using HouseFlow.API.Mapping;
using HouseFlow.Application.DTOs;
using HouseFlow.Contracts;

namespace HouseFlow.UnitTests.Contract;

/// <summary>The account controllers answer with the contract types (#551): the wire values must not move.</summary>
public class AccountContractMappingTests
{
    private static readonly JsonSerializerOptions Api = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, Api)!;

    private static IReadOnlyList<ValidationResult> Validate(IValidatableObject body) =>
        body.Validate(new ValidationContext(body)).ToList();

    [Fact]
    public void TheAuthResponse_NeverCarriesTheRefreshToken_WhateverTheServiceReturned()
    {
        var user = new UserDto(Guid.NewGuid(), "Ada", "Lovelace", "ada@example.com", "dark", "en", true, false);
        var dto = new AuthResponseDto("jwt", "secret-refresh-token", 900, user, DateTime.UtcNow.AddDays(30), Guid.NewGuid());

        var json = JsonSerializer.Serialize(dto.ToContract(), Api);

        json.Should().NotContain("secret-refresh-token").And.NotContain("refreshCookieExpiresAt");
        json.Should().Contain("\"accessToken\":\"jwt\"").And.Contain("\"expiresIn\":900");
        json.Should().Contain("\"theme\":\"dark\"").And.Contain("\"language\":\"en\"");
    }

    [Fact]
    public void TheProfileAndTheSettings_KeepTheirLowerCaseWireValues()
    {
        var profile = new UserProfileDto(Guid.NewGuid(), "Ada", "Lovelace", "ada@example.com", "system", "fr", DateTime.UtcNow, null, null, true);

        JsonSerializer.Serialize(profile.ToContract(), Api).Should().Contain("\"theme\":\"system\"").And.Contain("\"language\":\"fr\"");
        JsonSerializer.Serialize(new UserSettingsDto("light", "en").ToContract(), Api)
            .Should().Contain("\"theme\":\"light\"").And.Contain("\"language\":\"en\"");
    }

    [Fact]
    public void TheSettingsBody_IsHandedToTheServiceAsTheStoredStrings()
    {
        var request = Read<UserSettings>("""{"theme":"dark","language":"en"}""").ToApplication();

        (request.Theme, request.Language).Should().Be(("dark", "en"));
    }

    [Theory]
    [InlineData("""{"theme":"blue","language":"fr"}""")]
    [InlineData("""{"theme":"dark","language":"de"}""")]
    public void ASettingsBody_OutsideTheContract_DoesNotReadAtAll(string json)
    {
        var read = () => Read<UserSettings>(json);

        read.Should().Throw<JsonException>();
    }

    [Fact]
    public void ASettingsBody_WithAnIntegerOutsideTheEnum_IsRefusedByTheValidation()
    {
        var body = Read<UserSettings>("""{"theme":7,"language":0}""");

        Validate(body).Should().ContainSingle().Which.MemberNames.Should().Contain(nameof(UserSettings.Theme));
    }

    [Fact]
    public void TheApiKeyBody_DefaultsToReadWrite_AndKeepsTheDurationAsAnInteger()
    {
        var omitted = Read<CreateApiKeyRequest>("""{"name":"k"}""").ToApplication();
        var year = Read<CreateApiKeyRequest>("""{"name":"k","scope":"ReadOnly","expiresInDays":365}""").ToApplication();
        var never = Read<CreateApiKeyRequest>("""{"name":"k","expiresInDays":null}""").ToApplication();

        (omitted.Scope, omitted.ExpiresInDays).Should().Be(("ReadWrite", null));
        (year.Scope, year.ExpiresInDays).Should().Be(("ReadOnly", 365));
        never.ExpiresInDays.Should().BeNull();
    }

    [Theory]
    [InlineData(45)]
    [InlineData(0)]
    [InlineData(-30)]
    [InlineData(366)]
    public void ADurationOutsideTheChoices_ReachesTheService_WhichRefusesIt(int days)
    {
        var request = Read<CreateApiKeyRequest>($$"""{"name":"k","expiresInDays":{{days}}}""").ToApplication();

        request.ExpiresInDays.Should().Be(days);
    }

    [Fact]
    public void AnEmptyApiKeyName_IsRefusedByTheValidation()
    {
        Validate(Read<CreateApiKeyRequest>("""{"name":""}""")).Should().ContainSingle();
        Validate(Read<CreateApiKeyRequest>("""{"name":"ok","scope":"ReadOnly"}""")).Should().BeEmpty();
    }

    [Fact]
    public void TheApiKeyResponses_KeepTheScopeNames()
    {
        var created = new CreateApiKeyResponseDto(Guid.NewGuid(), "k", "hf_key", "hf_", "ReadOnly", DateTime.UtcNow, null);
        var listed = new HouseFlow.Application.DTOs.ApiKeyDto(Guid.NewGuid(), "k", "hf_", "ReadWrite", DateTime.UtcNow, null, null);

        JsonSerializer.Serialize(created.ToContract(), Api).Should().Contain("\"scope\":\"ReadOnly\"");
        JsonSerializer.Serialize(listed.ToContract(), Api).Should().Contain("\"scope\":\"ReadWrite\"");
    }

    [Fact]
    public void TheOAuthScopes_KeepTheirWireValues_BothWays()
    {
        var authorization = new OAuthAuthorizationDto("id", "client", "Claude", ["claude.ai"], ["houses:read", "houses:write"], DateTime.UtcNow);
        var body = Read<GrantOAuthAuthorizationRequest>(
            """{"clientId":"c","scopes":["houses:write","houses:read"],"redirectUri":"https://claude.ai/cb"}""");

        JsonSerializer.Serialize(authorization.ToContract(), Api).Should().Contain("\"scopes\":[\"houses:read\",\"houses:write\"]");
        body.Scopes.ToWire().Should().Equal("houses:write", "houses:read");
    }

    [Fact]
    public void AnUnknownOAuthScope_DoesNotReadAtAll_AndAnIntegerOutsideTheEnumIsRefusedByTheValidation()
    {
        var unknown = () => Read<GrantOAuthAuthorizationRequest>("""{"clientId":"c","scopes":["houses:admin"],"redirectUri":"u"}""");
        var outside = Read<GrantOAuthAuthorizationRequest>("""{"clientId":"c","scopes":[9],"redirectUri":"u"}""");

        unknown.Should().Throw<JsonException>();
        Validate(outside).Should().ContainSingle();
    }
}
