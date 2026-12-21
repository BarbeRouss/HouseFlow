using HouseFlow.Web.Api.Generated;
using HouseFlow.Web.Auth;

namespace HouseFlow.Web.Api;

/// <summary>
/// The wire values of the contract enums that the UI handles as plain strings ("light", "fr", "houses:read", "up_to_date"...)
/// and the bridges between the enums the contract repeats: the generated client types each value list (UserTheme, OAuthScope,
/// MaintenanceStatus...), and the contract declares inline subsets of a list under one enum per schema (UserTheme,
/// UserProfileTheme, UserSettingsTheme; MaintenanceStatus, DueDateStatus, MaintenanceWithStatusStatus...). The pages work on
/// the common enum (<see cref="ToStatus(MaintenanceWithStatusStatus)"/>...) and read the wire value through <c>Wire()</c>.
/// Explicit mappings, not reflection: they stay valid once trimmed.
/// </summary>
public static class ContractValues
{
    // ---------- Maintenance status (CSS classes status-{x}, translation keys, data-status) ----------
    public static string Wire(this MaintenanceStatus status) => status switch
    {
        MaintenanceStatus.Overdue => "overdue",
        MaintenanceStatus.Pending => "pending",
        MaintenanceStatus.To_fill => "to_fill",
        MaintenanceStatus.Up_to_date => "up_to_date",
        MaintenanceStatus.No_period => "no_period",
        _ => "none",
    };

    public static MaintenanceStatus ToStatus(this MaintenanceWithStatusStatus status) => status switch
    {
        MaintenanceWithStatusStatus.Overdue => MaintenanceStatus.Overdue,
        MaintenanceWithStatusStatus.Pending => MaintenanceStatus.Pending,
        MaintenanceWithStatusStatus.To_fill => MaintenanceStatus.To_fill,
        MaintenanceWithStatusStatus.No_period => MaintenanceStatus.No_period,
        _ => MaintenanceStatus.Up_to_date,
    };

    public static MaintenanceStatus ToStatus(this DueDateStatus status) => status switch
    {
        DueDateStatus.Overdue => MaintenanceStatus.Overdue,
        DueDateStatus.Pending => MaintenanceStatus.Pending,
        DueDateStatus.To_fill => MaintenanceStatus.To_fill,
        _ => MaintenanceStatus.Up_to_date,
    };

    public static MaintenanceStatus ToStatus(this MaintenancePreviewResultStatus status) => status switch
    {
        MaintenancePreviewResultStatus.Overdue => MaintenanceStatus.Overdue,
        MaintenancePreviewResultStatus.Pending => MaintenanceStatus.Pending,
        MaintenancePreviewResultStatus.To_fill => MaintenanceStatus.To_fill,
        _ => MaintenanceStatus.Up_to_date,
    };

    /// <summary>The state of a maintenance from its wire value (unknown = <c>none</c>).</summary>
    public static MaintenanceStatus ToMaintenanceStatus(string? wire) => wire switch
    {
        "overdue" => MaintenanceStatus.Overdue,
        "pending" => MaintenanceStatus.Pending,
        "to_fill" => MaintenanceStatus.To_fill,
        "up_to_date" => MaintenanceStatus.Up_to_date,
        "no_period" => MaintenanceStatus.No_period,
        _ => MaintenanceStatus.None,
    };

    // ---------- Schedule mode ----------
    public static string Wire(this ScheduleMode mode) => mode == ScheduleMode.FixedDate ? "FixedDate" : "AfterLastTime";

    public static ScheduleMode ToScheduleMode(string? wire) => wire == "FixedDate" ? ScheduleMode.FixedDate : ScheduleMode.AfterLastTime;

    public static ScheduleMode ToMode(this MaintenanceScheduleMode mode) =>
        mode == MaintenanceScheduleMode.FixedDate ? ScheduleMode.FixedDate : ScheduleMode.AfterLastTime;

    public static ScheduleMode ToMode(this DueDateScheduleMode mode) =>
        mode == DueDateScheduleMode.FixedDate ? ScheduleMode.FixedDate : ScheduleMode.AfterLastTime;

    // ---------- House colours (palette order of specs/ux/README.md) ----------
    /// <summary>The house colours, in palette / rotation order.</summary>
    public static readonly IReadOnlyList<HouseColorKey> HouseColors =
        [HouseColorKey.Indigo, HouseColorKey.Orange, HouseColorKey.Green, HouseColorKey.Sky, HouseColorKey.Yellow, HouseColorKey.Pink];

    /// <summary>The value of <c>data-house-color</c> and of the colour classes.</summary>
    public static string Wire(this HouseColorKey color) => color switch
    {
        HouseColorKey.Orange => "orange",
        HouseColorKey.Green => "green",
        HouseColorKey.Sky => "sky",
        HouseColorKey.Yellow => "yellow",
        HouseColorKey.Pink => "pink",
        _ => "indigo",
    };

    // ---------- House roles ----------
    public static string Wire(this HouseRole role) => role switch
    {
        HouseRole.CollaboratorRW => "CollaboratorRW",
        HouseRole.CollaboratorRO => "CollaboratorRO",
        HouseRole.Tenant => "Tenant",
        _ => "Owner",
    };

    /// <summary>The role from its wire value (the owner's <c>userRole</c> of a summary is a string); null when unknown.</summary>
    public static HouseRole? ToHouseRole(string? wire) => wire switch
    {
        "Owner" => HouseRole.Owner,
        "CollaboratorRW" => HouseRole.CollaboratorRW,
        "CollaboratorRO" => HouseRole.CollaboratorRO,
        "Tenant" => HouseRole.Tenant,
        _ => null,
    };

    // ---------- Invitations ----------
    public static InvitationStatus ToStatus(this InvitationInfoStatus status) => status switch
    {
        InvitationInfoStatus.Accepted => InvitationStatus.Accepted,
        InvitationInfoStatus.Expired => InvitationStatus.Expired,
        InvitationInfoStatus.Revoked => InvitationStatus.Revoked,
        InvitationInfoStatus.Declined => InvitationStatus.Declined,
        _ => InvitationStatus.Pending,
    };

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
