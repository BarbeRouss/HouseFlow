using System.Text.Json;

namespace HouseFlow.IntegrationTests.Authorization;

/// <summary>
/// The actors of the MCP authorization matrix (#530), next to the REST ones (<see cref="Actor"/>, #529). The first
/// five are users of the test house who connected through OAuth with <b>both</b> scopes (<c>houses:read houses:write</c>);
/// the others differ by what they present to the server: nothing, a narrower token, or a credential the MCP server does
/// not accept. The eighth column of the issue (API keys and the REST JWT) is three actors here, because the two key
/// scopes and the JWT are three different credentials.
/// </summary>
public enum McpActor
{
    Owner,
    CollaboratorRO,
    CollaboratorRW,
    /// <summary>A tenant with the rights a new tenant gets (R5): can log interventions, cannot see costs.</summary>
    Tenant,
    /// <summary>A signed-in user with no link to the house under test.</summary>
    NonMember,
    Anonymous,
    /// <summary>The owner's OAuth token granted <c>houses:read</c> only: the MCP equivalent of a <c>ReadOnly</c> API key.</summary>
    OwnerReadScopeOnly,
    /// <summary>A <c>ReadOnly</c> API key of the owner, sent as <c>X-API-Key</c> and as <c>Bearer hf_...</c>.</summary>
    ApiKeyReadOnly,
    /// <summary>A <c>ReadWrite</c> API key of the owner, sent as <c>X-API-Key</c> and as <c>Bearer hf_...</c>.</summary>
    ApiKeyReadWrite,
    /// <summary>The owner's JWT of the REST API.</summary>
    RestJwt,
    /// <summary>The owner's OAuth token granted <c>houses:write</c> only: valid, but without the minimum scope of the server.</summary>
    OwnerWithoutReadScope
}

/// <summary>The two MCP servers: each exposes its own tools and none of the other's.</summary>
public enum McpEndpoint
{
    /// <summary><c>/mcp</c>: the user's data, OAuth tokens only.</summary>
    Data,
    /// <summary><c>/mcp-docs</c>: the public API documentation, anonymous, credentials ignored.</summary>
    Docs
}

public static class McpEndpoints
{
    public static string PathOf(this McpEndpoint endpoint) => endpoint == McpEndpoint.Data ? "/mcp" : "/mcp-docs";
}

/// <summary>What an id parameter designates: it decides which « not found » message a tool gives.</summary>
public enum McpTarget { House, Device, Maintenance, Intervention }

/// <summary>The texts of the tool errors, written here on purpose: the table must not read them from the code it checks.</summary>
public static class McpMessages
{
    public const string WriteScope = "This tool requires the 'houses:write' scope. Reconnect HouseFlow in your MCP client and grant write access.";

    public static string NotFound(McpTarget target) => target switch
    {
        McpTarget.House => "House not found, or you have no access to it. Call list_houses to get valid ids.",
        McpTarget.Device => "Device not found, or you have no access to it. Call list_devices to get valid ids.",
        McpTarget.Maintenance => "Maintenance not found, or you have no access to it. Call get_device to get valid ids.",
        McpTarget.Intervention => "Intervention not found, or you have no access to it. Call list_interventions to get valid ids.",
        _ => throw new ArgumentOutOfRangeException(nameof(target))
    };
}

/// <summary>
/// What the rule says an actor gets from a tool. A cell is never empty. The same type describes what a call
/// actually gave (<see cref="Other"/> is only ever observed, never expected).
/// </summary>
public abstract record McpExpect
{
    /// <summary>The tool answers with its result.</summary>
    public sealed record Success : McpExpect;

    /// <summary>A tool error « … not found, or you have no access to it »: no data, no write, and the same text as for an id that exists nowhere.</summary>
    public sealed record NotFound : McpExpect;

    /// <summary>A tool error « this tool requires the 'houses:write' scope »: nothing written.</summary>
    public sealed record WriteScope : McpExpect;

