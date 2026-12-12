using PostHog.Config;

namespace HouseFlow.API.Analytics;

/// <summary>
/// Server-side product analytics (issue #451). On only when <c>PostHog:ProjectToken</c> is set, and it is set by the
/// production deployment alone (<c>TF_VAR_posthog_project_token</c> on the prod jobs of <c>pipeline.yml</c>): previews,
/// preprod, local development and tests have no token, so they get <see cref="NullProductEventSink"/> and send nothing.
/// There is no "is this production?" test in the code to get wrong.
/// </summary>
public static class ProductAnalyticsSetup
{
    public const string DefaultHost = "https://eu.i.posthog.com";

    /// <summary>The public project key of PostHog (<c>phc_...</c>), the same as the frontend's.</summary>
    public static bool IsProjectToken(string? token) => token is not null && token.StartsWith("phc_", StringComparison.Ordinal) && token.Length > 4;

    public static IServiceCollection AddProductAnalytics(this IServiceCollection services, IConfiguration configuration)
    {
        var token = configuration["PostHog:ProjectToken"]?.Trim();
        var enabled = IsProjectToken(token);

        if (enabled)
        {
            var host = configuration["PostHog:Host"];
            var hostUrl = Uri.TryCreate(host, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? uri : new Uri(DefaultHost);

            services.AddPostHog(builder => builder.PostConfigure(options =>
            {
                options.ProjectToken = token!;
                options.HostUrl = hostUrl;
                // The SDK would capture unhandled exceptions with their message and trace: never.
                options.CaptureUnhandledExceptions = false;
            }));
            services.AddSingleton<IProductEventSink, PostHogProductEventSink>();
        }
        else
        {
            services.AddSingleton<IProductEventSink, NullProductEventSink>();
        }

        services.AddHostedService<ProductAnalyticsStartupLog>();
        return services;
    }
}

/// <summary>One Information line at startup: whether the server-side events are sent (never the token).</summary>
public sealed class ProductAnalyticsStartupLog(IProductEventSink sink, ILogger<ProductAnalyticsStartupLog> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Server-side product analytics: {State}",
            sink is NullProductEventSink ? "off (no PostHog project token)" : "on (PostHog)");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
