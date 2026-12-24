using System.Net;
using FluentAssertions;
using HouseFlow.API.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HouseFlow.IntegrationTests.Http;

/// <summary>
/// The host-name filter of the API edge (#542): <c>HttpEdge:AllowedHosts</c>, 400 on any other
/// <c>Host</c>, health probes exempt. In a dedicated in-process host, with the real
/// <see cref="HttpEdge.UseHouseFlowHttpEdge"/> pipeline.
/// </summary>
public class HostFilterTests
{
    private const string ApiHost = "api.example.test";

    private sealed class FilteredHost : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly HttpClient _client;

        private FilteredHost(WebApplication app, HttpClient client)
        {
            _app = app;
            _client = client;
        }

        public static async Task<FilteredHost> StartAsync(params string[] allowedHosts)
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = Environments.Production,
                ContentRootPath = AppContext.BaseDirectory
            });
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Configuration.AddInMemoryCollection(allowedHosts
                .Select((host, index) => KeyValuePair.Create<string, string?>($"HttpEdge:AllowedHosts:{index}", host)));
            builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins("https://www.houseflow.test")));
            builder.Services.AddHouseFlowHttpEdge(rateLimiting: false);

            var app = builder.Build();
            app.UseHouseFlowHttpEdge(rateLimiting: false);
            app.MapGet("/api/ping", () => "pong");
            app.MapGet("/alive", () => "alive");
            app.MapGet("/health", () => "healthy");
            app.MapGet("/health/jobs", () => "healthy");
            await app.StartAsync();

            var address = app.Services.GetRequiredService<IServer>().Features
                .Get<IServerAddressesFeature>()!.Addresses.First();
            return new FilteredHost(app, new HttpClient { BaseAddress = new Uri(address) });
        }

        /// <summary>A GET whose <c>Host</c> header is <paramref name="host"/> (the connection itself goes to loopback).</summary>
        public Task<HttpResponseMessage> GetAsync(string path, string host)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Host = host;
            return _client.SendAsync(request);
        }

        public async ValueTask DisposeAsync()
        {
            _client.Dispose();
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    [Fact]
    public async Task UnknownHost_Gets400ProblemDetails()
    {
        await using var host = await FilteredHost.StartAsync(ApiHost);

        var response = await host.GetAsync("/api/ping", "evil.test");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Theory]
    [InlineData("api.example.test")]
    [InlineData("API.Example.Test")]
    [InlineData("api.example.test:8443")]
    public async Task KnownHost_GetsTheNormalResponse(string hostHeader)
    {
        await using var host = await FilteredHost.StartAsync(ApiHost);

        var response = await host.GetAsync("/api/ping", hostHeader);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("pong");
    }

    [Theory]
    [InlineData("/alive", "10.0.0.5:8080")]
    [InlineData("/health", "localhost:8080")]
    [InlineData("/alive", "evil.test")]
    public async Task HealthProbes_PassWhateverTheHost(string path, string hostHeader)
    {
        // Azure Container Apps probes with the pod IP as Host, the homelab previews with localhost:8080.
        await using var host = await FilteredHost.StartAsync(ApiHost);

        var response = await host.GetAsync(path, hostHeader);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task OnlyTheExactProbePathsAreExempt()
    {
        await using var host = await FilteredHost.StartAsync(ApiHost);

        (await host.GetAsync("/alive/x", "evil.test")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // /health/jobs is called by the external probe on the API host, not by Azure: it is not exempt (#595).
        (await host.GetAsync("/health/jobs", "evil.test")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await host.GetAsync("/health/jobs", ApiHost)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await host.GetAsync("/api/ping?x=/alive", "evil.test")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task WildcardEntry_MatchesSubdomainsOnly()
    {
        await using var host = await FilteredHost.StartAsync("*.pr.example.test");

        (await host.GetAsync("/api/ping", "api-42.pr.example.test")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await host.GetAsync("/api/ping", "pr.example.test")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await host.GetAsync("/api/ping", "evilpr.example.test")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SeveralEntriesInOneValue_AreAllAccepted()
    {
        await using var host = await FilteredHost.StartAsync("localhost, 127.0.0.1");

        (await host.GetAsync("/api/ping", "localhost:5203")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await host.GetAsync("/api/ping", "127.0.0.1")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await host.GetAsync("/api/ping", ApiHost)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task WithoutConfiguration_NoHostIsRefused()
    {
        // An environment that has not configured the list keeps working (opt-in filter).
        await using var host = await FilteredHost.StartAsync();

        (await host.GetAsync("/api/ping", "anything.test")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("https://api.example.test")]
    [InlineData("api.example.test:8080")]
    [InlineData("api.example.test/path")]
    public void HttpEdgeOptions_AllowedHostsThatAreNotBareHostNames_FailFast(string value)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["HttpEdge:AllowedHosts:0"] = value })
            .Build();

        var build = () => HttpEdgeOptions.From(configuration);

        build.Should().Throw<InvalidOperationException>();
    }
}
