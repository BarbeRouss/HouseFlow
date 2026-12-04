using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.OpenApi;
using Microsoft.OpenApi.Extensions;
using Microsoft.OpenApi.Readers;
using Microsoft.OpenApi.Validations;

namespace HouseFlow.ApiDocs;

/// <summary>An operation kept in the public documentation.</summary>
/// <param name="Method">Lower-case HTTP method.</param>
/// <param name="Path">Path as written in the contract, e.g. <c>/houses/{houseId}</c>.</param>
/// <param name="Operation">The operation object of the (JSON) contract.</param>
/// <param name="PathItem">The path item that holds it (shared parameters).</param>
public sealed record SelectedOperation(string Method, string Path, JsonObject Operation, JsonObject PathItem)
{
    public string Anchor => ApiDocsGenerator.Anchor(Method, Path);

    public string Label => $"{Method.ToUpperInvariant()} {Path}";
}

/// <summary>
/// Pure functions of the generator: <see cref="Select"/> (which operations are public),
/// <see cref="Prune"/> (the downloadable OpenAPI document) and <see cref="Digest"/> (the pre-digested model of
/// the reference page, also read by the MCP documentation server, #396). No I/O: <c>Program</c> only reads and
/// writes files.
/// </summary>
public static class ApiDocsGenerator
{
    public const string ContractFileName = "houseflow-api.openapi.json";
    public const string ReferenceFileName = "api-reference.json";

    public const string ApiKeyScheme = "ApiKeyAuth";
    public const string PublicExtension = "x-houseflow-public";
    public const string EnglishSummaryExtension = "x-summary-en";

    public const string ReadOnlyScope = "ReadOnly";
    public const string ReadWriteScope = "ReadWrite";

    /// <summary>Depth of the inlined schemas: number of nested <c>$ref</c> expansions along a path.</summary>
    public const int MaxSchemaDepth = 3;

    private static readonly string[] Methods = ["get", "put", "post", "delete", "options", "head", "patch", "trace"];

    // Readable for the contract people download, compact for the model the page fetches.
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly JsonSerializerOptions Compact = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // ------------------------------------------------------------------ loading

    /// <summary>Parses the YAML contract (validating it) and returns it as a JSON tree that keeps the <c>$ref</c>.</summary>
    public static JsonObject Load(string yaml)
    {
        // The contract declares /invitations/{token} and /invitations/{invitationId}: equivalent templates, which
        // the "path must be unique" rule rejects. Not this tool's job to police the contract (the drift tests do).
        var rules = ValidationRuleSet.GetDefaultRuleSet();
        rules.Remove("PathMustBeUnique");
        var document = new OpenApiStringReader(new OpenApiReaderSettings { RuleSet = rules }).Read(yaml, out var diagnostic);
        if (diagnostic.Errors.Count > 0)
            throw new ApiDocsException("The OpenAPI contract is invalid: " +
                string.Join("; ", diagnostic.Errors.Select(e => $"{e.Pointer}: {e.Message}")));

        var json = document.Serialize(OpenApiSpecVersion.OpenApi3_0, OpenApiFormat.Json);
        return JsonNode.Parse(json)!.AsObject();
    }

    // ------------------------------------------------------------------ selection

    /// <summary>
    /// Operations that accept an API key (<c>ApiKeyAuth</c> in their effective <c>security</c>) and are not
    /// hidden with <c>x-houseflow-public: false</c>, in contract order. Fails when none is selected or when a
    /// selected operation has no English title.
    /// </summary>
    public static IReadOnlyList<SelectedOperation> Select(JsonObject spec)
    {
        var globalSecurity = spec["security"] as JsonArray;
        var selected = new List<SelectedOperation>();

        foreach (var (path, pathNode) in spec["paths"]?.AsObject() ?? [])
        {
            if (pathNode is not JsonObject pathItem) continue;
            foreach (var method in Methods)
            {
                if (pathItem[method] is not JsonObject operation) continue;
                var security = operation["security"] as JsonArray ?? globalSecurity;
                if (!AcceptsApiKey(security)) continue;
                if (operation[PublicExtension] is JsonValue pub && pub.TryGetValue<bool>(out var isPublic) && !isPublic) continue;
                selected.Add(new SelectedOperation(method, path, operation, pathItem));
            }
        }

        if (selected.Count == 0)
            throw new ApiDocsException($"No operation accepts an API key ('{ApiKeyScheme}' in security): the public API documentation would be empty.");

        var missing = selected.Where(o => string.IsNullOrWhiteSpace(o.Operation[EnglishSummaryExtension]?.GetValue<string>())).ToList();
        if (missing.Count > 0)
            throw new ApiDocsException($"{missing.Count} operation(s) listed with {ApiKeyScheme} have no '{EnglishSummaryExtension}': " +
                string.Join(", ", missing.Select(o => o.Label)));

        return selected;
    }

