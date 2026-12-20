using System.Text.Json;
using static HouseFlow.IntegrationTests.Authorization.McpActor;

namespace HouseFlow.IntegrationTests.Authorization;

/// <summary>
/// THE declarative table of the MCP authorization rules (#530): for each of the 14 tools (10 on <c>/mcp</c>, 4 on
/// <c>/mcp-docs</c>) and each of the eleven <see cref="McpActor"/>s, what the rule gives. The cases are generated from it;
/// a rule is written here and nowhere else. It follows the REST convention of <see cref="RestAuthorizationMatrix"/> (#529):
/// the REST rule prevails where the two differ.
/// <list type="bullet">
/// <item><b>Transport</b> (<c>/mcp</c>): no valid credential (nothing, an API key in either form, the REST JWT) → 401 pointing
/// at the protected resource metadata; a valid OAuth token without <c>houses:read</c> → 403.</item>
/// <item><b>Scope</b>: a <c>houses:read</c> token on a writing tool → tool error « requires the 'houses:write' scope », nothing
/// written. It plays the part of a <c>ReadOnly</c> API key.</item>
/// <item><b>House access</b>, as the REST API: reading → any member; <c>log_intervention</c> / <c>update_intervention</c> →
/// owner, RW collaborator and a tenant who may log (the default); <c>create_device</c> / <c>update_device</c> → owner and RW
/// collaborator. Whoever is not allowed gets the tool error « not found, or you have no access to it », the very text given
/// for an id that exists nowhere: nothing tells the two apart, and nothing is written. <c>list_houses</c> and
/// <c>list_due_dates</c> only ever list what the user can see (empty for a non-member).</item>
/// <item><b>Documentation tools</b> (<c>/mcp-docs</c>): anonymous, whatever credential is presented is ignored.</item>
/// </list>
/// </summary>
public static class McpAuthorizationMatrix
{
    private enum Access
    {
        /// <summary>What the user can see: any signed-in user, the house roles do not matter.</summary>
        Own,
        /// <summary>Any member: owner, RW, RO, tenant.</summary>
        Viewer,
        /// <summary>Whoever may log an intervention: owner, RW, tenant (while the owner leaves the right on).</summary>
        Logger,
        /// <summary>Owner and RW collaborator.</summary>
        Editor
    }

    private static Dictionary<McpActor, McpExpect> DataRule(Access access, bool write)
    {
        static McpExpect Member(bool allowed) => allowed ? McpExpect.Ok : McpExpect.Missing;
        return new()
        {
            [Owner] = McpExpect.Ok,
            [CollaboratorRW] = McpExpect.Ok,
            [CollaboratorRO] = Member(access is Access.Own or Access.Viewer),
            [Tenant] = Member(access is Access.Own or Access.Viewer or Access.Logger),
            [NonMember] = access == Access.Own ? McpExpect.Ok : McpExpect.Missing,
            [Anonymous] = McpExpect.Http(401),
            [OwnerReadScopeOnly] = write ? McpExpect.NeedsWriteScope : McpExpect.Ok,
            [ApiKeyReadOnly] = McpExpect.Http(401),
            [ApiKeyReadWrite] = McpExpect.Http(401),
            [RestJwt] = McpExpect.Http(401),
            [OwnerWithoutReadScope] = McpExpect.Http(403)
        };
    }

    private static Dictionary<McpActor, McpExpect> DocsRule() =>
        Enum.GetValues<McpActor>().ToDictionary(actor => actor, _ => McpExpect.Ok);

    private static string Day => TestHelpers.Today.ToString("yyyy-MM-dd");
    private static string Unique(string what) => $"mcp matrix {what} {Guid.NewGuid():N}";

    private static McpRow Read(string tool, Access access, McpTarget? target, string rule, Func<Ids, object> arguments,
        Func<McpActor, JsonElement, Ids, string?>? verify = null) =>
        new(tool, McpEndpoint.Data, Write: false, target, rule, DataRule(access, write: false), Needs.None, arguments, Verify: verify);

    private static McpRow Write(string tool, Access access, McpTarget target, string rule, Func<Ids, object> arguments,
        Needs needs, Func<Ids, string> snapshot) =>
        new(tool, McpEndpoint.Data, Write: true, target, rule, DataRule(access, write: true), needs, arguments, snapshot);

    private static McpRow Docs(string tool, string rule, Func<Ids, object> arguments) =>
        new(tool, McpEndpoint.Docs, Write: false, Target: null, rule, DocsRule(), Needs.None, arguments);

    // ------------------------------------------------------------------------------------------ checks of successful answers

