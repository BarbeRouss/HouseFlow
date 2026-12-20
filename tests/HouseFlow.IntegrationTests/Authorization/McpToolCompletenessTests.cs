using System.Reflection;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.API.Mcp;
using ModelContextProtocol.Server;

namespace HouseFlow.IntegrationTests.Authorization;

/// <summary>A tool found in the assembly of the API by reflection.</summary>
public sealed record DiscoveredMcpTool(string Tool, Type DeclaringType);

/// <summary>
/// The guard of the MCP authorization matrix (#530): the table and the tools of the API must say the same thing, so that a
/// tool added later cannot go without an authorization test. The check itself is a function of its two inputs, so that it
/// can be tried on a table or an assembly that is wrong (see <see cref="McpToolCompletenessTests"/>).
/// </summary>
public static class McpMatrixGuard
{
    /// <summary>The endpoint each class of tools is exposed on. A class of tools that is not here has no declared endpoint: it is a failure.</summary>
    public static readonly IReadOnlyDictionary<Type, McpEndpoint> EndpointOfClass = new Dictionary<Type, McpEndpoint>
    {
        [typeof(HouseFlowTools)] = McpEndpoint.Data,
        [typeof(ApiDocsTools)] = McpEndpoint.Docs
    };

    /// <summary>Every <c>[McpServerTool]</c> method of every <c>[McpServerToolType]</c> class of the assembly of the API.</summary>
    public static IReadOnlyList<DiscoveredMcpTool> DiscoverTools() => DiscoverTools(typeof(HouseFlowTools).Assembly);

    public static IReadOnlyList<DiscoveredMcpTool> DiscoverTools(Assembly assembly) =>
        [.. assembly.GetTypes()
            .Where(t => t.GetCustomAttribute<McpServerToolTypeAttribute>() is not null)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Select(m => (Method: m, Attribute: m.GetCustomAttribute<McpServerToolAttribute>()))
                .Where(m => m.Attribute is not null)
                .Select(m => new DiscoveredMcpTool(m.Attribute!.Name ?? m.Method.Name, t)))];

    /// <summary>What is wrong between the table and the tools; each line names the tool. Empty when the table is complete.</summary>
    public static IReadOnlyList<string> Problems(IEnumerable<McpRow> rows, IEnumerable<DiscoveredMcpTool> discovered)
    {
        var problems = new List<string>();
        var table = rows.ToList();
        var tools = discovered.ToList();

        foreach (var duplicate in table.GroupBy(r => r.Tool).Where(g => g.Count() > 1))
            problems.Add($"{duplicate.Key}: listed {duplicate.Count()} times in the MCP authorization matrix");

        foreach (var tool in tools)
        {
            if (!EndpointOfClass.TryGetValue(tool.DeclaringType, out var endpoint))
            {
                problems.Add($"{tool.Tool}: its class {tool.DeclaringType.Name} has no declared endpoint (/mcp or /mcp-docs): declare it in McpMatrixGuard.EndpointOfClass");
                continue;
            }

            var row = table.FirstOrDefault(r => r.Tool == tool.Tool);
            if (row is null) problems.Add($"{tool.Tool}: this MCP tool ({endpoint.PathOf()}) is missing from the MCP authorization matrix");
            else if (row.Endpoint != endpoint) problems.Add($"{tool.Tool}: the table puts it on {row.Endpoint.PathOf()}, its class {tool.DeclaringType.Name} exposes it on {endpoint.PathOf()}");
        }

        foreach (var row in table.Where(r => tools.All(t => t.Tool != r.Tool)))
            problems.Add($"{row.Tool}: listed in the MCP authorization matrix but it is no longer an MCP tool");

        foreach (var row in table)
            foreach (var actor in Enum.GetValues<McpActor>())
                if (!row.Expectations.TryGetValue(actor, out var cell) || cell is null)
                    problems.Add($"{row.CaseKey(actor)}: empty cell in the MCP authorization matrix");
                else if (cell is McpExpect.NotApplicable { Reason: var reason } && string.IsNullOrWhiteSpace(reason))
                    problems.Add($"{row.CaseKey(actor)}: not applicable without a reason");
                else if (cell is McpExpect.KnownGap { Reason: var why, Issue: var issue } && (string.IsNullOrWhiteSpace(why) || issue <= 0))
                    problems.Add($"{row.CaseKey(actor)}: a known gap needs a reason and the issue that tracks it");

        return problems;
    }
}

/// <summary>The completeness of the table against the tools of the API, and the guard itself (no server needed).</summary>
public class McpToolCompletenessTests
{
    [Fact]
    public void TheTable_HoldsEveryMcpTool_OnItsEndpoint_WithNoEmptyCell()
    {
        var problems = McpMatrixGuard.Problems(McpAuthorizationMatrix.Rows, McpMatrixGuard.DiscoverTools());

        problems.Should().BeEmpty("every MCP tool needs its authorization cases:\n" + string.Join("\n", problems));
    }

