using System.Net;
using System.Text.RegularExpressions;
using FluentAssertions;
using HouseFlow.API.Configuration;
using HouseFlow.API.Middleware;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HouseFlow.UnitTests.Http;

/// <summary>
/// <c>HouseFlow-Api-Version</c> (ADR-003 §5, #425): the value is the one of <c>info.version</c> in
/// <c>specs/openapi.yaml</c>, and the middleware sets it on every response under <c>/api/v1</c>, errors
/// included, in the order of the real pipeline (before <see cref="HttpEdge.UseHouseFlowHttpEdge"/>).
/// </summary>
public class ApiVersionHeaderTests
{
    [Fact]
    public void ApiContractVersion_EqualsTheInfoVersionOfTheSpec()
    {
        // One bump touches two files (specs/openapi.yaml and ApiContract.Version): this test fails if only one moved.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "specs", "openapi.yaml")))
            dir = dir.Parent;
        dir.Should().NotBeNull("specs/openapi.yaml must be found by walking up from the test binaries");

        // `info.version` is the only `  version:` line (two spaces) of the contract.
        var match = Regex.Match(File.ReadAllText(Path.Combine(dir!.FullName, "specs", "openapi.yaml")),
            @"^  version:\s*['""]?(?<v>[^'""\s]+)['""]?\s*$", RegexOptions.Multiline);

        match.Success.Should().BeTrue("specs/openapi.yaml has an info.version");
        ApiContract.Version.Should().Be(match.Groups["v"].Value,
            "ApiContract.Version and info.version of specs/openapi.yaml move together (ADR-003 §5)");
    }

    [Fact]
    public async Task ResponsesUnderApiV1_CarryTheVersion_ErrorsIncluded()
    {
        await using var host = await VersionHost.StartAsync();

        foreach (var (path, status) in new[]
                 {
                     ("/api/v1/ok", HttpStatusCode.OK),
                     ("/api/v1/unauthorized", HttpStatusCode.Unauthorized), // bare status, body written by UseStatusCodePages
                     ("/api/v1/missing", HttpStatusCode.NotFound),          // no route at all
                     ("/api/v1/boom", HttpStatusCode.InternalServerError)   // handler that clears the response
                 })
        {
            var response = await host.Client.GetAsync(path);

            response.StatusCode.Should().Be(status, path);
            response.Headers.GetValues(ApiContract.VersionHeader).Should().ContainSingle().Which.Should().Be(ApiContract.Version, path);
        }
    }

    [Fact]
    public async Task RateLimitedResponse_CarriesTheVersion()
    {
        await using var host = await VersionHost.StartAsync();
        HttpResponseMessage response = null!;

        for (var i = 0; i < 6; i++) // 5 permits per minute on the credentials policy
            response = await host.Client.GetAsync("/api/v1/limited");

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Headers.GetValues(ApiContract.VersionHeader).Should().ContainSingle().Which.Should().Be(ApiContract.Version);
    }

    [Theory]
    [InlineData("/connect/token")]
    [InlineData("/.well-known/openid-configuration")]
    [InlineData("/mcp")]
    [InlineData("/health")]
    [InlineData("/api/v10/ok")] // another prefix, not a segment of /api/v1
    public async Task RoutesOutsideTheContract_AreNotTouched(string path)
    {
        await using var host = await VersionHost.StartAsync();

        var response = await host.Client.GetAsync(path);

        response.Headers.Contains(ApiContract.VersionHeader).Should().BeFalse(path);
    }

    private sealed class VersionHost : IAsyncDisposable
    {
        private readonly WebApplication _app;
        public HttpClient Client { get; }

        private VersionHost(WebApplication app, HttpClient client)
        {
            _app = app;
            Client = client;
        }

        public static async Task<VersionHost> StartAsync()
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

            var app = builder.Build();
            // Same order as Program.cs: the version middleware, then the edge (status code pages, rate limiter).
            app.UseExceptionHandler(handler => handler.Run(context =>
            {
                context.Response.Clear();
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                return Task.CompletedTask;
            }));
            app.UseMiddleware<ApiVersionHeaderMiddleware>();
            app.UseHouseFlowHttpEdge(rateLimiting: true);
            app.MapGet("/api/v1/ok", () => "ok");
            app.MapGet("/api/v1/unauthorized", () => Results.StatusCode(StatusCodes.Status401Unauthorized));
            app.MapGet("/api/v1/boom", () => { throw new InvalidOperationException("boom"); });
            app.MapGet("/api/v1/limited", () => "ok").RequireRateLimiting(RateLimitPolicies.Credentials);
            app.MapGet("/api/v10/ok", () => "ok");
            app.MapGet("/connect/token", () => "ok");
            app.MapGet("/.well-known/openid-configuration", () => "ok");
            app.MapGet("/mcp", () => "ok");
            app.MapGet("/health", () => "ok");
            await app.StartAsync();

            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
            return new VersionHost(app, new HttpClient { BaseAddress = new Uri(address) });
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await _app.DisposeAsync();
        }
    }
}
