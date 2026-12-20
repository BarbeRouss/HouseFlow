using System.Net;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.API.Authentication;
using HouseFlow.API.Configuration;
using HouseFlow.Application.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using IPNetwork = System.Net.IPNetwork;

namespace HouseFlow.IntegrationTests.Http;

/// <summary>
/// The API's HTTP edge (<see cref="HttpEdge"/>) in process, as configured for the Azure
/// environments: trusted ingress, rate-limiting policies, ProblemDetails 429 with CORS headers,
/// Secure cookie and HSTS. The Aspire-hosted API of the other integration tests runs in
/// Development, where rate limiting is off — hence a dedicated host here.
/// </summary>
public class HttpEdgeTests
{
    private const string Origin = "https://www.houseflow.test";

    // ---------------------------------------------------------------- forwarded headers

    private static async Task<HttpContext> ThroughForwardedHeadersAsync(
        string remoteIp, string forwardedFor, string forwardedProto, HttpEdgeOptions? edge = null)
    {
        var options = new ForwardedHeadersOptions();
        HttpEdge.ConfigureForwardedHeaders(options, edge);
        var middleware = new ForwardedHeadersMiddleware(_ => Task.CompletedTask, NullLoggerFactory.Instance, Options.Create(options));

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(remoteIp);
        context.Request.Scheme = "http";
        context.Request.Headers["X-Forwarded-For"] = forwardedFor;
        context.Request.Headers["X-Forwarded-Proto"] = forwardedProto;
        await middleware.Invoke(context);
        return context;
    }

    [Fact]
    public async Task ForwardedHeaders_FromTheContainerAppsIngress_GiveTheRealClientIpAndScheme()
    {
        // As observed in production: the ingress connects from an IPv4-mapped IPv6 address of
        // 100.64.0.0/10. Only the entry it appended (the right-most) is consumed.
        var context = await ThroughForwardedHeadersAsync("::ffff:100.100.0.181", "203.0.113.66, 87.64.119.99", "https");

        context.Connection.RemoteIpAddress!.ToString().Should().Be("87.64.119.99");
        context.Request.IsHttps.Should().BeTrue();
    }

    [Fact]
    public async Task ForwardedHeaders_FromAnUntrustedPeer_AreIgnored()
    {
        var context = await ThroughForwardedHeadersAsync("198.51.100.20", "87.64.119.99", "https");

        context.Connection.RemoteIpAddress!.ToString().Should().Be("198.51.100.20");
        context.Request.IsHttps.Should().BeFalse();
    }