    [Fact]
    public void TheTable_CountsFourteenTools_TenOnTheDataServer_FourOnTheDocumentationServer()
    {
        McpAuthorizationMatrix.Rows.Should().HaveCount(14);
        McpAuthorizationMatrix.Rows.Count(r => r.Endpoint == McpEndpoint.Data).Should().Be(10);
        McpAuthorizationMatrix.Rows.Count(r => r.Endpoint == McpEndpoint.Docs).Should().Be(4);
        McpAuthorizationMatrix.Rows.Should().OnlyContain(r => r.Expectations.Count == Enum.GetValues<McpActor>().Length);
    }

    [Fact]
    public void TheGuard_NamesATool_ThatIsMissingFromTheTable()
    {
        var discovered = McpMatrixGuard.DiscoverTools().Append(new DiscoveredMcpTool("delete_house", typeof(HouseFlowTools)));

        McpMatrixGuard.Problems(McpAuthorizationMatrix.Rows, discovered)
            .Should().ContainSingle(p => p.StartsWith("delete_house:", StringComparison.Ordinal) && p.Contains("missing"));
    }

    [Fact]
    public void TheGuard_NamesATool_ThatIsGoneFromTheApi()
    {
        var discovered = McpMatrixGuard.DiscoverTools().Where(t => t.Tool != "update_device");

        McpMatrixGuard.Problems(McpAuthorizationMatrix.Rows, discovered)
            .Should().ContainSingle(p => p.StartsWith("update_device:", StringComparison.Ordinal) && p.Contains("no longer"));
    }

    [Fact]
    public void TheGuard_NamesAnEmptyCell()
    {
        var row = McpAuthorizationMatrix.RowOf("create_device");
        var withoutTenant = row with { Expectations = row.Expectations.Where(e => e.Key != McpActor.Tenant).ToDictionary(e => e.Key, e => e.Value) };
        var rows = McpAuthorizationMatrix.Rows.Select(r => r.Tool == "create_device" ? withoutTenant : r);

        McpMatrixGuard.Problems(rows, McpMatrixGuard.DiscoverTools())
            .Should().ContainSingle(p => p.StartsWith("create_device × Tenant:", StringComparison.Ordinal) && p.Contains("empty cell"));
    }

    [Fact]
    public void TheGuard_NamesAToolOnTheWrongEndpoint()
    {
        var row = McpAuthorizationMatrix.RowOf("get_house");
        var rows = McpAuthorizationMatrix.Rows.Select(r => r.Tool == "get_house" ? row with { Endpoint = McpEndpoint.Docs } : r);

        McpMatrixGuard.Problems(rows, McpMatrixGuard.DiscoverTools())
            .Should().ContainSingle(p => p.StartsWith("get_house:", StringComparison.Ordinal) && p.Contains("/mcp-docs"));
    }

    [Fact]
    public void TheGuard_NamesAClassOfToolsWithoutAnEndpoint()
    {
        var discovered = McpMatrixGuard.DiscoverTools().Append(new DiscoveredMcpTool("new_tool", typeof(McpToolCompletenessTests)));

        McpMatrixGuard.Problems(McpAuthorizationMatrix.Rows, discovered)
            .Should().ContainSingle(p => p.StartsWith("new_tool:", StringComparison.Ordinal) && p.Contains("no declared endpoint"));
    }

    [Fact]
    public void TheGuard_RefusesAGapWithoutItsIssue_AndANotApplicableWithoutAReason()
    {
        var row = McpAuthorizationMatrix.RowOf("get_house");
        var cells = row.Expectations.ToDictionary(e => e.Key, e => e.Value);
        cells[McpActor.Tenant] = McpExpect.Gap(McpExpect.Ok, 0, "why");
        cells[McpActor.Anonymous] = McpExpect.NA(" ");
        var rows = McpAuthorizationMatrix.Rows.Select(r => r.Tool == "get_house" ? row with { Expectations = cells } : r);

        var problems = McpMatrixGuard.Problems(rows, McpMatrixGuard.DiscoverTools());

        problems.Should().ContainSingle(p => p.StartsWith("get_house × Tenant:", StringComparison.Ordinal));
        problems.Should().ContainSingle(p => p.StartsWith("get_house × Anonymous:", StringComparison.Ordinal));
    }
}

/// <summary>What each server really lists (<c>tools/list</c>) is exactly what the table says it exposes.</summary>
[Collection("Integration")]
public class McpToolsListTests
{
    private readonly IntegrationTestFixture _fixture;

    public McpToolsListTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Theory]
    [InlineData(McpEndpoint.Data, McpActor.Owner)]
    [InlineData(McpEndpoint.Docs, McpActor.Anonymous)]
    public async Task ToolsList_OfAnEndpoint_IsExactlyTheTablesToolsOfThatEndpoint(McpEndpoint endpoint, McpActor actor)
    {
        var world = await McpWorld.GetAsync(_fixture);

        var reply = await world.ListToolsAsync(endpoint, actor);

        reply.Status.Should().Be(200, reply.Body);
        var listed = reply.Result!.Value.GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("name").GetString()!).ToList();
        var expected = McpAuthorizationMatrix.Rows.Where(r => r.Endpoint == endpoint).Select(r => r.Tool).ToList();
        listed.Should().BeEquivalentTo(expected, $"{endpoint.PathOf()} exposes its own tools, and none of the other server's");
    }
}
