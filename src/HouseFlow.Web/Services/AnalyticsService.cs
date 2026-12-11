using HouseFlow.Web.Rules;
using Microsoft.JSInterop;

namespace HouseFlow.Web.Services;

/// <summary>
/// Product analytics (#439, docs/architecture/adr-001-product-analytics-posthog.md): PostHog EU, loaded only
/// after the visitor accepted, and only when the runtime config carries a key (production).
/// </summary>
/// <remarks>
/// Nothing about PostHog is in index.html or in the app bundle: <c>js/analytics.js</c> is imported, and PostHog's
/// script injected by it, only once a valid "accepted" choice exists. A refusal (or no answer) never loads either.
/// The choice lives in localStorage (<see cref="AnalyticsConsentRules.StorageKey"/>) and expires after 6 months.
/// </remarks>
public sealed class AnalyticsService
{
    private readonly IJSRuntime _js;
    private readonly AppConfig _config;
    private readonly Func<DateTimeOffset> _now;
    private IJSObjectReference? _module;
    private bool _initialized;
    private bool _reopened;

    public AnalyticsService(IJSRuntime js, AppConfig config) : this(js, config, () => DateTimeOffset.UtcNow) { }

    public AnalyticsService(IJSRuntime js, AppConfig config, Func<DateTimeOffset> now)
    {
        _js = js;
        _config = config;
        _now = now;
    }

    /// <summary>False without a configured key: no banner, no « Gérer mes cookies » link, no tracker.</summary>
    public bool Enabled => _config.AnalyticsEnabled;

    public AnalyticsChoice Choice { get; private set; }

    /// <summary>True while PostHog is running (accepted and started).</summary>
    public bool Running { get; private set; }

    /// <summary>The banner shows until a valid choice is stored, or when the visitor reopens it from the footer.</summary>
    public bool BannerVisible => Enabled && _initialized && (Choice == AnalyticsChoice.None || _reopened);

    public event Action? OnChange;

    /// <summary>At startup: read the stored choice and, if it is a valid acceptance, start PostHog.</summary>
    public async Task InitializeAsync()
    {
        if (!Enabled || _initialized) return;

        string? stored = null;
        try { stored = await _js.InvokeAsync<string?>("localStorage.getItem", AnalyticsConsentRules.StorageKey); }
        catch { /* storage unavailable: treated as no choice, the banner asks (and nothing is stored) */ }

        Choice = AnalyticsConsentRules.Read(stored, _now());
        _initialized = true;
        if (Choice == AnalyticsChoice.Accepted) await StartAsync();
        OnChange?.Invoke();
    }

    public async Task AcceptAsync()
    {
        if (!Enabled) return;
        await StoreAsync(AnalyticsChoice.Accepted);
        await StartAsync();
        Close();
    }

    /// <summary>Refusal, or withdrawal of an earlier acceptance: PostHog stops immediately and its traces are removed.</summary>
    public async Task RefuseAsync()
    {
        if (!Enabled) return;
        var wasRunning = Running || Choice == AnalyticsChoice.Accepted;
        await StoreAsync(AnalyticsChoice.Refused);
        if (wasRunning) await StopAsync();
        Close();
    }

    /// <summary>« Gérer mes cookies »: show the banner again to change the choice.</summary>
    public void Reopen()
    {
        if (!Enabled || !_initialized) return;
        _reopened = true;
        OnChange?.Invoke();
    }

    private void Close()
    {
        _reopened = false;
        OnChange?.Invoke();
    }

    private async Task StoreAsync(AnalyticsChoice choice)
    {
        Choice = choice;
        try
        {
            await _js.InvokeVoidAsync("localStorage.setItem", AnalyticsConsentRules.StorageKey,
                AnalyticsConsentRules.Serialize(choice, _now()));
        }
        catch { /* storage unavailable: the choice only holds for this page view */ }
    }

    private async Task StartAsync()
    {
        try
        {
            _module ??= await _js.InvokeAsync<IJSObjectReference>("import", "./js/analytics.js");
            await _module.InvokeVoidAsync("start", _config.PostHogKey);
            Running = true;
        }
        catch (Exception ex) when (ex is JSException or InvalidOperationException or TaskCanceledException)
        {
            // Blocked script (ad blocker, offline): analytics are a nice-to-have, never break the app.
            Running = false;
        }
    }

    private async Task StopAsync()
    {
        try
        {
            _module ??= await _js.InvokeAsync<IJSObjectReference>("import", "./js/analytics.js");
            await _module.InvokeVoidAsync("stop");
        }
        catch (Exception ex) when (ex is JSException or InvalidOperationException or TaskCanceledException)
        {
            // Nothing left to stop if the module never loaded.
        }
        Running = false;
    }
}
