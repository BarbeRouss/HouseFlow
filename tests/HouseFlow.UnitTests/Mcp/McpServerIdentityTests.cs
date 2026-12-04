using FluentAssertions;
using HouseFlow.API.Mcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace HouseFlow.UnitTests.Mcp;

/// <summary>#396: one MCP server process, two endpoints that announce their own identity and expose only their own tools.</summary>
public class McpServerIdentityTests
{
    private static McpServerOptions Options()
    {
        var services = new ServiceCollection();
        services.AddMcpServer().WithTools<HouseFlowTools>().WithTools<ApiDocsTools>();
        using var provider = services.BuildServiceProvider();
        // A fresh instance each time, as the HTTP transport builds one per request in stateless mode.
        return provider.GetRequiredService<IOptionsFactory<McpServerOptions>>().Create(string.Empty);
    }

    private static string[] ToolNames(McpServerOptions options) =>
        options.ToolCollection!.Select(t => t.ProtocolTool.Name).OrderBy(n => n).ToArray();

    [Fact]
    public void DocsEndpoint_AnnouncesItself_AndExposesOnlyTheDocumentationTools()
    {
        var options = Options();
        ToolNames(options).Should().HaveCount(14, "both sets are registered before the endpoint picks its own");

        McpSetup.ConfigureServer(options, docs: true);

        options.ServerInfo!.Name.Should().Be("houseflow-api-docs");
        options.ServerInfo.Title.Should().Contain("public").And.Contain("no user data");
        options.ServerInfo.Description.Should().Contain("gives no access to any user's data");
        options.ServerInstructions.Should().Contain("no access to anyone's houses");
        ToolNames(options).Should().BeEquivalentTo(ApiDocsTools.ToolNames);
    }

    [Fact]
    public void DataEndpoint_KeepsItsTools_WithoutTheDocumentationOnes()
    {
        var options = Options();

        McpSetup.ConfigureServer(options, docs: false);

        options.ServerInfo!.Name.Should().Be("houseflow");
        options.ServerInfo.Title.Should().Be("HouseFlow: my houses");
        ToolNames(options).Should().HaveCount(10).And.NotContain(ApiDocsTools.ToolNames);
    }

    [Theory]
    [InlineData("/mcp-docs", true)]
    [InlineData("/mcp-docs/", true)]
    [InlineData("/mcp", false)]
    [InlineData("/mcp/docs", false)]
    [InlineData("/mcp-docsx", false)]
    public void OnlyTheDocsPath_IsTheDocumentationServer(string path, bool docs) =>
        McpSetup.IsDocsRequest(new Microsoft.AspNetCore.Http.DefaultHttpContext { Request = { Path = path } }.Request).Should().Be(docs);
}
