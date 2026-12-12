using System.Net;
using System.Text;
using FluentAssertions;
using HouseFlow.API.Analytics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;
using PostHog;

namespace HouseFlow.UnitTests.Mcp;

/// <summary>#451: which sink is registered, and what the PostHog SDK really puts on the wire (no network: a fake HTTP handler).</summary>
public class ProductAnalyticsSetupTests
{
    private static ServiceProvider Build(Dictionary<string, string?> settings, HttpMessageHandler? handler = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddProductAnalytics(configuration);
        if (handler is not null)
            services.ConfigureHttpClientDefaults(b => b.ConfigurePrimaryHttpMessageHandler(() => handler));
        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-project-token")]
    [InlineData("phx_personal_api_key_must_not_be_used")]
    [InlineData("phc_")]
    public void WithoutAValidProjectToken_NothingIsSent(string? token)
    {
        using var provider = Build(new() { ["PostHog:ProjectToken"] = token });

        provider.GetRequiredService<IProductEventSink>().Should().BeOfType<NullProductEventSink>();
        provider.GetService<IPostHogClient>().Should().BeNull("no client, so no background loop and no connection");
    }

    [Fact]
    public void WithAProjectToken_PostHogIsUsed()
    {
        using var provider = Build(new() { ["PostHog:ProjectToken"] = "phc_testtoken123" });

        provider.GetRequiredService<IProductEventSink>().Should().BeOfType<PostHogProductEventSink>();
    }

    [Fact]
    public async Task TheStartupLog_SaysWhetherTheEventsAreSent_WithoutTheToken()
    {
        var messages = new List<string>();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider>(new ListLoggerProvider(messages));
        services.AddProductAnalytics(configuration);
        await using var provider = services.BuildServiceProvider();

        foreach (var hosted in provider.GetServices<IHostedService>()) await hosted.StartAsync(default);

        messages.Should().ContainSingle().Which.Should().Contain("off");
    }

    [Fact]
    public async Task TheEvent_LeavesToTheEuHost_AsAnAnonymousEventWithTypedValues_AndNoIp()
    {
        var handler = new CapturingHandler();
        await using var provider = Build(new() { ["PostHog:ProjectToken"] = "phc_testtoken123" }, handler);
        var sink = provider.GetRequiredService<IProductEventSink>();

        sink.Enqueue("$mcp_tool_call", "ses_0123456789abcdef0123456789abcdef", new Dictionary<string, object>
        {
            ["$mcp_source"] = "posthog_mcp_analytics",
            ["$mcp_is_error"] = false,
            ["$mcp_duration_ms"] = 182L,
            ["$mcp_parameter_names"] = new[] { "houseId" },
            ["$process_person_profile"] = false,
            ["$geoip_disable"] = true
        }, DateTimeOffset.Parse("2026-12-12T10:00:00Z"));
        await provider.GetRequiredService<IPostHogClient>().FlushAsync();

        handler.Requests.Should().NotBeEmpty();
        handler.Requests.Should().OnlyContain(r => r.Uri.Host == "eu.i.posthog.com");
        var body = string.Join("\n", handler.Requests.Select(r => r.Body));
        body.Should().Contain("\"$mcp_is_error\":false").And.Contain("\"$mcp_duration_ms\":182")
            .And.Contain("\"$process_person_profile\":false").And.Contain("\"$geoip_disable\":true")
            .And.Contain("\"$mcp_parameter_names\":[\"houseId\"]").And.Contain("ses_0123456789abcdef0123456789abcdef");
        body.Should().NotContain("$ip").And.NotContain("\"email\"");
    }

    [Fact]
    public async Task APostHogInError_NeverBreaksTheCaller()
    {
        var handler = new CapturingHandler { Status = HttpStatusCode.InternalServerError };
        await using var provider = Build(new() { ["PostHog:ProjectToken"] = "phc_testtoken123" }, handler);
        var sink = provider.GetRequiredService<IProductEventSink>();

        var act = () => sink.Enqueue("$mcp_tool_call", "ses_1", new Dictionary<string, object> { ["$mcp_is_error"] = false });

        act.Should().NotThrow();
        var flush = async () => await provider.GetRequiredService<IPostHogClient>().FlushAsync();
        await flush.Should().NotThrowAsync();
    }

    private sealed record Seen(Uri Uri, string Body);

    private sealed class CapturingHandler : HttpMessageHandler
    {
        private readonly List<Seen> _requests = [];
        public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;
        public IReadOnlyList<Seen> Requests { get { lock (_requests) return [.. _requests]; } }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await ReadAsync(request.Content, cancellationToken);
            lock (_requests) _requests.Add(new Seen(request.RequestUri!, body));
            return new HttpResponseMessage(Status) { Content = new StringContent("{\"status\":1}", Encoding.UTF8, "application/json") };
        }

        private static async Task<string> ReadAsync(HttpContent content, CancellationToken cancellationToken)
        {
            await using var stream = await content.ReadAsStreamAsync(cancellationToken);
            Stream readable = content.Headers.ContentEncoding.Contains("gzip") ? new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress) : stream;
            using var reader = new StreamReader(readable, Encoding.UTF8);
            return await reader.ReadToEndAsync(cancellationToken);
        }
    }

    private sealed class ListLoggerProvider(List<string> messages) : Microsoft.Extensions.Logging.ILoggerProvider
    {
        public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoryName) => new ListLogger(messages);
        public void Dispose() { }

        private sealed class ListLogger(List<string> messages) : Microsoft.Extensions.Logging.ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
            public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state,
                Exception? exception, Func<TState, Exception?, string> formatter) => messages.Add(formatter(state, exception));
        }
    }
}
