using HouseFlow.Web.Api.Generated;
using HouseFlow.Web.Auth;

namespace HouseFlow.Web.Api;

/// <summary>
/// The wire values of the contract enums that the UI handles as plain strings ("light", "fr", "houses:read"...): the
/// generated client types them (UserTheme, OAuthScope...), and the contract repeats the same value list under one enum per
/// schema (UserTheme, UserProfileTheme, UserSettingsTheme). Explicit mappings, not reflection: they stay valid once trimmed.
/// </summary>
public static class ContractValues
{
    // ---------- Theme / language ----------
    public static string Wire(this UserTheme theme) => theme switch
    {
        UserTheme.Light => "light",
        UserTheme.Dark => "dark",
        _ => "system",
    };

    public static string Wire(this UserLanguage language) => language == UserLanguage.En ? "en" : "fr";

    /// <summary>The theme of <c>PUT /users/settings</c> from its wire value (unknown = system, the contract default).</summary>
    public static UserSettingsTheme ToSettingsTheme(string? wire) => wire switch
    {
        "light" => UserSettingsTheme.Light,
        "dark" => UserSettingsTheme.Dark,
        _ => UserSettingsTheme.System,
    };

    /// <summary>The language of <c>PUT /users/settings</c> from its wire value (unknown = fr, the contract default).</summary>
    public static UserSettingsLanguage ToSettingsLanguage(string? wire) =>
        wire == "en" ? UserSettingsLanguage.En : UserSettingsLanguage.Fr;

    // ---------- API keys ----------
    public const string ScopeReadOnly = "ReadOnly";
    public const string ScopeReadWrite = "ReadWrite";

    public static string Wire(this ApiKeyDtoScope scope) => scope == ApiKeyDtoScope.ReadOnly ? ScopeReadOnly : ScopeReadWrite;

    public static string Wire(this CreateApiKeyResponseScope scope) => scope == CreateApiKeyResponseScope.ReadOnly ? ScopeReadOnly : ScopeReadWrite;

    public static CreateApiKeyRequestScope ToRequestScope(string? wire) =>
        wire == ScopeReadOnly ? CreateApiKeyRequestScope.ReadOnly : CreateApiKeyRequestScope.ReadWrite;

    /// <summary>30, 90 or 365 (the contract's closed list); null = never expires.</summary>
    public static CreateApiKeyRequestExpiresInDays? ToExpiresInDays(int? days) => days switch
    {
        30 => CreateApiKeyRequestExpiresInDays._30,
        90 => CreateApiKeyRequestExpiresInDays._90,
        365 => CreateApiKeyRequestExpiresInDays._365,
        null => null,
        _ => throw new ArgumentOutOfRangeException(nameof(days), days, "The contract allows 30, 90 or 365 days."),
    };

    // ---------- OAuth scopes (see Auth/OAuthScopes for the catalogue keys) ----------
    public static string Wire(this OAuthScope scope) => scope switch
    {
        OAuthScope.HousesRead => OAuthScopes.HousesRead,
        OAuthScope.HousesWrite => OAuthScopes.HousesWrite,
        _ => throw new ArgumentOutOfRangeException(nameof(scope), scope, "Unknown OAuth scope."),
    };

    public static OAuthScope ToOAuthScope(string wire) => wire switch
    {
        OAuthScopes.HousesRead => OAuthScope.HousesRead,
        OAuthScopes.HousesWrite => OAuthScope.HousesWrite,
        _ => throw new ArgumentOutOfRangeException(nameof(wire), wire, "Unknown OAuth scope."),
    };

    public static List<string> Wire(this IEnumerable<OAuthScope> scopes) => scopes.Select(Wire).ToList();
}
