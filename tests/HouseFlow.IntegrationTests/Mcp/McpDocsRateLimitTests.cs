using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.API.Configuration;
using HouseFlow.API.Mcp;
using HouseFlow.Application.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HouseFlow.IntegrationTests.Mcp;

/// <summary>
/// Rate limiting of the MCP documentation server (#396), on the real endpoint mapping (<c>MapHouseFlowMcp</c>) behind the
/// real HTTP edge. The Aspire-hosted API of the other tests runs in Development, where rate limiting is off — hence an
/// in-process host configured as the Azure environments are (same approach as <c>HttpEdgeTests</c>).
/// </summary>
public class McpDocsRateLimitTests
{
    private sealed class Host : IAsyncDisposable
    {
        private readonly WebApplication _app;
        public HttpClient Client { get; }

        private Host(WebApplication app, HttpClient client)
        {
            _app = app;
            Client = client;
        }

        public static async Task<Host> StartAsync()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = Environments.Production,
                ContentRootPath = AppContext.BaseDirectory
            });
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddCors();
            builder.Services.AddHouseFlowHttpEdge(rateLimiting: true);
            builder.Services.AddHouseFlowMcp();

            var app = builder.Build();
            app.UseHouseFlowHttpEdge(rateLimiting: true);
            app.UseHouseFlowMcpDocsAnonymous();
            app.MapHouseFlowMcp();
            await app.StartAsync();

            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
            return new Host(app, new HttpClient { BaseAddress = new Uri(address) });
        }

        public Task<HttpResponseMessage> ListToolsAsync(string clientIp)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/mcp-docs")
            {
                Content = new StringContent("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}""", Encoding.UTF8, "application/json")
            };
            request.Headers.Accept.ParseAdd("application/json");
            request.Headers.Accept.ParseAdd("text/event-stream");
            // The test client connects from loopback, a trusted proxy by default: it plays the ingress.
            request.Headers.Add("X-Forwarded-For", clientIp);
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
    public async Task The61stRequestOfAMinute_Is429_WithRetryAfter_AndOtherClientsAreNotAffected()
    {
        await using var host = await Host.StartAsync();
        var first = await host.ListToolsAsync("198.51.100.20");
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        (await first.Content.ReadAsStringAsync()).Should().Contain("list_operations").And.NotContain("list_houses");
        for (var i = 1; i < 60; i++)
            (await host.ListToolsAsync("198.51.100.20")).StatusCode.Should().Be(HttpStatusCode.OK, $"request {i + 1} of the minute");

        var rejected = await host.ListToolsAsync("198.51.100.20");

        rejected.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        rejected.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        using var body = JsonDocument.Parse(await rejected.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("code").GetString().Should().Be(ErrorCodes.RateLimited);
        rejected.Headers.RetryAfter?.Delta.Should().BeGreaterThan(TimeSpan.Zero);
        body.RootElement.GetProperty("retryAfter").GetInt32().Should().BePositive();

        (await host.ListToolsAsync("198.51.100.21")).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