    /// <summary>
    /// A list of the answer. <paramref name="ofTheUser"/>: it lists what the user can see; a non-member of the shared house
    /// (who may well be a member of another one) must find nothing of it. Otherwise the list of the shared house is never empty.
    /// </summary>
    private static string? Items(McpActor actor, JsonElement json, Ids shared, string path, bool ofTheUser)
    {
        var node = json;
        foreach (var part in path.Split('.'))
            if (!node.TryGetProperty(part, out node)) return $"the answer has no '{path}'";
        if (node.ValueKind != JsonValueKind.Array) return $"'{path}' is not a list";
        if (ofTheUser) return actor == NonMember ? NothingOfTheSharedHouse(json, shared) : null;
        return node.GetArrayLength() == 0 ? $"'{path}' is empty" : null;
    }

    /// <summary>No id of the shared house in the answer: what a non-member of it must get.</summary>
    private static string? NothingOfTheSharedHouse(JsonElement json, Ids shared)
    {
        var text = json.GetRawText();
        foreach (var id in new[] { shared.House, shared.Device, shared.Maintenance, shared.Intervention })
            if (text.Contains(id.ToString(), StringComparison.OrdinalIgnoreCase)) return $"a non-member sees {id} of the shared house: {text}";
        return null;
    }

    private static string? NamedAs(JsonElement json, string name) =>
        json.TryGetProperty("name", out var n) && n.GetString() == name ? null : $"the answer is not « {name} »: {json}";

    private static string? DueDates(McpActor actor, JsonElement json, Ids shared) =>
        Items(actor, json, shared, "dueDates", ofTheUser: true);

    // ------------------------------------------------------------------------------------------ the table

    /// <summary>The 14 tools of the two MCP servers.</summary>
    public static readonly IReadOnlyList<McpRow> Rows =
    [
        // ---- /mcp: reading
        Read("list_houses", Access.Own, null, "lists only the houses of the user: nothing of the shared house for a non-member",
            _ => new { }, (actor, json, ids) => Items(actor, json, ids, "houses.items", ofTheUser: true)),
        Read("get_house", Access.Viewer, McpTarget.House, "any member reads a house; otherwise « not found »",
            i => new { houseId = i.House }, (_, json, _) => NamedAs(json, "Matrix house")),
        Read("list_devices", Access.Viewer, McpTarget.House, "any member lists the devices of a house; otherwise « not found »",
            i => new { houseId = i.House }, (actor, json, ids) => Items(actor, json, ids, "items", ofTheUser: false)),
        Read("get_device", Access.Viewer, McpTarget.Device, "any member reads a device; otherwise « not found »",
            i => new { deviceId = i.Device }, (_, json, _) => NamedAs(json, "Matrix device")),
        Read("list_interventions", Access.Viewer, McpTarget.Device, "any member reads the interventions of a device; otherwise « not found »",
            i => new { deviceId = i.Device }, (actor, json, ids) => Items(actor, json, ids, "interventions.items", ofTheUser: false)),
        Read("list_due_dates", Access.Own, null, "lists only the due dates of the houses of the user: nothing of the shared house for a non-member",
            _ => new { }, DueDates),

        // ---- /mcp: writing (a case of its own house each)
        Write("log_intervention", Access.Logger, McpTarget.Maintenance, "owner, RW and a tenant allowed to log record an intervention (R5)",
            i => new { maintenanceId = i.Maintenance, date = Day, notes = Unique("logged") },
            Needs.Maintenance, i => $"/devices/{i.Device}/interventions"),
        Write("update_intervention", Access.Logger, McpTarget.Device, "whoever may log a record may correct one (R5)",
            i => new { deviceId = i.Device, interventionId = i.Intervention, notes = Unique("corrected") },
            Needs.Intervention, i => $"/devices/{i.Device}/interventions"),
        Write("create_device", Access.Editor, McpTarget.House, "owner and RW collaborator add a device",
            i => new { houseId = i.House, name = Unique("created"), type = "Chaudière" },
            Needs.None, i => $"/houses/{i.House}"),
        Write("update_device", Access.Editor, McpTarget.Device, "owner and RW collaborator change a device",
            i => new { deviceId = i.Device, name = Unique("renamed") },
            Needs.Device, i => $"/devices/{i.Device}"),

        // ---- /mcp-docs: anonymous, every credential ignored
        Docs("list_operations", "public: the same answer to everyone", _ => new { }),
        Docs("get_operation", "public: the same answer to everyone", _ => new { operationId = DocsOperationId }),
        Docs("search_documentation", "public: the same answer to everyone", _ => new { query = "house" }),
        Docs("get_authentication_guide", "public: the same answer to everyone", _ => new { }),
    ];

    /// <summary>An operation of the published documentation (<c>McpDocsServerTests</c> reads it too).</summary>
    public const string DocsOperationId = "createApiKey";

    public static McpRow RowOf(string tool) => Rows.Single(r => r.Tool == tool);
}