    // The homelab previews (issue #351): client → Traefik of the homelab → Traefik of the LXC → API.
    // The API sees the LXC Traefik (an address of the Docker `previews` network) as its peer, and
    // X-Forwarded-For carries "<client>, <Traefik of the homelab>".
    private static HttpEdgeOptions PreviewEdge() => HttpEdgeOptions.From(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["HttpEdge:TrustedProxyNetworks:0"] = "172.20.0.0/16,192.168.150.1",
            ["HttpEdge:ForwardLimit"] = "2"
        })
        .Build());

    [Fact]
    public void HttpEdgeOptions_WithoutConfiguration_KeepTheAzureDefaults()
    {
        var edge = HttpEdgeOptions.From(new ConfigurationBuilder().Build());

        edge.ForwardLimit.Should().Be(1);
        edge.ResolveTrustedProxyNetworks().Should().BeEquivalentTo(
            new[] { IPNetwork.Parse("100.64.0.0/10") });
    }

    [Fact]
    public void HttpEdgeOptions_Configured_ReplaceTheDefaults_AndAcceptListsAndSingleAddresses()
    {
        var edge = PreviewEdge();

        edge.ForwardLimit.Should().Be(2);
        edge.ResolveTrustedProxyNetworks().Should().BeEquivalentTo(new[]
        {
            IPNetwork.Parse("172.20.0.0/16"),
            IPNetwork.Parse("192.168.150.1/32")
        });
    }

    [Theory]
    [InlineData("HttpEdge:TrustedProxyNetworks:0", "not-an-address")]
    [InlineData("HttpEdge:TrustedProxyNetworks:0", "172.20.0.0/99")]
    [InlineData("HttpEdge:ForwardLimit", "0")]
    public void HttpEdgeOptions_InvalidValue_FailsFast(string key, string value)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [key] = value })
            .Build();

        var build = () => HttpEdgeOptions.From(configuration);

        build.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task ForwardedHeaders_Defaults_StillStopAfterOneHop()
    {
        // Same request as the preview below, with the Azure defaults: the Docker peer is not
        // a trusted proxy, nothing is believed.
        var context = await ThroughForwardedHeadersAsync("172.20.0.5", "203.0.113.7, 192.168.150.1", "https");

        context.Connection.RemoteIpAddress!.ToString().Should().Be("172.20.0.5");
        context.Request.IsHttps.Should().BeFalse();
    }

    [Fact]
    public async Task ForwardedHeaders_Preview_GiveTheRealClientIpAndSchemeAcrossTwoProxies()
    {
        var context = await ThroughForwardedHeadersAsync(
            "172.20.0.5", "203.0.113.7, 192.168.150.1", "https", PreviewEdge());

        context.Connection.RemoteIpAddress!.ToString().Should().Be("203.0.113.7");
        context.Request.IsHttps.Should().BeTrue();
    }

    [Fact]
    public async Task ForwardedHeaders_Preview_DoNotBelieveAnEntryForgedByTheClient()
    {
        // The client sent "X-Forwarded-For: 198.51.100.99"; each proxy appended its peer.
        var context = await ThroughForwardedHeadersAsync(
            "172.20.0.5", "198.51.100.99, 203.0.113.7, 192.168.150.1", "https", PreviewEdge());

        context.Connection.RemoteIpAddress!.ToString().Should().Be("203.0.113.7");
    }

    [Fact]
    public async Task ForwardedHeaders_Preview_FromAnUntrustedPeer_AreIgnored()
    {
        // Something that reached the API without going through the LXC's Traefik.
        var context = await ThroughForwardedHeadersAsync(
            "198.51.100.20", "203.0.113.7, 192.168.150.1", "https", PreviewEdge());

        context.Connection.RemoteIpAddress!.ToString().Should().Be("198.51.100.20");
        context.Request.IsHttps.Should().BeFalse();
    }

    [Theory]
    [InlineData("87.64.119.99", "87.64.119.99")]
    [InlineData("::ffff:87.64.119.99", "87.64.119.99")]
    [InlineData("2001:db8:85a3:8d3:1319:8a2e:370:7348", "2001:db8:85a3:8d3::/64")]
    public void RateLimitPartition_IsTheIPv4AddressOrTheIPv6Slash64(string address, string expected) =>
        HttpEdge.ClientPartitionKey(IPAddress.Parse(address)).Should().Be(expected);

    // ---------------------------------------------------------------- rate limiting (in a real host)

    private sealed class EdgeHost : IAsyncDisposable
    {
        private readonly WebApplication _app;
        public HttpClient Client { get; }

        private EdgeHost(WebApplication app, HttpClient client)
        {
            _app = app;
            Client = client;
        }

        public static async Task<EdgeHost> StartAsync()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = Environments.Production,
                ContentRootPath = AppContext.BaseDirectory
            });
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
                .WithOrigins(Origin).AllowCredentials().WithExposedHeaders("Retry-After")));
            builder.Services.AddHouseFlowHttpEdge(rateLimiting: true);

            var app = builder.Build();
            app.UseHouseFlowHttpEdge(rateLimiting: true);
            app.MapPost("/login", () => "ok").RequireRateLimiting(RateLimitPolicies.Credentials);
            app.MapPost("/refresh", () => "ok").RequireRateLimiting(RateLimitPolicies.Session);
            app.MapPost("/connect/token", () => "ok").RequireRateLimiting(RateLimitPolicies.Token);
            app.MapPost("/connect/register", () => "ok").RequireRateLimiting(RateLimitPolicies.ClientRegistration);
            await app.StartAsync();

            var address = app.Services.GetRequiredService<IServer>().Features
                .Get<IServerAddressesFeature>()!.Addresses.First();
            return new EdgeHost(app, new HttpClient { BaseAddress = new Uri(address) });
        }

        public Task<HttpResponseMessage> PostAsync(string path, string? clientIp = null, bool viaHttps = false)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, path);
            request.Headers.Add("Origin", Origin);
            // The test client connects from loopback, a trusted proxy by default: it plays the ingress.
            if (clientIp != null) request.Headers.Add("X-Forwarded-For", clientIp);
            if (viaHttps) request.Headers.Add("X-Forwarded-Proto", "https");
            return Client.SendAsync(request);
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    [Fact]
    public async Task CredentialsLimit_Returns429ProblemDetails_WithRetryAfterAndCorsHeaders()
    {
        await using var host = await EdgeHost.StartAsync();
        for (var i = 0; i < 5; i++)
            (await host.PostAsync("/login", "198.51.100.1")).StatusCode.Should().Be(HttpStatusCode.OK);

        var rejected = await host.PostAsync("/login", "198.51.100.1");

        rejected.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        rejected.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        using var body = JsonDocument.Parse(await rejected.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("code").GetString().Should().Be(ErrorCodes.RateLimited);
        var retryAfter = rejected.Headers.RetryAfter?.Delta;
        retryAfter.Should().NotBeNull().And.BeGreaterThan(TimeSpan.Zero);
        body.RootElement.GetProperty("retryAfter").GetInt32().Should().Be((int)retryAfter!.Value.TotalSeconds,
            "the body repeats Retry-After for clients that cannot read the header");
        // CORS runs before the limiter: without this header the browser sees a network error.
        rejected.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle(Origin);
    }

    [Fact]
    public async Task BodyOverOneMegabyte_Returns413ProblemDetails_WithCorsHeaders_AndSmallerOnesPass()
    {
        await using var host = await EdgeHost.StartAsync();

        async Task<HttpResponseMessage> Post(int bytes, string ip)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/refresh") { Content = new ByteArrayContent(new byte[bytes]) };
            request.Headers.Add("Origin", Origin);
            request.Headers.Add("X-Forwarded-For", ip);
            return await host.Client.SendAsync(request);
        }

        var rejected = await Post(1_048_577, "198.51.100.40");
        rejected.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        rejected.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        rejected.Headers.GetValues("Access-Control-Allow-Origin").Should().ContainSingle(Origin);

        (await Post(1_048_576, "198.51.100.41")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SessionRefresh_HasItsOwnGenerousLimit_IndependentOfTheCredentialsOne()
    {
        await using var host = await EdgeHost.StartAsync();
        for (var i = 0; i < 6; i++) await host.PostAsync("/login", "198.51.100.2");

        // A dozen page loads in a minute — each one refreshes the session — stay fine even once
        // the login limit of the same client is exhausted.
        for (var i = 0; i < 12; i++)
            (await host.PostAsync("/refresh", "198.51.100.2")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task RateLimits_ArePerRealClient_NotPerProxy()
    {
        await using var host = await EdgeHost.StartAsync();
        for (var i = 0; i < 6; i++) await host.PostAsync("/login", "198.51.100.3");

        (await host.PostAsync("/login", "198.51.100.4")).StatusCode
            .Should().Be(HttpStatusCode.OK, "another client behind the same ingress has its own bucket");
    }

    [Theory]
    [InlineData("/connect/token", 30)]
    [InlineData("/connect/register", 5)]
    public async Task OAuthEndpoints_HaveTheirOwnLimits(string path, int permitsPerMinute)
    {
        await using var host = await EdgeHost.StartAsync();
        for (var i = 0; i < permitsPerMinute; i++)
            (await host.PostAsync(path, "198.51.100.6")).StatusCode.Should().Be(HttpStatusCode.OK);

        var rejected = await host.PostAsync(path, "198.51.100.6");

        rejected.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await host.PostAsync(path, "198.51.100.7")).StatusCode
            .Should().Be(HttpStatusCode.OK, "another client behind the same ingress has its own bucket");
    }

    [Fact]
    public async Task HttpsThroughTheIngress_GetsHsts_OutsideDevelopment()
    {
        await using var host = await EdgeHost.StartAsync();

        var response = await host.PostAsync("/refresh", "198.51.100.5", viaHttps: true);

        response.Headers.Contains("Strict-Transport-Security").Should().BeTrue();
    }

    // ---------------------------------------------------------------- refresh cookie

    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "HouseFlow.API";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static CookieOptions CookieOverHttp(string environment)
    {
        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection()
                .AddSingleton<IHostEnvironment>(new FakeEnvironment(environment))
                .BuildServiceProvider()
        };
        context.Request.Scheme = "http";
        return RefreshTokenCookie.Options(context.Request, SameSiteMode.Lax, expires: null);
    }

    [Fact]
    public void RefreshCookie_IsSecureOutsideDevelopment_WhateverTheDetectedScheme()
    {
        CookieOverHttp(Environments.Production).Secure.Should().BeTrue();
        CookieOverHttp(Environments.Staging).Secure.Should().BeTrue();
        CookieOverHttp(Environments.Development).Secure.Should().BeFalse("plain HTTP on localhost in development");
    }
}
