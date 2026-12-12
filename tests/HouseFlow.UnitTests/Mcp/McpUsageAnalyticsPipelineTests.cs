using System.IO.Pipelines;
using FluentAssertions;
using HouseFlow.API.Analytics;
using HouseFlow.API.Mcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace HouseFlow.UnitTests.Mcp;

/// <summary>
/// #451: the measure wired as in production (<see cref="McpSetup.WithHouseFlowRequestFilters"/>) around a real MCP server
/// and client talking through memory pipes: the filter order, the tools of the called server and the SDK's own answers.
/// </summary>
public class McpUsageAnalyticsPipelineTests
{
    private const string UserValue = "Chaudière de Mme Dupont";

    [McpServerToolType]
    public sealed class FakeTools
    {
        [McpServerTool(Name = "fake_ok")]
        public static string Ok(string text) => text;

        [McpServerTool(Name = "fake_tool_error")]
        public static string ToolError(string text) => throw new McpException($"Not found: {text}");

        [McpServerTool(Name = "fake_boom")]
        public static string Boom(string text) => throw new InvalidOperationException($"database said {text}");
    }

    private static async Task<(McpClient Client, RecordingSink Sink, IAsyncDisposable Cleanup)> StartAsync(bool docs = false)
    {
        var sink = new RecordingSink();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IProductEventSink>(sink);
        services.AddSingleton(_ => ApiDocsCatalog.LoadEmbedded());
        services.AddMcpServer()
            .WithTools<HouseFlowTools>()
            .WithTools<ApiDocsTools>()
            .WithTools<FakeTools>()
            .WithHouseFlowRequestFilters();
        var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptionsFactory<McpServerOptions>>().Create(string.Empty);
        McpSetup.ConfigureServer(options, docs);

        var clientToServer = new Pipe();
        var serverToClient = new Pipe();
        var server = McpServer.Create(
            new StreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream()), options, serviceProvider: provider);
        var running = server.RunAsync();
        var client = await McpClient.CreateAsync(
            new StreamClientTransport(clientToServer.Writer.AsStream(), serverToClient.Reader.AsStream()));

