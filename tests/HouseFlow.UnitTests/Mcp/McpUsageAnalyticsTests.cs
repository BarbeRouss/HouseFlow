using System.Text.Json;
using FluentAssertions;
using HouseFlow.API.Analytics;
using HouseFlow.API.Mcp;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace HouseFlow.UnitTests.Mcp;

/// <summary>#451: the usage events of the MCP tool calls: right content, nothing that identifies a person, never in the way of the tool.</summary>
public class McpUsageAnalyticsTests
{
    private const string AccountId = "7d3c0b1e-5f2a-4c9d-8e1b-2a3b4c5d6e7f";
    private const string UserValue = "Chaudière de Mme Dupont, 12 rue des Lilas";

    private static McpUsageAnalytics.Call CallOf(string tool = "list_houses", bool known = true, string server = "houseflow",
        string? arguments = null) => new(
        tool, known, server, "1.0.0", arguments is null ? null : JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(arguments),
        "claude-code", "2.1.0", "2025-11-25", "claude-code/2.1.0", "claude-code");

    private static ValueTask<CallToolResult> Ok() => ValueTask.FromResult(new CallToolResult { Content = [new TextContentBlock { Text = "ok" }] });

    private static ValueTask<CallToolResult> ToolError(string text) =>
        ValueTask.FromResult(new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = text }] });

    [Fact]
    public async Task SuccessfulCall_EmitsOneToolCallEvent_WithTheDocumentedProperties()
    {
        var sink = new RecordingSink();

        var result = await McpUsageAnalytics.RunAsync(CallOf("get_house", arguments: "{\"houseId\":\"" + AccountId + "\"}"), sink, TimeProvider.System, Ok);

        result.IsError.Should().NotBe(true);
        var sent = sink.Events.Should().ContainSingle().Subject;
        sent.Name.Should().Be("$mcp_tool_call");
        sent.Timestamp.Should().NotBeNull();
        var p = sent.Properties;
        p["$mcp_source"].Should().Be("posthog_mcp_analytics");
        p["$mcp_tool_name"].Should().Be("get_house");
        p["$mcp_resource_name"].Should().Be("get_house");
        p["$mcp_server_name"].Should().Be("houseflow");
        p["$mcp_server_version"].Should().Be("1.0.0");
        p["$mcp_is_error"].Should().Be(false).And.BeOfType<bool>();
        p["$mcp_duration_ms"].Should().BeOfType<long>().Which.Should().BeGreaterThanOrEqualTo(0);
        p["$mcp_parameter_names"].Should().BeEquivalentTo(new[] { "houseId" });
        p["$mcp_client_name"].Should().Be("claude-code");
        p["$mcp_client_version"].Should().Be("2.1.0");
        p["$mcp_protocol_version"].Should().Be("2025-11-25");
        p["$mcp_client_user_agent"].Should().Be("claude-code/2.1.0");
        p["$mcp_vendor_client"].Should().Be("claude-code");
        p["$process_person_profile"].Should().Be(false);
        p["$geoip_disable"].Should().Be(true);
        p["$session_id"].Should().Be(sent.DistinctId);
        sent.DistinctId.Should().StartWith("ses_").And.HaveLength(36);
        p.Should().NotContainKey("$mcp_error_type");
    }

    [Fact]
    public async Task DocsServer_IsToldApartByItsName()
    {
        var sink = new RecordingSink();

        await McpUsageAnalytics.RunAsync(CallOf("list_operations", server: "houseflow-api-docs"), sink, TimeProvider.System, Ok);

        sink.Events.Single().Properties["$mcp_server_name"].Should().Be("houseflow-api-docs");
    }

    [Fact]
    public async Task ToolError_IsMeasuredWithAFixedCode_AndAnExceptionEvent_WithoutTheText()
    {
        var sink = new RecordingSink();

        var result = await McpUsageAnalytics.RunAsync(CallOf("get_house", arguments: "{\"houseId\":\"" + AccountId + "\"}"), sink, TimeProvider.System,
            () => ToolError($"House not found: {UserValue}"));

        result.IsError.Should().BeTrue();
        sink.Events.Select(e => e.Name).Should().Equal("$mcp_tool_call", "$exception");
        var call = sink.Events[0].Properties;
        call["$mcp_is_error"].Should().Be(true);
        call["$mcp_error_type"].Should().Be("tool_error");
        call["$mcp_error_message"].Should().Be("tool_error");
        var exception = sink.Events[1];
        exception.DistinctId.Should().Be(sink.Events[0].DistinctId);
        exception.Properties["$process_person_profile"].Should().Be(false);
        exception.Properties["$exception_source"].Should().Be("mcp.tool_call");
        exception.Properties["$session_id"].Should().Be(exception.DistinctId);
        exception.Properties["$mcp_tool_name"].Should().Be("get_house");
        var list = exception.Properties["$exception_list"].Should().BeAssignableTo<IEnumerable<Dictionary<string, object>>>().Subject.Single();
        list["type"].Should().Be("tool_error");
        list["value"].Should().Be("tool_error");
        sink.Everything().Should().NotContain(UserValue).And.NotContain(AccountId);
    }

    [Fact]
    public async Task InvalidArguments_AreCountedAsValidation()
    {
        var sink = new RecordingSink();

        await McpUsageAnalytics.RunAsync(CallOf("get_house", arguments: "{\"houseId\":\"not-a-guid\"}"), sink, TimeProvider.System,
            () => ToolError("'houseId' must be a valid id. Call list_houses to get valid ids."));

        sink.Events[0].Properties["$mcp_error_type"].Should().Be("validation");
    }

    [Fact]
    public async Task UnexpectedException_IsMeasuredAsInternal_AndRethrownUnchanged()
    {
        var sink = new RecordingSink();
        var thrown = new InvalidOperationException($"database said: {UserValue}");

        var act = async () => await McpUsageAnalytics.RunAsync(CallOf(), sink, TimeProvider.System, () => throw thrown);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(thrown);
        sink.Events.Select(e => e.Name).Should().Equal("$mcp_tool_call", "$exception");
        sink.Events[0].Properties["$mcp_error_type"].Should().Be("internal");
        sink.Events[1].Properties.Should().NotContainKeys("$exception_message", "$exception_stack_trace");
        sink.Everything().Should().NotContain(UserValue).And.NotContain("database said").And.NotContain("InvalidOperationException");
    }

    [Fact]
    public async Task Cancellation_IsMeasuredAsCancelled_AndRethrown()
    {
        var sink = new RecordingSink();

        var act = async () => await McpUsageAnalytics.RunAsync(CallOf(), sink, TimeProvider.System, () => throw new OperationCanceledException());

        await act.Should().ThrowAsync<OperationCanceledException>();
        sink.Events[0].Properties["$mcp_error_type"].Should().Be("cancelled");
    }

    [Fact]
    public async Task UnknownTool_EmitsUnknownToolEvent_WithTheNameCutTo100_AndNoToolCall()
    {
        var sink = new RecordingSink();
        var ran = false;

        await McpUsageAnalytics.RunAsync(CallOf(new string('x', 300), known: false), sink, TimeProvider.System, () => { ran = true; return Ok(); });

        ran.Should().BeTrue("the SDK still answers the call as it always did");
        var sent = sink.Events.Should().ContainSingle().Subject;
        sent.Name.Should().Be("$mcp_unknown_tool");
        sent.Properties["$mcp_requested_tool_name"].Should().Be(new string('x', 100));
        sent.Properties["$mcp_source"].Should().Be("posthog_mcp_analytics");
        sent.Properties["$mcp_server_name"].Should().Be("houseflow");
        sent.Properties["$process_person_profile"].Should().Be(false);
    }

    [Fact]
    public async Task NeverSendsArgumentValues_OnlyPlainParameterNames()
    {
        var sink = new RecordingSink();
        var arguments = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["name"] = UserValue,
            ["houseId"] = AccountId,
            ["context"] = "Mme Dupont asks about her boiler",
            [UserValue] = "free text used as a key"
        });

        await McpUsageAnalytics.RunAsync(CallOf("create_device", arguments: arguments), sink, TimeProvider.System, Ok);

        sink.Events[0].Properties["$mcp_parameter_names"].Should().BeEquivalentTo(new[] { "context", "houseId", "name" });
        sink.Events[0].Properties.Keys.Should().NotContain(["$mcp_parameters", "$mcp_response", "$mcp_intent", "$mcp_tool_description"]);
        sink.Everything().Should().NotContain(UserValue).And.NotContain(AccountId).And.NotContain("Dupont");
    }

    [Fact]
    public async Task ClientValues_AreCutTo256Characters()
    {
        var sink = new RecordingSink();
        var call = CallOf() with { UserAgent = new string('u', 1000), ClientName = new string('c', 1000), VendorClient = null, ProtocolVersion = "  " };

        await McpUsageAnalytics.RunAsync(call, sink, TimeProvider.System, Ok);

        var p = sink.Events[0].Properties;
        p["$mcp_client_user_agent"].Should().Be(new string('u', 256));
        p["$mcp_client_name"].Should().Be(new string('c', 256));
        p.Should().NotContainKeys("$mcp_vendor_client", "$mcp_protocol_version");
    }

    [Fact]
    public async Task TwoCallsOfTheSameUser_HaveTwoDifferentDistinctIds()
    {
        var sink = new RecordingSink();

        await McpUsageAnalytics.RunAsync(CallOf(), sink, TimeProvider.System, Ok);
        await McpUsageAnalytics.RunAsync(CallOf(), sink, TimeProvider.System, Ok);

        sink.Events.Select(e => e.DistinctId).Distinct().Should().HaveCount(2);
    }

    [Fact]
    public async Task ASinkThatThrows_NeverBreaksTheToolCall()
    {
        var ok = await McpUsageAnalytics.RunAsync(CallOf(), new ThrowingSink(), TimeProvider.System, Ok);
        var unknown = await McpUsageAnalytics.RunAsync(CallOf(known: false), new ThrowingSink(), TimeProvider.System, Ok);

        ok.IsError.Should().NotBe(true);
        unknown.IsError.Should().NotBe(true);

        var thrown = new McpException("the tool's own failure");
        var act = async () => await McpUsageAnalytics.RunAsync(CallOf(), new ThrowingSink(), TimeProvider.System, () => throw thrown);
        (await act.Should().ThrowAsync<McpException>()).Which.Should().BeSameAs(thrown);
    }
}