    private static bool AcceptsApiKey(JsonArray? security) =>
        security?.OfType<JsonObject>().Any(requirement => requirement.ContainsKey(ApiKeyScheme)) == true;

    // ------------------------------------------------------------------ contract (output 1)

    /// <summary>The production server of the contract: the first <c>https://</c> one that is not local.</summary>
    public static string ProductionServer(JsonObject spec)
    {
        foreach (var server in spec["servers"] as JsonArray ?? [])
        {
            var url = server?["url"]?.GetValue<string>();
            if (url is not null && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && !uri.IsLoopback)
                return url.TrimEnd('/');
        }
        throw new ApiDocsException("The contract lists no production server (an https:// URL that is not localhost).");
    }

    /// <summary>
    /// The downloadable OpenAPI document: only the selected operations, only the components they reach, the
    /// production server only, and <c>ApiKeyAuth</c> as the only security scheme.
    /// </summary>
    public static JsonObject Prune(JsonObject spec, IReadOnlyList<SelectedOperation> selected)
    {
        var paths = new JsonObject();
        foreach (var op in selected)
        {
            if (paths[op.Path] is not JsonObject item)
            {
                item = new JsonObject();
                foreach (var (key, value) in op.PathItem)
                    if (!Methods.Contains(key)) item[key] = value?.DeepClone(); // shared parameters, summary...
                paths[op.Path] = item;
            }

            var operation = (JsonObject)op.Operation.DeepClone();
            operation.Remove(PublicExtension);
            operation["security"] = new JsonArray(new JsonObject { [ApiKeyScheme] = new JsonArray() });
            item[op.Method] = operation;
        }

        var usedTags = selected
            .SelectMany(o => o.Operation["tags"] as JsonArray ?? [])
            .Select(t => t!.GetValue<string>())
            .ToHashSet();

        var contract = new JsonObject
        {
            ["openapi"] = "3.0.3", // the version of specs/openapi.yaml (the writer of the OpenAPI library stamps its own)
            ["info"] = spec["info"]?.DeepClone(),
            ["servers"] = new JsonArray(new JsonObject { ["url"] = ProductionServer(spec), ["description"] = "Production" }),
            ["security"] = new JsonArray(new JsonObject { [ApiKeyScheme] = new JsonArray() }),
            ["tags"] = new JsonArray((spec["tags"] as JsonArray ?? [])
                .Where(t => usedTags.Contains(t?["name"]?.GetValue<string>() ?? ""))
                .Select(t => t!.DeepClone()).ToArray()),
            ["paths"] = paths,
        };

        var components = new JsonObject();
        var source = spec["components"] as JsonObject ?? [];
        foreach (var (section, name) in ReachableComponents(spec, paths))
        {
            if (source[section]?[name] is not { } value) continue;
            if (components[section] is not JsonObject target) components[section] = target = new JsonObject();
            target[name] = value.DeepClone();
        }
        if (source["securitySchemes"]?[ApiKeyScheme] is { } scheme)
            components["securitySchemes"] = new JsonObject { [ApiKeyScheme] = scheme.DeepClone() };
        contract["components"] = components;

        return contract;
    }

    /// <summary>The <c>(section, name)</c> of every component reachable from <paramref name="root"/> through <c>$ref</c>.</summary>
    private static IEnumerable<(string Section, string Name)> ReachableComponents(JsonObject spec, JsonNode root)
    {
        var seen = new HashSet<(string, string)>();
        var queue = new Queue<JsonNode>();
        queue.Enqueue(root);
        while (queue.Count > 0)
        {
            foreach (var reference in References(queue.Dequeue()))
            {
                if (ParseRef(reference) is not var (section, name) || !seen.Add((section, name))) continue;
                if (spec["components"]?[section]?[name] is { } target) queue.Enqueue(target);
            }
        }
        return seen.OrderBy(s => s.Item1, StringComparer.Ordinal).ThenBy(s => s.Item2, StringComparer.Ordinal);
    }

