using System.Text.Json;

namespace HouseFlow.Web.Features.Developers;

// Model of wwwroot/developers/api-reference.json, generated at build time from specs/openapi.yaml by
// tools/HouseFlow.ApiDocs (format documented in its README). Plain classes, no Blazor dependency: the unit
// tests compile this file by link and read the generator's real output through it.

/// <summary>The whole reference: production base URL and the documented operations grouped by tag.</summary>
public sealed class ApiReference
{
    public string BaseUrl { get; set; } = "";
    public string? GeneratedFrom { get; set; }
    public List<ApiTagDoc> Tags { get; set; } = [];

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static ApiReference Parse(string json) =>
        JsonSerializer.Deserialize<ApiReference>(json, JsonOptions) ?? new ApiReference();
}

public sealed class ApiTagDoc
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public List<ApiOperationDoc> Operations { get; set; } = [];

    /// <summary>Anchor of the tag heading in the page (the operations have their own).</summary>
    public string Anchor => "tag-" + new string(Name.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
}

public sealed class ApiText
{
    public string Fr { get; set; } = "";
    public string En { get; set; } = "";
}

public sealed class ApiOperationDoc
{
    public string Anchor { get; set; } = "";
    public string Method { get; set; } = "";
    public string Path { get; set; } = "";
    public string? OperationId { get; set; }
    public ApiText Summary { get; set; } = new();
    public string? Description { get; set; }
    public List<ApiParameterDoc> Parameters { get; set; } = [];
    public ApiBodyDoc? RequestBody { get; set; }
    public Dictionary<string, ApiResponseDoc> Responses { get; set; } = [];

    /// <summary>Operation title in the page language: the French <c>summary</c> or the English <c>x-summary-en</c>.</summary>
    public string SummaryFor(string locale) => locale == "en" ? Summary.En : Summary.Fr;
}

public sealed class ApiParameterDoc
{
    public string Name { get; set; } = "";
    public string In { get; set; } = "";
    public bool Required { get; set; }
    public string? Description { get; set; }
    public ApiSchemaDoc? Schema { get; set; }
}

public sealed class ApiBodyDoc
{
    public bool Required { get; set; }
    public string? Description { get; set; }
    public string ContentType { get; set; } = "";
    public ApiSchemaDoc? Schema { get; set; }
}

public sealed class ApiResponseDoc
{
    public string? Description { get; set; }
    public string? ContentType { get; set; }
    public ApiSchemaDoc? Schema { get; set; }
}

/// <summary>A digested schema: inlined up to the generator's depth, then only <see cref="Ref"/> (the schema name).</summary>
public sealed class ApiSchemaDoc
{
    /// <summary>Name of the component this schema was inlined from.</summary>
    public string? Name { get; set; }

    /// <summary>Set alone when the generator cut the expansion (depth or cycle).</summary>
    public string? Ref { get; set; }

    public string? Type { get; set; }
    public string? Format { get; set; }
    public bool Nullable { get; set; }
    public string? Description { get; set; }
    public List<JsonElement>? Enum { get; set; }
    public List<string>? Required { get; set; }
    public Dictionary<string, ApiSchemaDoc>? Properties { get; set; }
    public ApiSchemaDoc? Items { get; set; }
    public ApiSchemaDoc? AdditionalProperties { get; set; }
    public List<ApiSchemaDoc>? OneOf { get; set; }
    public List<ApiSchemaDoc>? AnyOf { get; set; }
    public List<ApiSchemaDoc>? AllOf { get; set; }

    public bool IsRequired(string property) => Required?.Contains(property) == true;

    /// <summary>Short type as written in the table: <c>string (uuid)</c>, <c>House[]</c>, <c>object</c>, <c>ScheduleMode</c>.</summary>
    public string TypeLabel()
    {
        var label =
            Ref
            ?? (Type == "array" ? (Items?.TypeLabel() ?? "any") + "[]" : null)
            ?? Name
            ?? (AdditionalProperties is not null && Properties is null ? $"map<string, {AdditionalProperties.TypeLabel()}>" : null)
            ?? (OneOf is not null || AnyOf is not null ? "oneOf" : null)
            ?? Type
            ?? (Properties is not null ? "object" : "any");

        if (Ref is null && Name is null && Type is not (null or "array") && Format is not null && label == Type)
            label += $" ({Format})";
        return Nullable ? label + "?" : label;
    }

    /// <summary>The values of an enum, as text.</summary>
    public IEnumerable<string> EnumValues() => Enum?.Select(v => v.ToString()) ?? [];

    /// <summary>True when the schema has something to expand under its line (properties, items with properties, alternatives).</summary>
    public bool HasChildren => Properties is { Count: > 0 } || Items?.HasChildren == true || OneOf is { Count: > 0 } || AnyOf is { Count: > 0 }
                               || AllOf is { Count: > 0 } || AdditionalProperties?.HasChildren == true;
}
