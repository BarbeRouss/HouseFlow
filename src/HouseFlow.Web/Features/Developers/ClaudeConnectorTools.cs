namespace HouseFlow.Web.Features.Developers;

/// <summary>One MCP tool as documented on the public connector page.</summary>
/// <param name="Name">The tool's name (part of the directory listing; stable from the public opening of the API, not before: see ADR-003, pre-launch phase), as in <c>[McpServerTool(Name = ...)]</c>.</param>
/// <param name="ReadOnly">True for a read tool (<c>houses:read</c>), false for a write tool (<c>houses:write</c>).</param>
public sealed record DocumentedTool(string Name, bool ReadOnly)
{
    /// <summary>Resource key of the one-line description (fr.json / en.json).</summary>
    public string DescriptionKey => $"claudeDoc.tool.{Name}";
}

/// <summary>
/// The tools of the HouseFlow MCP server, as documented on <c>/{locale}/developers/claude</c> (#401).
/// The single list shared by the page and by the unit test that keeps it in sync with the server's
/// <c>HouseFlowTools</c> (names and read/write flags, both directions). Pure and dependency-free:
/// the unit tests compile this file by link.
/// </summary>
public static class ClaudeConnectorTools
{
    /// <summary>Scope of the read tools (same value as the API's <c>OAuthScopes.HousesRead</c>).</summary>
    public const string ReadScope = "houses:read";

    /// <summary>Scope of the write tools (same value as the API's <c>OAuthScopes.HousesWrite</c>).</summary>
    public const string WriteScope = "houses:write";

    public static IReadOnlyList<DocumentedTool> All { get; } =
    [
        new("list_houses", ReadOnly: true),
        new("get_house", ReadOnly: true),
        new("list_devices", ReadOnly: true),
        new("get_device", ReadOnly: true),
        new("list_interventions", ReadOnly: true),
        new("list_due_dates", ReadOnly: true),
        new("log_intervention", ReadOnly: false),
        new("update_intervention", ReadOnly: false),
        new("create_device", ReadOnly: false),
        new("update_device", ReadOnly: false),
    ];
}