    private static IEnumerable<string> References(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (key, value) in obj)
                {
                    if (key == "$ref" && value is JsonValue v && v.TryGetValue<string>(out var s)) yield return s;
                    else foreach (var r in References(value)) yield return r;
                }
                break;
            case JsonArray arr:
                foreach (var item in arr)
                    foreach (var r in References(item)) yield return r;
                break;
        }
    }

    private static (string Section, string Name)? ParseRef(string reference)
    {
        const string prefix = "#/components/";
        if (!reference.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var parts = reference[prefix.Length..].Split('/', 2);
        return parts.Length == 2 ? (parts[0], parts[1]) : null;
    }

    // ------------------------------------------------------------------ reference (output 2)

    /// <summary>
    /// The pre-digested model of the reference page (format documented in README.md): operations grouped by
    /// tag, with parameters, request and response schemas inlined up to <see cref="MaxSchemaDepth"/>.
    /// </summary>
    public static JsonObject Digest(JsonObject spec, IReadOnlyList<SelectedOperation> selected)
    {
        var tagOrder = (spec["tags"] as JsonArray ?? []).Select(t => t!["name"]!.GetValue<string>()).ToList();
        var tagDescriptions = (spec["tags"] as JsonArray ?? [])
            .ToDictionary(t => t!["name"]!.GetValue<string>(), t => t!["description"]?.GetValue<string>());

        var byTag = selected
            .GroupBy(o => (o.Operation["tags"] as JsonArray)?.FirstOrDefault()?.GetValue<string>() ?? "Other")
            .OrderBy(g => tagOrder.IndexOf(g.Key) is var i and >= 0 ? i : int.MaxValue)
            .ToList();

        var tags = new JsonArray();
        foreach (var group in byTag)
        {
            var operations = new JsonArray();
            foreach (var op in group) operations.Add(DigestOperation(spec, op));
            tags.Add(new JsonObject
            {
                ["name"] = group.Key,
                ["description"] = tagDescriptions.GetValueOrDefault(group.Key),
                ["operations"] = operations,
            });
        }

        var digest = new JsonObject
        {
            ["baseUrl"] = ProductionServer(spec),
            ["authentication"] = Authentication(spec),
            ["generatedFrom"] = spec["info"]?["version"]?.GetValue<string>(),
            ["tags"] = tags,
        };
        StripNulls(digest);
        return digest;
    }

    /// <summary>
    /// The authentication guide of the MCP documentation server (#396): the header, the <c>ApiKeyAuth</c> description of
    /// the contract (shown as written) and the key scopes.
    /// </summary>
    private static JsonObject Authentication(JsonObject spec)
    {
        var scheme = spec["components"]?["securitySchemes"]?[ApiKeyScheme] as JsonObject
            ?? throw new ApiDocsException($"The contract has no '{ApiKeyScheme}' security scheme.");
        return new JsonObject
        {
            ["header"] = scheme["name"]?.DeepClone() ?? "X-API-Key",
            ["description"] = scheme["description"]?.DeepClone(),
            ["scopes"] = new JsonArray(ReadOnlyScope, ReadWriteScope),
        };
    }

    /// <summary>Scope an API key needs for the operation: <c>ReadOnly</c> for a GET, <c>ReadWrite</c> otherwise (the rule of the contract).</summary>
    public static string RequiredScope(string method) =>
        method.Equals("get", StringComparison.OrdinalIgnoreCase) ? ReadOnlyScope : ReadWriteScope;

    /// <summary>Drops the properties with no value, so the consumers never meet a <c>null</c> description.</summary>
    private static void StripNulls(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Where(p => p.Value is null).Select(p => p.Key).ToList()) obj.Remove(key);
                foreach (var (_, value) in obj) StripNulls(value);
                break;
            case JsonArray arr:
                foreach (var item in arr) StripNulls(item);
                break;
        }
    }

    private static JsonObject DigestOperation(JsonObject spec, SelectedOperation op)
    {
        var o = op.Operation;

        // Path-level parameters first, then operation ones (which override on the same name + location).
        var parameters = new Dictionary<(string, string), JsonObject>();
        foreach (var list in new[] { op.PathItem["parameters"], o["parameters"] })
            foreach (var raw in list as JsonArray ?? [])
                if (Resolve(spec, raw) is JsonObject p)
                    parameters[(p["in"]!.GetValue<string>(), p["name"]!.GetValue<string>())] = p;

        var digest = new JsonObject
        {
            ["anchor"] = op.Anchor,
            ["method"] = op.Method.ToUpperInvariant(),
            ["path"] = op.Path,
            ["operationId"] = o["operationId"]?.DeepClone(),
            ["requiredScope"] = RequiredScope(op.Method),
            ["summary"] = new JsonObject
            {
                ["fr"] = o["summary"]?.GetValue<string>() ?? o[EnglishSummaryExtension]!.GetValue<string>(),
                ["en"] = o[EnglishSummaryExtension]!.GetValue<string>(),
            },
            ["description"] = o["description"]?.DeepClone(),
            ["parameters"] = new JsonArray(parameters.Values.Select(p => (JsonNode)new JsonObject
            {
                ["name"] = p["name"]!.DeepClone(),
                ["in"] = p["in"]!.DeepClone(),
                ["required"] = p["required"]?.GetValue<bool>() ?? p["in"]!.GetValue<string>() == "path",
                ["description"] = p["description"]?.DeepClone(),
                ["schema"] = DigestSchema(spec, p["schema"], []),
            }).ToArray()),
        };

        if (Resolve(spec, o["requestBody"]) is JsonObject body && FirstContent(body) is var (contentType, schema))
        {
            digest["requestBody"] = new JsonObject
            {
                ["required"] = body["required"]?.GetValue<bool>() ?? false,
                ["description"] = body["description"]?.DeepClone(),
                ["contentType"] = contentType,
                ["schema"] = DigestSchema(spec, schema, []),
            };
        }

        var responses = new JsonObject();
        foreach (var (code, raw) in o["responses"] as JsonObject ?? [])
        {
            if (Resolve(spec, raw) is not JsonObject response) continue;
            var entry = new JsonObject { ["description"] = response["description"]?.DeepClone() };
            if (FirstContent(response) is var (responseType, responseSchema))
            {
                entry["contentType"] = responseType;
                entry["schema"] = DigestSchema(spec, responseSchema, []);
            }
            responses[code] = entry;
        }
        digest["responses"] = responses;

        return digest;
    }

    private static (string ContentType, JsonNode? Schema)? FirstContent(JsonObject container)
    {
        foreach (var (contentType, media) in container["content"] as JsonObject ?? [])
            return (contentType, media?["schema"]);
        return null;
    }

    /// <summary>Follows a <c>$ref</c> to a component (parameter, response, request body); returns the node itself otherwise.</summary>
    private static JsonNode? Resolve(JsonObject spec, JsonNode? node)
    {
        for (var hops = 0; node is JsonObject obj && obj["$ref"] is JsonValue r && hops < 8; hops++)
        {
            if (!r.TryGetValue<string>(out var reference) || ParseRef(reference) is not var (section, name)) return null;
            node = spec["components"]?[section]?[name];
        }
        return node;
    }

    /// <summary>
    /// Schema as the reference page shows it: <c>type</c>, <c>format</c>, <c>nullable</c>, <c>enum</c>,
    /// <c>required</c>, <c>properties</c>, <c>items</c>, <c>oneOf</c>/<c>anyOf</c>, <c>additionalProperties</c>
    /// (<c>allOf</c> is merged). A component is inlined with its <c>name</c>; beyond
    /// <see cref="MaxSchemaDepth"/> expansions, or on a cycle, only <c>{ "ref": "Name" }</c> is kept.
    /// </summary>
    internal static JsonNode? DigestSchema(JsonObject spec, JsonNode? schema, IReadOnlyList<string> expanding)
    {
        if (schema is not JsonObject node) return null;

        string? name = null;
        if (node["$ref"] is JsonValue r && r.TryGetValue<string>(out var reference))
        {
            if (ParseRef(reference) is not var (section, refName) || section != "schemas")
                return new JsonObject { ["ref"] = reference.Split('/').Last() };
            if (expanding.Count >= MaxSchemaDepth || expanding.Contains(refName))
                return new JsonObject { ["ref"] = refName };
            if (spec["components"]?["schemas"]?[refName] is not JsonObject target)
                return new JsonObject { ["ref"] = refName };
            name = refName;
            expanding = [.. expanding, refName];
            node = target;
        }

        var result = new JsonObject();
        if (name is not null) result["name"] = name;
        Copy(node, result, "type", "format", "nullable", "description");

        if (node["enum"] is JsonArray values) result["enum"] = values.DeepClone();

        var properties = new JsonObject();
        var required = new List<string>();
        MergeObject(spec, node, expanding, properties, required, result);
        if (properties.Count > 0) result["properties"] = properties;
        if (required.Count > 0) result["required"] = new JsonArray(required.Distinct().Select(n => (JsonNode)n).ToArray());

        if (node["items"] is { } items) result["items"] = DigestSchema(spec, items, expanding);
        if (node["additionalProperties"] is JsonObject additional) result["additionalProperties"] = DigestSchema(spec, additional, expanding);
        foreach (var key in new[] { "oneOf", "anyOf" })
            if (node[key] is JsonArray alternatives)
                result[key] = new JsonArray(alternatives.Select(a => DigestSchema(spec, a, expanding)).ToArray());

        return result;
    }

    /// <summary>Properties and required names of a schema, with its <c>allOf</c> members merged in.</summary>
    private static void MergeObject(JsonObject spec, JsonObject node, IReadOnlyList<string> expanding, JsonObject properties, List<string> required, JsonObject result)
    {
        foreach (var member in node["allOf"] as JsonArray ?? [])
        {
            var digested = DigestSchema(spec, member, expanding) as JsonObject;
            if (digested is null) continue;
            if (digested["ref"] is not null) // cut (depth or cycle): keep the reference, the page shows the name
            {
                var cut = result["allOf"] as JsonArray ?? [];
                cut.Add(digested);
                result["allOf"] = cut;
                continue;
            }
            foreach (var (key, value) in digested["properties"] as JsonObject ?? [])
                properties[key] = value?.DeepClone();
            foreach (var n in digested["required"] as JsonArray ?? [])
                required.Add(n!.GetValue<string>());
            foreach (var key in new[] { "type", "description" })
                if (result[key] is null && digested[key] is { } v) result[key] = v.DeepClone();
        }

        foreach (var (key, value) in node["properties"] as JsonObject ?? [])
            properties[key] = DigestSchema(spec, value, expanding);
        foreach (var n in node["required"] as JsonArray ?? [])
            required.Add(n!.GetValue<string>());
    }

    private static void Copy(JsonObject from, JsonObject to, params string[] keys)
    {
        foreach (var key in keys)
            if (from[key] is { } value) to[key] = value.DeepClone();
    }

    // ------------------------------------------------------------------ anchors

    /// <summary>
    /// Stable anchor of an operation, a public contract (deep links, the MCP documentation server):
    /// <c>op-{method}-{path}</c> lower-cased, braces removed, anything but <c>[a-z0-9]</c> becomes <c>-</c>, runs collapsed.
    /// <c>GET /houses/{houseId}/devices</c> → <c>op-get-houses-houseid-devices</c>.
    /// </summary>
    public static string Anchor(string method, string path)
    {
        var raw = $"{method}-{path}".ToLowerInvariant().Replace("{", "").Replace("}", "");
        return "op-" + Regex.Replace(raw, "[^a-z0-9]+", "-").Trim('-');
    }

    // ------------------------------------------------------------------ files

    /// <summary>Generates both artifacts in <paramref name="outputDirectory"/> (created when needed).</summary>
    public static void Generate(string specPath, string outputDirectory)
    {
        var spec = Load(File.ReadAllText(specPath));
        var selected = Select(spec);

        Directory.CreateDirectory(outputDirectory);
        Write(Path.Combine(outputDirectory, ContractFileName), Prune(spec, selected), Indented);
        Write(Path.Combine(outputDirectory, ReferenceFileName), Digest(spec, selected), Compact);
    }

    private static void Write(string path, JsonNode node, JsonSerializerOptions options) =>
        File.WriteAllText(path, node.ToJsonString(options) + "\n", new UTF8Encoding(false));
}
