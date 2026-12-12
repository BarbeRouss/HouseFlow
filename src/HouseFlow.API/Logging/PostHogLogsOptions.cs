using System.Diagnostics.CodeAnalysis;

namespace HouseFlow.API.Logging;

/// <summary>
/// Configuration section <c>PostHog</c> for the export of the API logs to PostHog Logs over OTLP (issue #450).
/// <code>
/// PostHog__LogsEndpoint=https://eu.i.posthog.com/i/v1/logs
/// PostHog__ProjectKey=phc_...        (the PUBLIC project key, not a secret)
/// PostHog__Environment=prod
/// </code>
/// Set by Terraform on the production Container App only (<c>posthog_logs_enabled</c>, instances/prod.tfvars). Absent
/// everywhere else (previews, preprod, dev, tests): nothing is exported. Emptying the endpoint or the key on the
/// Container App switches the export off with no code change; the console sink (Log Analytics) is never touched.
/// </summary>
public sealed record PostHogLogsOptions(Uri Endpoint, string ProjectKey, string Environment)
{
    public const string SectionName = "PostHog";

    private const string KeyPrefix = "phc_";
    private const string DefaultEnvironment = "unknown";

    /// <summary>
    /// Reads and validates the section. Never throws: the API must start whatever the configuration says.
    /// <list type="bullet">
    /// <item>Nothing configured: returns <c>false</c> with no warning (the normal case outside production).</item>
    /// <item>Half-configured or invalid: returns <c>false</c> with a <paramref name="warning"/> — which never quotes the key.</item>
    /// </list>
    /// </summary>
    public static bool TryCreate(
        IConfiguration configuration,
        [NotNullWhen(true)] out PostHogLogsOptions? options,
        out string? warning)
    {
        options = null;
        warning = null;

        var section = configuration.GetSection(SectionName);
        var endpoint = section["LogsEndpoint"]?.Trim();
        var key = section["ProjectKey"]?.Trim();

        if (string.IsNullOrEmpty(endpoint) && string.IsNullOrEmpty(key))
            return false;

        if (string.IsNullOrEmpty(endpoint) || string.IsNullOrEmpty(key))
        {
            warning = "PostHog logs export disabled: PostHog:LogsEndpoint and PostHog:ProjectKey must both be set.";
            return false;
        }

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            warning = "PostHog logs export disabled: PostHog:LogsEndpoint must be an absolute https URL.";
            return false;
        }

        // The key travels in an HTTP header: refuse anything that is not a plain public project key.
        if (!key.StartsWith(KeyPrefix, StringComparison.Ordinal) || key.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
        {
            warning = "PostHog logs export disabled: PostHog:ProjectKey is not a PostHog project key (phc_...).";
            return false;
        }

        var environment = section["Environment"]?.Trim();
        options = new PostHogLogsOptions(uri, key, string.IsNullOrEmpty(environment) ? DefaultEnvironment : environment);
        return true;
    }
}
