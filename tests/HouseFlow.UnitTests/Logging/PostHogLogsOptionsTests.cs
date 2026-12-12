using FluentAssertions;
using HouseFlow.API.Logging;
using Microsoft.Extensions.Configuration;

namespace HouseFlow.UnitTests.Logging;

public class PostHogLogsOptionsTests
{
    private const string Key = "phc_AbC123SecretLookingKey";
    private const string Endpoint = "https://eu.i.posthog.com/i/v1/logs";

    private static IConfiguration Config(params (string Name, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => KeyValuePair.Create(v.Name, v.Value)))
            .Build();

    [Fact]
    public void Nothing_configured_disables_the_export_without_a_warning()
    {
        var enabled = PostHogLogsOptions.TryCreate(Config(), out var options, out var warning);

        enabled.Should().BeFalse();
        options.Should().BeNull();
        warning.Should().BeNull();
    }

    [Fact]
    public void Empty_values_disable_the_export_without_a_warning()
    {
        // Emptying the variables on the Container App is how the export is switched off.
        var enabled = PostHogLogsOptions.TryCreate(
            Config(("PostHog:LogsEndpoint", ""), ("PostHog:ProjectToken", " ")), out _, out var warning);

        enabled.Should().BeFalse();
        warning.Should().BeNull();
    }

    [Fact]
    public void Key_without_endpoint_disables_the_export_without_a_warning()
    {
        // The key alone is what the MCP usage events need (#451): it must not make the log export noisy.
        var enabled = PostHogLogsOptions.TryCreate(Config(("PostHog:ProjectToken", Key)), out var options, out var warning);

        enabled.Should().BeFalse();
        options.Should().BeNull();
        warning.Should().BeNull();
    }

    [Fact]
    public void Complete_configuration_enables_the_export()
    {
        var enabled = PostHogLogsOptions.TryCreate(
            Config(("PostHog:LogsEndpoint", Endpoint), ("PostHog:ProjectToken", Key), ("PostHog:Environment", "prod")),
            out var options, out var warning);

        enabled.Should().BeTrue();
        warning.Should().BeNull();
        options!.Endpoint.Should().Be(new Uri(Endpoint));
        options.ProjectKey.Should().Be(Key);
        options.Environment.Should().Be("prod");
    }

    [Theory]
    [InlineData(Endpoint, null)]                     // endpoint without key
    [InlineData("not a url", Key)]                   // malformed endpoint
    [InlineData("/i/v1/logs", Key)]                  // relative endpoint
    [InlineData("http://eu.i.posthog.com/i/v1/logs", Key)] // clear text
    [InlineData(Endpoint, "sk_not_a_project_key")]   // not a phc_ key
    [InlineData(Endpoint, "phc_bad key\r\nX: 1")]    // header injection attempt
    public void Invalid_configuration_disables_the_export_with_a_warning_that_never_quotes_the_key(string? endpoint, string? key)
    {
        var enabled = PostHogLogsOptions.TryCreate(
            Config(("PostHog:LogsEndpoint", endpoint), ("PostHog:ProjectToken", key)), out var options, out var warning);

        enabled.Should().BeFalse();
        options.Should().BeNull();
        warning.Should().NotBeNullOrWhiteSpace();
        if (!string.IsNullOrEmpty(key)) warning.Should().NotContain(key);
    }

    [Fact]
    public void Missing_environment_is_labelled_unknown_rather_than_guessed()
    {
        PostHogLogsOptions.TryCreate(
            Config(("PostHog:LogsEndpoint", Endpoint), ("PostHog:ProjectToken", Key)), out var options, out _);

        options!.Environment.Should().Be("unknown");
    }
}
