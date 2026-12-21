using HouseFlow.Web.Api.Generated;
using HouseFlow.Web.Auth;

namespace HouseFlow.Web.Api;

/// <summary>DI registration of the clients generated from specs/openapi.yaml (Api/Generated, #553).</summary>
public static class GeneratedApiClients
{
    /// <summary>Named HttpClient of the generated clients: same pipeline as "api", rooted at /api/v1/.</summary>
    public const string HttpClientName = "api-v1";

    /// <summary>
    /// The generated operations are relative to the server URL of the contract (<c>…/api/v1</c>, trailing slash required):
    /// the clients get their own HttpClient, behind the same <see cref="AuthMessageHandler"/> (bearer token, cookies, session
    /// refresh on 401, retry of idempotent calls) as the one of <see cref="ApiService"/>.
    /// </summary>
    public static IServiceCollection AddGeneratedApiClients(this IServiceCollection services, string apiBaseUrl)
    {
        var root = new Uri(new Uri(apiBaseUrl), "/api/v1/");
        services.AddHttpClient(HttpClientName, client => client.BaseAddress = root)
            .AddHttpMessageHandler<AuthMessageHandler>();

        services.AddScoped<IAuthClient>(sp => new AuthClient(Http(sp)));
        services.AddScoped<IHousesClient>(sp => new HousesClient(Http(sp)));
        services.AddScoped<IDevicesClient>(sp => new DevicesClient(Http(sp)));
        services.AddScoped<IMaintenancesClient>(sp => new MaintenancesClient(Http(sp)));
        services.AddScoped<IInterventionsClient>(sp => new InterventionsClient(Http(sp)));
        services.AddScoped<IMembersClient>(sp => new MembersClient(Http(sp)));
        services.AddScoped<IInvitationsClient>(sp => new InvitationsClient(Http(sp)));
        services.AddScoped<IUsersClient>(sp => new UsersClient(Http(sp)));
        services.AddScoped<IAdminClient>(sp => new AdminClient(Http(sp)));
        services.AddScoped<IApiKeysClient>(sp => new ApiKeysClient(Http(sp)));
        services.AddScoped<IOAuthClient>(sp => new OAuthClient(Http(sp)));
        return services;
    }

    private static HttpClient Http(IServiceProvider sp) =>
        sp.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName);
}
