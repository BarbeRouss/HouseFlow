using System.Net;
using FluentAssertions;
using HouseFlow.API.Configuration;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HouseFlow.IntegrationTests.Authorization;

/// <summary>
/// Authenticated by default (#542): the fallback policy itself, on routes added in a throwaway host — an
/// endpoint without attribute must answer 401, the proof that the fallback is active. The real API is
/// checked in <see cref="PublicRoutesTests"/>.
/// </summary>
public class FallbackPolicyTests
{
    // ---------------------------------------------------------------- the policy, in a throwaway host

    private static async Task<(WebApplication App, HttpClient Client)> StartAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
            ContentRootPath = AppContext.BaseDirectory
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        builder.Services.AddHouseFlowAuthorization();

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/no-attribute", () => "executed");
        app.MapGet("/public", () => "executed").AllowAnonymous();
        app.MapGet("/explicit", () => "executed").RequireAuthorization();
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return (app, new HttpClient { BaseAddress = new Uri(address) });
    }

    [Fact]
    public async Task RouteWithoutAnyAttribute_AnswersA401ToAnAnonymousCaller()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;
        using var __ = client;

        var response = await client.GetAsync("/no-attribute");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("executed");
    }

    [Fact]
    public async Task AllowAnonymousRoute_StillRunsAnonymously_AndAnExplicitAuthorizeStillAnswers401()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;
        using var __ = client;

        (await client.GetAsync("/public")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/explicit")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task UnknownRoute_AnonymousCaller_Gets401NotA404()
    {
        // Side effect of the fallback policy, accepted: it does not reveal which routes exist.
        var (app, client) = await StartAsync();
        await using var _ = app;
        using var __ = client;

        (await client.GetAsync("/this-route-does-not-exist")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
