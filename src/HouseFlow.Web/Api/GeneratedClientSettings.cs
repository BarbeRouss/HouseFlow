using System.Text.Json;
using System.Text.Json.Serialization;

namespace HouseFlow.Web.Api.Generated;

// Settings of the generated clients (Api/Generated/ApiClient.g.cs), through the hooks NSwag leaves in each client.
//
// ReadResponseAsString (Initialize): by default a client reads a typed response (the contract declares ErrorResponse for 400,
// 401, 409, 429...) straight from the stream and leaves GeneratedApiException.Response empty. The error mapping
// (ApiErrorMapper) works on that text — ProblemDetails `code` and `detail`, `retryAfter` of a 429 —, so every client keeps it.
// Bodies are small JSON documents.
//
// UpdateJsonSerializerSettings: NSwag puts a string-enum converter on each enum PROPERTY, not on an enum used as a list item
// (OAuthClientInfo.scopes is a List<OAuthScope>): without a converter « houses:read » does not deserialise. The converter
// reads the [JsonStringEnumMemberName] values of the contract (see src/Directory.Build.targets). A new list of enums in the
// contract makes GeneratedApiClientTests.EnumsUsedAsListItems_HaveAConverter fail until it is added here.
public partial class AuthClient
{
    partial void Initialize() => ReadResponseAsString = true;

    static partial void UpdateJsonSerializerSettings(JsonSerializerOptions settings) => ContractJson.Configure(settings);
}

public partial class HousesClient
{
    partial void Initialize() => ReadResponseAsString = true;

    static partial void UpdateJsonSerializerSettings(JsonSerializerOptions settings) => ContractJson.Configure(settings);
}

public partial class DevicesClient
{
    partial void Initialize() => ReadResponseAsString = true;

    static partial void UpdateJsonSerializerSettings(JsonSerializerOptions settings) => ContractJson.Configure(settings);
}

public partial class MaintenancesClient
{
    partial void Initialize() => ReadResponseAsString = true;

    static partial void UpdateJsonSerializerSettings(JsonSerializerOptions settings) => ContractJson.Configure(settings);
}

public partial class InterventionsClient
{
    partial void Initialize() => ReadResponseAsString = true;

    static partial void UpdateJsonSerializerSettings(JsonSerializerOptions settings) => ContractJson.Configure(settings);
}

public partial class MembersClient
{
    partial void Initialize() => ReadResponseAsString = true;

    static partial void UpdateJsonSerializerSettings(JsonSerializerOptions settings) => ContractJson.Configure(settings);
}

public partial class InvitationsClient
{
    partial void Initialize() => ReadResponseAsString = true;

    static partial void UpdateJsonSerializerSettings(JsonSerializerOptions settings) => ContractJson.Configure(settings);
}

public partial class ApiKeysClient
{
    partial void Initialize() => ReadResponseAsString = true;

    static partial void UpdateJsonSerializerSettings(JsonSerializerOptions settings) => ContractJson.Configure(settings);
}

public partial class OAuthClient
{
    partial void Initialize() => ReadResponseAsString = true;

    static partial void UpdateJsonSerializerSettings(JsonSerializerOptions settings) => ContractJson.Configure(settings);
}

public partial class UsersClient
{
    partial void Initialize() => ReadResponseAsString = true;

    static partial void UpdateJsonSerializerSettings(JsonSerializerOptions settings) => ContractJson.Configure(settings);
}

public partial class AdminClient
{
    partial void Initialize() => ReadResponseAsString = true;

    static partial void UpdateJsonSerializerSettings(JsonSerializerOptions settings) => ContractJson.Configure(settings);
}

internal static class ContractJson
{
    public static void Configure(JsonSerializerOptions settings) => settings.Converters.Add(new JsonStringEnumConverter<OAuthScope>());
}
