using FluentAssertions;
using HouseFlow.Web;
using HouseFlow.Web.Rules;
using HouseFlow.Web.Services;
using Microsoft.JSInterop;

namespace HouseFlow.UnitTests.Web;

/// <summary>
/// Product analytics (#439): PostHog starts only after an acceptance, only with a configured key, and a refusal
/// or a withdrawal stops it. The browser is replaced by a fake that records every JS call.
/// </summary>
public class AnalyticsServiceTests
{
    private const string Key = "phc_TestKey123";
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    private static AppConfig Config(string? key) => new() { ApiBaseUrl = "https://api.test", PostHogKey = key };

    private static AnalyticsService Service(FakeBrowser browser, string? key = Key, DateTimeOffset? now = null) =>
        new(browser, Config(key), () => now ?? Now);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-key")]
    public async Task Without_a_valid_key_nothing_exists(string? key)
    {
        var browser = new FakeBrowser();
        var analytics = Service(browser, key);

        await analytics.InitializeAsync();
        await analytics.AcceptAsync();
        analytics.Reopen();

        analytics.Enabled.Should().BeFalse();
        analytics.BannerVisible.Should().BeFalse();
        browser.Calls.Should().BeEmpty("no key means no tracker, no banner and not even a storage read");
    }

    [Fact]
    public async Task Before_any_choice_the_banner_shows_and_no_script_is_loaded()
    {
        var browser = new FakeBrowser();
        var analytics = Service(browser);

        await analytics.InitializeAsync();

        analytics.BannerVisible.Should().BeTrue();
        analytics.Choice.Should().Be(AnalyticsChoice.None);
        browser.Imports.Should().BeEmpty();
        browser.ModuleCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task Accepting_starts_posthog_with_the_key_and_stores_the_choice()
    {
        var browser = new FakeBrowser();
        var analytics = Service(browser);
        await analytics.InitializeAsync();

        await analytics.AcceptAsync();

        analytics.BannerVisible.Should().BeFalse();
        analytics.Running.Should().BeTrue();
        browser.Imports.Should().Equal("./js/analytics.js");
        browser.ModuleCalls.Should().Equal($"start({Key})");
        AnalyticsConsentRules.Read(browser.Storage[AnalyticsConsentRules.StorageKey], Now).Should().Be(AnalyticsChoice.Accepted);
    }

    [Fact]
    public async Task Refusing_never_loads_posthog_and_stores_the_refusal()
    {
        var browser = new FakeBrowser();
        var analytics = Service(browser);
        await analytics.InitializeAsync();

        await analytics.RefuseAsync();

        analytics.BannerVisible.Should().BeFalse();
        analytics.Running.Should().BeFalse();
        browser.Imports.Should().BeEmpty();
        browser.ModuleCalls.Should().BeEmpty();
        AnalyticsConsentRules.Read(browser.Storage[AnalyticsConsentRules.StorageKey], Now).Should().Be(AnalyticsChoice.Refused);
    }

    [Fact]
    public async Task A_stored_acceptance_starts_posthog_at_startup_without_the_banner()
    {
        var browser = new FakeBrowser();
        browser.Storage[AnalyticsConsentRules.StorageKey] = AnalyticsConsentRules.Serialize(AnalyticsChoice.Accepted, Now.AddDays(-10));
        var analytics = Service(browser);

        await analytics.InitializeAsync();

        analytics.BannerVisible.Should().BeFalse();
        browser.ModuleCalls.Should().Equal($"start({Key})");
    }

    [Fact]
    public async Task A_stored_refusal_keeps_posthog_off_without_the_banner()
    {
        var browser = new FakeBrowser();
        browser.Storage[AnalyticsConsentRules.StorageKey] = AnalyticsConsentRules.Serialize(AnalyticsChoice.Refused, Now.AddDays(-10));
        var analytics = Service(browser);

        await analytics.InitializeAsync();

        analytics.BannerVisible.Should().BeFalse();
        browser.Imports.Should().BeEmpty();
    }

    [Fact]
    public async Task An_expired_choice_asks_again_and_loads_nothing()
    {
        var browser = new FakeBrowser();
        browser.Storage[AnalyticsConsentRules.StorageKey] = AnalyticsConsentRules.Serialize(AnalyticsChoice.Accepted, Now.AddDays(-183));
        var analytics = Service(browser);

        await analytics.InitializeAsync();

        analytics.BannerVisible.Should().BeTrue();
        browser.Imports.Should().BeEmpty();
    }

    [Fact]
    public async Task Withdrawing_stops_posthog_at_once()
    {
        var browser = new FakeBrowser();
        var analytics = Service(browser);
        await analytics.InitializeAsync();
        await analytics.AcceptAsync();
        browser.ModuleCalls.Clear();

        analytics.Reopen();
        analytics.BannerVisible.Should().BeTrue("« Gérer mes cookies » reopens the banner");
        await analytics.RefuseAsync();

        browser.ModuleCalls.Should().Equal("stop()");
        analytics.Running.Should().BeFalse();
        analytics.BannerVisible.Should().BeFalse();
        AnalyticsConsentRules.Read(browser.Storage[AnalyticsConsentRules.StorageKey], Now).Should().Be(AnalyticsChoice.Refused);
    }

    [Fact]
    public async Task Withdrawing_after_a_reload_stops_the_posthog_started_at_boot()
    {
        var browser = new FakeBrowser();
        browser.Storage[AnalyticsConsentRules.StorageKey] = AnalyticsConsentRules.Serialize(AnalyticsChoice.Accepted, Now.AddDays(-1));
        var analytics = Service(browser);
        await analytics.InitializeAsync();
        browser.ModuleCalls.Clear();

        analytics.Reopen();
        await analytics.RefuseAsync();

        browser.ModuleCalls.Should().Equal("stop()");
    }

    [Fact]
    public async Task Reopening_the_banner_without_changing_the_choice_keeps_it()
    {
        var browser = new FakeBrowser();
        var analytics = Service(browser);
        await analytics.InitializeAsync();
        await analytics.RefuseAsync();

        analytics.Reopen();
        analytics.BannerVisible.Should().BeTrue();
        await analytics.AcceptAsync();

        analytics.Running.Should().BeTrue();
        browser.ModuleCalls.Should().Equal($"start({Key})");
    }

    [Fact]
    public async Task A_blocked_script_never_breaks_the_app()
    {
        var browser = new FakeBrowser { FailImport = true };
        var analytics = Service(browser);
        await analytics.InitializeAsync();

        var accept = async () => await analytics.AcceptAsync();

        await accept.Should().NotThrowAsync();
        analytics.Running.Should().BeFalse();
        analytics.BannerVisible.Should().BeFalse();
    }

    /// <summary>Records every browser call: localStorage reads/writes, module imports, calls on the imported module.</summary>
    private sealed class FakeBrowser : IJSRuntime
    {
        public Dictionary<string, string> Storage { get; } = new();
        public List<string> Calls { get; } = new();
        public List<string> Imports { get; } = new();
        public List<string> ModuleCalls { get; } = new();
        public bool FailImport { get; init; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            Calls.Add(identifier);
            args ??= Array.Empty<object?>();
            switch (identifier)
            {
                case "localStorage.getItem":
                    return new ValueTask<TValue>((TValue)(object?)Storage.GetValueOrDefault((string)args[0]!)!);
                case "localStorage.setItem":
                    Storage[(string)args[0]!] = (string)args[1]!;
                    return new ValueTask<TValue>(default(TValue)!);
                case "import":
                    if (FailImport) throw new JSException("blocked");
                    Imports.Add((string)args[0]!);
                    return new ValueTask<TValue>((TValue)(object)new FakeModule(this));
                default:
                    throw new InvalidOperationException($"Unexpected JS call {identifier}");
            }
        }
    }

    private sealed class FakeModule : IJSObjectReference
    {
        private readonly FakeBrowser _browser;
        public FakeModule(FakeBrowser browser) => _browser = browser;

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            _browser.ModuleCalls.Add($"{identifier}({string.Join(", ", args ?? Array.Empty<object?>())})");
            return new ValueTask<TValue>(default(TValue)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