    /// <summary>The transport refuses the request before any tool runs (401 or 403).</summary>
    public sealed record Transport(int Code) : McpExpect;

    /// <summary>The actor does not exist for this tool; the reason says why.</summary>
    public sealed record NotApplicable(string Reason) : McpExpect;

    /// <summary>
    /// The rule gives <paramref name="Expected"/> but the code does not (yet): a gap, tracked by an issue. The cell keeps
    /// the value the RULE expects, never the value obtained.
    /// </summary>
    public sealed record KnownGap(McpExpect Expected, int Issue, string Reason) : McpExpect;

    /// <summary>Observed only: an answer the rule does not foresee.</summary>
    public sealed record Other(string Description) : McpExpect;

    public static McpExpect Ok => new Success();
    public static McpExpect Missing => new NotFound();
    public static McpExpect NeedsWriteScope => new WriteScope();
    public static McpExpect Http(int code) => new Transport(code);
    public static McpExpect NA(string reason) => new NotApplicable(reason);
    public static McpExpect Gap(McpExpect expected, int issue, string reason) => new KnownGap(expected, issue, reason);
}

/// <summary>What a tool call got back: the HTTP answer, and for a 200 the JSON-RPC result.</summary>
public sealed record McpReply(int Status, string WwwAuthenticate, string Body, JsonElement? Result)
{
    public bool IsError => Result is { } r && r.TryGetProperty("isError", out var e) && e.ValueKind == JsonValueKind.True;

    /// <summary>The text of the first content block of a tool result (the JSON of the result, or the message of a tool error).</summary>
    public string Text => Result is { } r && r.TryGetProperty("content", out var c) && c.GetArrayLength() > 0 && c[0].TryGetProperty("text", out var t)
        ? t.GetString() ?? ""
        : Body;

    public JsonElement Json()
    {
        using var doc = JsonDocument.Parse(Text);
        return doc.RootElement.Clone();
    }
}

/// <summary>
/// One tool of the MCP servers with, for each actor, what the rule expects, and how to build the call an actor makes.
/// </summary>
/// <param name="Tool">The name the tool is called by.</param>
/// <param name="Endpoint">The server that exposes it.</param>
/// <param name="Write">It changes data: each case runs on resources of its own, and the effect (or its absence) is checked.</param>
/// <param name="Target">What its id parameter designates (the « not found » message); null for the tools without one.</param>
/// <param name="Rule">The rule, in one sentence.</param>
/// <param name="Expectations">The nine columns (eleven actors): never an empty cell.</param>
/// <param name="Needs">What the house of a write case must hold.</param>
/// <param name="Arguments">The arguments of the call, from the ids of the resources it runs on.</param>
/// <param name="SnapshotPath">The REST read (as the owner) that shows what the tool writes; null for a read tool.</param>
/// <param name="Verify">An extra check of a successful answer; returns the problem, or null.</param>
public sealed record McpRow(
    string Tool,
    McpEndpoint Endpoint,
    bool Write,
    McpTarget? Target,
    string Rule,
    IReadOnlyDictionary<McpActor, McpExpect> Expectations,
    Needs Needs,
    Func<Ids, object> Arguments,
    Func<Ids, string>? SnapshotPath = null,
    Func<McpActor, JsonElement, Ids, string?>? Verify = null)
{
    public string CaseKey(McpActor actor) => $"{Tool} × {actor}";

    /// <summary>What a reply means for this tool.</summary>
    public McpExpect Observe(McpReply reply)
    {
        if (reply.Status != 200) return McpExpect.Http(reply.Status);
        if (reply.Result is null) return new McpExpect.Other($"no JSON-RPC result: {reply.Body}");
        if (!reply.IsError) return McpExpect.Ok;
        if (Target is { } target && reply.Text == McpMessages.NotFound(target)) return McpExpect.Missing;
        if (reply.Text == McpMessages.WriteScope) return McpExpect.NeedsWriteScope;
        return new McpExpect.Other($"tool error: {reply.Text}");
    }
}