        return (client, sink, new Cleanup(client, server, provider));
    }

    private sealed class Cleanup(McpClient client, McpServer server, ServiceProvider provider) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await client.DisposeAsync();
            await server.DisposeAsync();
            await provider.DisposeAsync();
        }
    }

    private static Dictionary<string, object?> Args(params (string, object?)[] pairs) => pairs.ToDictionary(p => p.Item1, p => p.Item2);

    [Fact]
    public async Task SuccessfulCall_IsMeasured_WithTheNameOfTheServerCalled()
    {
        var (client, sink, cleanup) = await StartAsync();
        await using var _ = cleanup;

        var result = await client.CallToolAsync("fake_ok", Args(("text", UserValue)));

        result.IsError.Should().NotBe(true);
        var sent = sink.Events.Should().ContainSingle().Subject;
        sent.Name.Should().Be("$mcp_tool_call");
        sent.Properties["$mcp_tool_name"].Should().Be("fake_ok");
        sent.Properties["$mcp_server_name"].Should().Be("houseflow");
        sent.Properties["$mcp_is_error"].Should().Be(false);
        sent.Properties["$mcp_parameter_names"].Should().BeEquivalentTo(new[] { "text" });
        sink.Everything().Should().NotContain(UserValue);
    }

    [Fact]
    public async Task DocsServer_CallsAreMeasuredWithTheDocsServerName()
    {
        var (client, sink, cleanup) = await StartAsync(docs: true);
        await using var _ = cleanup;

        await client.CallToolAsync("get_authentication_guide", Args());

        sink.Events.Single().Properties["$mcp_server_name"].Should().Be("houseflow-api-docs");
    }

    [Fact]
    public async Task InvalidArguments_AreMeasuredAsValidation_BecauseTheMeasureIsOutsideTheValidation()
    {
        var (client, sink, cleanup) = await StartAsync();
        await using var _ = cleanup;

        var result = await client.CallToolAsync("get_house", Args(("houseId", "not-a-guid")));

        result.IsError.Should().BeTrue();
        sink.Events[0].Properties["$mcp_is_error"].Should().Be(true);
        sink.Events[0].Properties["$mcp_error_type"].Should().Be("validation");
        sink.Events[1].Name.Should().Be("$exception");
    }

    [Fact]
    public async Task ToolFailure_IsMeasuredAsToolError_AndTheClientStillGetsItsMessage()
    {
        var (client, sink, cleanup) = await StartAsync();
        await using var _ = cleanup;

        var result = await client.CallToolAsync("fake_tool_error", Args(("text", UserValue)));

        result.IsError.Should().BeTrue();
        result.Content.OfType<TextContentBlock>().Single().Text.Should().Be($"Not found: {UserValue}", "the answer is the one of a server without the measure");
        sink.Events[0].Properties["$mcp_error_type"].Should().Be("tool_error");
        sink.Everything().Should().NotContain(UserValue).And.NotContain("Not found");
    }

    [Fact]
    public async Task UnexpectedException_IsMeasuredAsInternal_WithoutItsMessage()
    {
        var (client, sink, cleanup) = await StartAsync();
        await using var _ = cleanup;

        var result = await client.CallToolAsync("fake_boom", Args(("text", UserValue)));

        result.IsError.Should().BeTrue();
        sink.Events[0].Properties["$mcp_error_type"].Should().Be("internal");
        sink.Everything().Should().NotContain(UserValue).And.NotContain("database said");
    }

    [Fact]
    public async Task UnknownTool_IsMeasuredAsUnknown_NotAsAToolCall()
    {
        var (client, sink, cleanup) = await StartAsync();
        await using var _ = cleanup;

        var act = async () => await client.CallToolAsync("not_a_tool", Args());

        await act.Should().ThrowAsync<McpException>();
        var sent = sink.Events.Should().ContainSingle().Subject;
        sent.Name.Should().Be("$mcp_unknown_tool");
        sent.Properties["$mcp_requested_tool_name"].Should().Be("not_a_tool");
    }

    [Fact]
    public async Task DataTool_CalledOnTheDocsServer_IsUnknown()
    {
        var (client, sink, cleanup) = await StartAsync(docs: true);
        await using var _ = cleanup;

        var act = async () => await client.CallToolAsync("list_houses", Args());

        await act.Should().ThrowAsync<McpException>();
        sink.Events.Single().Name.Should().Be("$mcp_unknown_tool");
        sink.Events.Single().Properties["$mcp_server_name"].Should().Be("houseflow-api-docs");
    }

    [Fact]
    public async Task ListingTheTools_IsNotMeasured()
    {
        var (client, sink, cleanup) = await StartAsync();
        await using var _ = cleanup;

        await client.ListToolsAsync();

        sink.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task ASinkThatThrows_DoesNotBreakTheCall()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IProductEventSink>(new ThrowingSink());
        services.AddMcpServer().WithTools<FakeTools>().WithHouseFlowRequestFilters();
        await using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptionsFactory<McpServerOptions>>().Create(string.Empty);
        McpSetup.ConfigureServer(options, docs: false);
        var clientToServer = new Pipe();
        var serverToClient = new Pipe();
        await using var server = McpServer.Create(
            new StreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream()), options, serviceProvider: provider);
        _ = server.RunAsync();
        await using var client = await McpClient.CreateAsync(
            new StreamClientTransport(clientToServer.Writer.AsStream(), serverToClient.Reader.AsStream()));

        var result = await client.CallToolAsync("fake_ok", Args(("text", "hello")));

        result.IsError.Should().NotBe(true);
        result.Content.OfType<TextContentBlock>().Single().Text.Should().Be("hello");
    }
}
