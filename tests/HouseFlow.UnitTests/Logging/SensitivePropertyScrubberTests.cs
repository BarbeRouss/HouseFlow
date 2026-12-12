using FluentAssertions;
using HouseFlow.API.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace HouseFlow.UnitTests.Logging;

public class SensitivePropertyScrubberTests
{
    internal sealed class CollectingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];
        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }

    private static (ILogger Logger, CollectingSink Sink) Create()
    {
        var sink = new CollectingSink();
        var logger = new LoggerConfiguration()
            .WriteTo.Sink(new SensitivePropertyScrubber(sink))
            .CreateLogger();
        return (logger, sink);
    }

    [Theory]
    [InlineData("Email")]
    [InlineData("UserEmail")]
    [InlineData("IpAddress")]
    [InlineData("ClientIp")]
    [InlineData("RemoteIP")]
    [InlineData("client_ip")]
    [InlineData("RefreshToken")]
    [InlineData("Password")]
    [InlineData("Authorization")]
    [InlineData("Cookie")]
    [InlineData("ClientSecret")]
    [InlineData("ApiKey")]
    [InlineData("PhoneNumber")]
    [InlineData("Address")]
    public void Risky_names_are_sensitive(string name) =>
        SensitivePropertyScrubber.IsSensitiveName(name).Should().BeTrue();

    [Theory]
    [InlineData("UserId")]
    [InlineData("FamilyId")]
    [InlineData("ClientId")]
    [InlineData("AuthorizationId")]
    [InlineData("Prefix")]
    [InlineData("ApiKeyPrefix")]
    [InlineData("RefreshTokenCount")]
    [InlineData("SourceContext")]
    [InlineData("RequestPath")]
    [InlineData("Description")] // contains "ip" without being the word
    [InlineData("Recipient")]
    public void Identifiers_and_counters_are_kept(string name) =>
        SensitivePropertyScrubber.IsSensitiveName(name).Should().BeFalse();

    [Fact]
    public void Sensitive_properties_are_removed_and_the_rendered_message_does_not_carry_their_value()
    {
        var (logger, sink) = Create();

        logger.Information(
            "Login of {Email} from {IpAddress} (user {UserId}) with {RefreshToken}",
            "jane@example.com", "203.0.113.42", "u-1", "tok-123");

        var scrubbed = sink.Events.Single();
        scrubbed.Properties.Keys.Should().BeEquivalentTo("UserId");
        var rendered = scrubbed.RenderMessage();
        rendered.Should().Contain("u-1");
        rendered.Should().NotContain("jane@example.com").And.NotContain("203.0.113.42").And.NotContain("tok-123");
    }

    [Fact]
    public void Emails_hidden_in_a_value_or_the_template_are_masked()
    {
        var (logger, sink) = Create();

        logger.Warning("Unexpected input {Input} for bob@example.com", "contact: alice@example.com");

        var scrubbed = sink.Events.Single();
        scrubbed.RenderMessage().Should().NotContain("@");
        ((ScalarValue)scrubbed.Properties["Input"]).Value.Should().Be("contact: [redacted]");
    }

    [Fact]
    public void Ip_addresses_hidden_in_a_value_are_masked()
    {
        var (logger, sink) = Create();

        logger.Warning("Upstream said {Detail}", "refused 203.0.113.42 on port 443");

        ((ScalarValue)sink.Events.Single().Properties["Detail"]).Value.Should().Be("refused [redacted] on port 443");
    }

    [Fact]
    public void Nested_sensitive_fields_are_removed()
    {
        var (logger, sink) = Create();

        logger.Information("Request {@Request}", new { UserId = "u-1", Email = "jane@example.com" });

        var request = (StructureValue)sink.Events.Single().Properties["Request"];
        request.Properties.Select(p => p.Name).Should().BeEquivalentTo("UserId");
    }

    [Fact]
    public void The_exception_is_replaced_by_its_type_and_stack_trace_so_its_message_cannot_leak()
    {
        var (logger, sink) = Create();
        Exception captured;
        try { throw new InvalidOperationException("duplicate key (Email)=(jane@example.com)"); }
        catch (Exception ex) { captured = ex; }

        logger.Error(captured, "Request failed for {UserId}", "u-1");

        var scrubbed = sink.Events.Single();
        scrubbed.Exception.Should().BeNull();
        ((ScalarValue)scrubbed.Properties["exception.type"]).Value.Should().Be(typeof(InvalidOperationException).FullName);
        scrubbed.Properties["exception.stacktrace"].ToString().Should().NotContain("jane@example.com");
        scrubbed.Properties["UserId"].ToString().Should().Contain("u-1");
    }

    [Fact]
    public void Level_and_timestamp_are_preserved()
    {
        var (logger, sink) = Create();

        logger.Warning("Something {UserId}", "u-1");

        var scrubbed = sink.Events.Single();
        scrubbed.Level.Should().Be(LogEventLevel.Warning);
        scrubbed.Timestamp.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
    }
}
