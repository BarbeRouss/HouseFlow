using Serilog;
using Serilog.Configuration;
using Serilog.Debugging;
using Serilog.Events;
using Serilog.Sinks.OpenTelemetry;

namespace HouseFlow.API.Logging;

/// <summary>
/// Serilog configuration of the API (composition root). Two destinations:
/// <list type="bullet">
/// <item>the console, asynchronous, always on — Azure Container Apps forwards it to Log Analytics, the reference for
/// diagnosing Azure;</item>
/// <item>PostHog Logs over OTLP (issue #450), only when <see cref="PostHogLogsOptions"/> is configured (production):
/// batched and asynchronous, behind <see cref="SensitivePropertyScrubber"/>. A PostHog that is down or slow never
/// blocks a request: the sink queues and sends in the background, and a failed batch is dropped and reported to the
/// console through <see cref="SelfLog"/>.</item>
/// </list>
/// Both share the same minimum level and overrides, because the overrides apply before the sinks.
/// </summary>
public static class LoggingSetup
{
    /// <summary>Caps the memory held by the export queue when PostHog is unreachable (events beyond it are dropped).</summary>
    private const int ExportQueueLimit = 10_000;

    /// <summary>Console-only logger, live before the host (and its configuration) exists: startup errors reach the console.</summary>
    public static Serilog.Core.Logger CreateBootstrapLogger() => ConfigureConsole(new LoggerConfiguration()).CreateLogger();

    /// <summary>
    /// Configures the host logger: console, plus the PostHog export when configured. An invalid configuration disables
    /// the export and is reported through <paramref name="onWarning"/> — the API starts regardless.
    /// </summary>
    /// <param name="exporter">Replaces the OTLP sink (tests only).</param>
    public static LoggerConfiguration Configure(
        LoggerConfiguration logger,
        IConfiguration configuration,
        Action<string>? onWarning = null,
        Action<LoggerSinkConfiguration, PostHogLogsOptions>? exporter = null)
    {
        ConfigureConsole(logger);

        if (PostHogLogsOptions.TryCreate(configuration, out var options, out var warning))
        {
            logger.WriteTo.Sink(LoggerSinkConfiguration.Wrap(
                inner => new SensitivePropertyScrubber(inner),
                sinks => (exporter ?? AddOtlpExporter)(sinks, options)));
        }
        else if (warning is not null)
        {
            onWarning?.Invoke(warning);
        }

        return logger;
    }

    /// <summary>Failures of the sinks themselves (an export that cannot reach PostHog…) go to the console, hence to Log Analytics.</summary>
    public static void EnableSelfLog() => SelfLog.Enable(Console.Error);

    private static LoggerConfiguration ConfigureConsole(LoggerConfiguration logger) => logger
        .MinimumLevel.Information()
        .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
        .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
        .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Warning)
        .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Query", LogEventLevel.Error)
        // OpenIddict dumps every protocol request and response at Information level; it redacts codes
        // and tokens but not code_verifier, state or login_hint (an email). Warnings (token replay
        // detection…) carry identifiers only.
        .MinimumLevel.Override("OpenIddict", LogEventLevel.Warning)
        // « No XML encryptor configured » is expected and assumed: the key ring is stored unencrypted in the database
        // (ADR-005, issue #503). Only this emitter is raised, not the whole Microsoft.AspNetCore.DataProtection namespace.
        .MinimumLevel.Override("Microsoft.AspNetCore.DataProtection.KeyManagement.XmlKeyManager", LogEventLevel.Error)
        .Enrich.FromLogContext()
        .WriteTo.Async(a => a.Console());

    /// <summary>The real exporter: OTLP/HTTP protobuf to PostHog, authenticated with the public project key.</summary>
    public static void AddOtlpExporter(LoggerSinkConfiguration sinks, PostHogLogsOptions options) =>
        sinks.OpenTelemetry(
            sink =>
            {
                sink.Protocol = OtlpProtocol.HttpProtobuf;
                sink.LogsEndpoint = options.Endpoint.AbsoluteUri;
                sink.Headers = new Dictionary<string, string> { ["Authorization"] = $"Bearer {options.ProjectKey}" };
                sink.ResourceAttributes = new Dictionary<string, object>
                {
                    ["service.name"] = "houseflow-api",
                    ["deployment.environment.name"] = options.Environment
                };
                sink.BatchingOptions.QueueLimit = ExportQueueLimit;
            },
            // The OTEL_EXPORTER_OTLP_* environment variables must never redirect the export.
            ignoreEnvironment: true);
}
