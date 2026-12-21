using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Nodes;

namespace HouseFlow.API.Mcp;

/// <summary>An operation of the public API documentation, as listed by the MCP documentation server (#396).</summary>
public sealed record ApiDocsOperationSummary(
    string OperationId, string Method, string Path, string Tag, string RequiredScope, ApiDocsText Summary);

/// <summary>A title in both languages of the contract: French (<c>summary</c>) and English (<c>x-summary-en</c>).</summary>
public sealed record ApiDocsText(string Fr, string En);

/// <summary>One page of a list. <see cref="NextPage"/> is null on the last one; <see cref="Message"/> explains an empty page.
/// <c>nextPage</c> is always serialized (explicit <c>null</c> on the last page): the MCP serializer otherwise omits nulls.</summary>
public sealed record ApiDocsPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] int? NextPage, string? Message);

/// <summary>
/// The public API documentation as the MCP documentation server serves it (#396): the digest of the
/// public contract (<c>api-reference.json</c>, same source as the <c>/developers/api</c> page, generated at build time from
/// <c>specs/openapi.yaml</c> by <c>tools/HouseFlow.ApiDocs</c> and embedded in this assembly), loaded once and kept in
/// memory. Only the operations the generator selected (accepting an API key, not hidden) are in it: any other
/// operation is neither listed, searched nor returned. Immutable, so one instance serves every request.
/// </summary>
public sealed class ApiDocsCatalog
{
    public const string ResourceName = "HouseFlow.API.api-reference.json";

    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 50;
    public const int MaxQueryLength = 200;

    private sealed record Entry(ApiDocsOperationSummary Summary, JsonObject Details, string SearchText);

    private readonly IReadOnlyList<Entry> _entries;
    private readonly Dictionary<string, Entry> _byId;

    public string BaseUrl { get; }

    /// <summary>The <c>authentication</c> object of the reference: header, description of the API key, scopes.</summary>
    public JsonObject Authentication { get; }

    /// <summary>Names of the documented tags, in contract order.</summary>
    public IReadOnlyList<string> Tags { get; }

    public int Count => _entries.Count;

    /// <summary>Parses <c>api-reference.json</c>.</summary>
    public ApiDocsCatalog(string json)
    {
        var root = JsonNode.Parse(json)?.AsObject() ?? throw new InvalidOperationException("api-reference.json is empty.");
        BaseUrl = root["baseUrl"]?.GetValue<string>() ?? throw new InvalidOperationException("api-reference.json has no baseUrl.");
        Authentication = root["authentication"] as JsonObject ?? throw new InvalidOperationException("api-reference.json has no authentication guide.");

        var entries = new List<Entry>();
        var tags = new List<string>();
        foreach (var tagNode in root["tags"]?.AsArray() ?? [])
        {
            var tag = tagNode!["name"]!.GetValue<string>();
            tags.Add(tag);
            foreach (var node in tagNode["operations"]?.AsArray() ?? [])
            {
                var operation = node!.AsObject();
                var id = operation["operationId"]?.GetValue<string>()
                    ?? throw new InvalidOperationException($"{operation["method"]} {operation["path"]} has no operationId.");
                var summary = new ApiDocsText(operation["summary"]!["fr"]!.GetValue<string>(), operation["summary"]!["en"]!.GetValue<string>());
                var method = operation["method"]!.GetValue<string>();
                var path = operation["path"]!.GetValue<string>();
                var scope = operation["requiredScope"]!.GetValue<string>();

                var details = new JsonObject { ["tag"] = tag, ["url"] = BaseUrl + path };
                foreach (var (key, value) in operation)
                    if (key != "anchor") details[key] = value?.DeepClone(); // the anchor only serves the page

                var text = Normalize(string.Join('\n', id, method, path, tag, summary.Fr, summary.En, operation["description"]?.GetValue<string>()));
                entries.Add(new Entry(new ApiDocsOperationSummary(id, method, path, tag, scope, summary), details, text));
            }
        }

        _entries = entries;
        _byId = entries.ToDictionary(e => e.Summary.OperationId, StringComparer.Ordinal);
        Tags = tags;
    }

    /// <summary>The catalog generated at build time and embedded in the assembly.</summary>
    public static ApiDocsCatalog LoadEmbedded()
    {
        using var stream = typeof(ApiDocsCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' not found: the build did not generate the API documentation.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return new ApiDocsCatalog(reader.ReadToEnd());
    }

    /// <summary>The operations, optionally of one tag (case-insensitive), in contract order.</summary>
    public ApiDocsPage<ApiDocsOperationSummary> List(string? tag, int? page, int? pageSize)
    {
        var all = _entries.Select(e => e.Summary);
        string? message = null;
        if (!string.IsNullOrWhiteSpace(tag))
        {
            var wanted = tag.Trim();
            all = all.Where(o => string.Equals(o.Tag, wanted, StringComparison.OrdinalIgnoreCase));
            if (!Tags.Any(t => string.Equals(t, wanted, StringComparison.OrdinalIgnoreCase)))
                message = $"No tag '{wanted}'. Available tags: {string.Join(", ", Tags)}.";
        }
        return Paginate(all.ToList(), page, pageSize, message);
    }

    /// <summary>The full operation (parameters, request and response schemas, required scope), or null when it is not documented.</summary>
    public JsonObject? Get(string? operationId) =>
        operationId is not null && _byId.TryGetValue(operationId.Trim(), out var entry) ? (JsonObject)entry.Details.DeepClone() : null;

    /// <summary>
    /// Operations that mention every word of the query (case- and accent-insensitive substring match on the operation
    /// id, method, path, tag, both summaries and the description), in contract order.
    /// </summary>
    public ApiDocsPage<ApiDocsOperationSummary> Search(string query, int? page, int? pageSize)
    {
        var words = Normalize(query).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var matches = _entries.Where(e => words.All(w => e.SearchText.Contains(w, StringComparison.Ordinal))).Select(e => e.Summary).ToList();
        return Paginate(matches, page, pageSize, matches.Count == 0 ? $"No operation matches '{query.Trim()}'." : null);
    }

    private static ApiDocsPage<ApiDocsOperationSummary> Paginate(IReadOnlyList<ApiDocsOperationSummary> all, int? page, int? pageSize, string? message)
    {
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);
        var number = Math.Max(page ?? 1, 1);
        var skip = (long)(number - 1) * size;
        var items = skip >= all.Count ? [] : all.Skip((int)skip).Take(size).ToList();
        if (message is null && items.Count == 0 && all.Count > 0)
            message = $"Page {number} is beyond the last page ({(all.Count + size - 1) / size}).";
        var next = skip + size < all.Count ? number + 1 : (int?)null;
        return new ApiDocsPage<ApiDocsOperationSummary>(items, number, size, all.Count, next, message);
    }

    /// <summary>Lower case without accents, so « maison » finds « Créer une maison » and « creer » finds « Créer ».</summary>
    internal static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) builder.Append(c);
        return builder.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }
}
