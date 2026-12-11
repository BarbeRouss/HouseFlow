using HouseFlow.Web.Rules;

namespace HouseFlow.Web;

/// <summary>Runtime configuration resolved at startup (see wwwroot/appsettings.json).</summary>
public sealed class AppConfig
{
    public required string ApiBaseUrl { get; init; }

    /// <summary>When true, the login page shows a one-click "demo login" button
    /// (demo@demo.com). Enabled on demo/preview/test environments via DEMO_MODE.</summary>
    public bool DemoMode { get; init; }

    /// <summary>Public PostHog project key (<c>phc_...</c>, #439). Written by the production deployment only
    /// (scripts/ci/write-runtime-config.sh); absent everywhere else.</summary>
    public string? PostHogKey { get; init; }

    /// <summary>Analytics (and therefore the cookie banner) exist only when a valid key is configured:
    /// no key, no tracker, nothing to consent to.</summary>
    public bool AnalyticsEnabled => AnalyticsConsentRules.IsValidKey(PostHogKey);
}
