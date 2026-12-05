using System.Reflection;
using FluentAssertions;
using HouseFlow.API.Mcp;
using HouseFlow.Application.OAuth;
using HouseFlow.Web.Features.Developers;
using ModelContextProtocol.Server;

namespace HouseFlow.UnitTests.Web;

/// <summary>
/// #401: the tools documented on the public connector page (<c>/{locale}/developers/claude</c>) are the
/// ones the MCP server really exposes. The list lives in src/HouseFlow.Web/Features/Developers/ClaudeConnectorTools.cs
/// (linked here); the server side is read by reflection on <see cref="HouseFlowTools"/>.
/// </summary>
public class ClaudeConnectorToolsTests
{
    private const int ExpectedToolCount = 10;

    private static Dictionary<string, bool> ServerTools() =>
        typeof(HouseFlowTools)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Select(m => m.GetCustomAttribute<McpServerToolAttribute>())
            .Where(a => a is not null)
            .ToDictionary(a => a!.Name!, a => a!.ReadOnly);

    [Fact]
    public void Server_exposes_the_expected_number_of_tools()
    {
        // Guards the test itself: an empty reflection result must not make the comparisons below pass.
        ServerTools().Should().HaveCount(ExpectedToolCount);
        ClaudeConnectorTools.All.Should().HaveCount(ExpectedToolCount);
    }

    [Fact]
    public void Documented_tool_names_match_the_server_in_both_directions()
    {
        var server = ServerTools().Keys;
        var documented = ClaudeConnectorTools.All.Select(t => t.Name).ToList();

        documented.Should().OnlyHaveUniqueItems();
        documented.Except(server).Should().BeEmpty("a documented tool must exist on the server (tool removed or renamed)");
        server.Except(documented).Should().BeEmpty("every server tool must be documented on the connector page");
    }

    [Fact]
    public void Documented_read_write_grouping_matches_the_ReadOnly_flag_of_each_tool()
    {
        var server = ServerTools();

        foreach (var tool in ClaudeConnectorTools.All)
            tool.ReadOnly.Should().Be(server[tool.Name], $"'{tool.Name}' must be listed in the group of its real access");
    }

    [Fact]
    public void Documented_scopes_are_the_ones_of_the_authorization_server()
    {
        ClaudeConnectorTools.ReadScope.Should().Be(OAuthScopes.HousesRead);
        ClaudeConnectorTools.WriteScope.Should().Be(OAuthScopes.HousesWrite);
    }
}
