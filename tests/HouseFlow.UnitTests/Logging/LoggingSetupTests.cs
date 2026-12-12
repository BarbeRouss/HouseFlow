using FluentAssertions;
using HouseFlow.API.Logging;
using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Configuration;
using Serilog.Core;
using Serilog.Events;

namespace HouseFlow.UnitTests.Logging;

public class LoggingSetupTests
{
    private const string Key = "phc_AbC123SecretLookingKey";

    private static IConfiguration Config(params (string Name, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => KeyValuePair.Create(v.Name, v.Value)))
            .Build();

    private static readonly (string, string?)[] Complete =
    [
        ("PostHog:LogsEndpoint", "https://eu.i.posthog.com/i/v1/logs"),
        ("PostHog:ProjectToken", Key),
        ("PostHog:Environment", "prod")
    ];

    private sealed record Run(Logger Logger, List<LogEvent> Exported, List<PostHogLogsOptions> Registered, List<string> Warnings);

    // The OTLP sink is replaced by a collector: nothing here leaves the process.
    private static Run Build(IConfiguration configuration)
    {
        var exported = new List<LogEvent>();
        var registered = new List<PostHogLogsOptions>();
        var warnings = new List<string>();
        var logger = LoggingSetup
            .Configure(new LoggerConfiguration(), configuration, warnings.Add, (sinks, options) =>
            {
                registered.Add(options);
                sinks.Sink(new DelegateSink(exported.Add));
            })
            .CreateLogger();
        return new Run(logger, exported, registered, warnings);
    }

    private sealed class DelegateSink(Action<LogEvent> emit) : ILogEventSink
    {
        public void Emit(LogEvent logEvent) => emit(logEvent);
    }

    [Fact]
    public void Without_configuration_no_exporter_is_registered()
    {
        var run = Build(Config());

        run.Registered.Should().BeEmpty();
        run.Warnings.Should().BeEmpty();
        run.Logger.Information("Hello");
        run.Exported.Should().BeEmpty();
    }

    [Fact]
    public void With_configuration_the_exporter_is_registered_with_the_options()
    {
        var run = Build(Config(Complete));

        run.Registered.Should().ContainSingle().Which.Environment.Should().Be("prod");
        run.Warnings.Should().BeEmpty();
        run.Logger.Information("Hello {UserId}", "u-1");
        run.Exported.Should().ContainSingle();
    }

    [Fact]
    public void An_invalid_configuration_starts_without_export_and_warns_without_the_key()
    {
        var run = Build(Config(("PostHog:LogsEndpoint", "http://insecure.example"), ("PostHog:ProjectToken", Key)));

        run.Registered.Should().BeEmpty();
        run.Warnings.Should().ContainSingle().Which.Should().NotContain(Key);
        run.Logger.Information("Hello");
        run.Exported.Should().BeEmpty();
    }

    [Fact]
    public void Exported_events_go_through_the_scrubber()
    {
        var run = Build(Config(Complete));

        run.Logger.Information("Login {Email} {UserId}", "jane@example.com", "u-1");

        run.Exported.Single().Properties.Keys.Should().BeEquivalentTo("UserId");
    }

    [Fact]
    public void The_exporter_has_the_same_level_and_overrides_as_the_console()
    {
        var run = Build(Config(Complete));

        run.Logger.ForContext("SourceContext", "OpenIddict.Server").Information("Protocol request (can carry login_hint)");
        run.Logger.ForContext("SourceContext", "Microsoft.AspNetCore.Hosting").Information("Request starting");
        run.Logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Query").Warning("Slow query");
        run.Logger.Debug("Too verbose");
        run.Exported.Should().BeEmpty();

        run.Logger.ForContext("SourceContext", "OpenIddict.Server").Warning("Token replay detected");
        run.Logger.ForContext("SourceContext", "HouseFlow.Application.AuthService").Information("User logged in");
        run.Exported.Should().HaveCount(2);
    }
}

public class OtlpExporterTests
{
    private const string Key = "phc_AbC123SecretLookingKey";

    private static Serilog.Core.Logger Create(Uri endpoint) =>
        new LoggerConfiguration()
            .WriteTo.Sink(LoggerSinkConfiguration.Wrap(
                inner => new SensitivePropertyScrubber(inner),
                sinks => LoggingSetup.AddOtlpExporter(sinks, new PostHogLogsOptions(endpoint, Key, "prod"))))
            .CreateLogger();

    [Fact]
    public async Task Events_are_posted_to_the_logs_endpoint_with_the_key_the_resource_and_without_personal_data()
    {
        var port = GetFreePort();
        using var listener = new System.Net.HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        var received = new TaskCompletionSource<(string Path, string? Authorization, byte[] Body)>();
        _ = Task.Run(async () =>
        {
            var context = await listener.GetContextAsync();
            using var buffer = new MemoryStream();
            await context.Request.InputStream.CopyToAsync(buffer);
            context.Response.StatusCode = 200;
            context.Response.Close();
            received.TrySetResult((context.Request.Url!.AbsolutePath, context.Request.Headers["Authorization"], buffer.ToArray()));
        });

        var logger = Create(new Uri($"http://127.0.0.1:{port}/i/v1/logs"));
        logger.Information("User {UserId} logged in with {Email} from {IpAddress}", "u-1", "jane@example.com", "203.0.113.42");
        logger.Dispose(); // flushes the last batch

        var request = await received.Task.WaitAsync(TimeSpan.FromSeconds(20));
        request.Path.Should().Be("/i/v1/logs");
        request.Authorization.Should().Be($"Bearer {Key}");
        var body = System.Text.Encoding.UTF8.GetString(request.Body);
        body.Should().Contain("houseflow-api").And.Contain("deployment.environment.name").And.Contain("prod").And.Contain("u-1");
        body.Should().NotContain("jane@example.com").And.NotContain("203.0.113.42");
    }

    [Fact]
    public void An_unreachable_endpoint_never_blocks_the_caller()
    {
        // Nothing listens on that port: every send fails, the caller must not notice.
        var logger = Create(new Uri($"http://127.0.0.1:{GetFreePort()}/i/v1/logs"));

        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < 1000; i++) logger.Information("Event {UserId}", i);
        watch.Stop();

        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));
    }

    private static int GetFreePort()
    {
        var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        probe.Start();
        var port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }
}
