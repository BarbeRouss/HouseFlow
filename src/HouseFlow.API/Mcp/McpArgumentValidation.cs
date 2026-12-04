using System.Reflection;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace HouseFlow.API.Mcp;

/// <summary>
/// Checks the arguments of a tool call before the SDK binds them. A parameter the SDK cannot bind (id that is not a
/// GUID, required parameter missing, wrong JSON type) comes back as a generic "An error occurred invoking '&lt;tool&gt;'"
/// that names nothing; here the error names the parameter and, for an id, the tool that returns valid ones. The
/// parameters are read by reflection from <see cref="HouseFlowTools"/>, so the tools' input schemas are unchanged
/// and there is no per-tool list to maintain.
/// </summary>
public static class McpArgumentValidation
{
    /// <summary>For each id parameter, the tool that returns valid values. A new id parameter needs an entry (unit test).</summary>
    public static readonly IReadOnlyDictionary<string, string> IdHints = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["houseId"] = "list_houses",
        ["deviceId"] = "list_devices",
        ["maintenanceTypeId"] = "get_device",
        ["interventionId"] = "list_interventions"
    };

    private sealed record Parameter(string Name, Type Type, bool Required);

    private static readonly Lazy<IReadOnlyDictionary<string, Parameter[]>> Tools = new(Discover);

    /// <summary>Wires the validation in front of every <c>tools/call</c> and returns our tool errors as they are written.</summary>
    public static IMcpServerBuilder WithArgumentValidation(this IMcpServerBuilder builder) =>
        builder.WithRequestFilters(filters => filters.AddCallToolFilter(next => (context, cancellationToken) =>
            RunAsync(context.Params?.Name, context.Params?.Arguments, () => next(context, cancellationToken))));

    /// <summary>
    /// Validates the arguments, then runs the tool. The SDK turns an <c>McpException</c> into
    /// "An error occurred invoking '&lt;tool&gt;': &lt;message&gt;" in a handler that wraps the filters, so the exception is
    /// caught here to return its message as is: our messages are written for the model and already say what to do. Any
    /// other exception is left to the SDK, whose generic text hides its details.
    /// </summary>
    public static async ValueTask<CallToolResult> RunAsync(
        string? tool, IDictionary<string, JsonElement>? arguments, Func<ValueTask<CallToolResult>> next)
    {
        var error = Validate(tool, arguments);
        if (error is not null)
            return ErrorResult(error);

        try
        {
            return await next();
        }
        catch (McpException e) when (e is not McpProtocolException)
        {
            return ErrorResult(e.Message);
        }
    }

    private static CallToolResult ErrorResult(string message) =>
        new() { IsError = true, Content = [new TextContentBlock { Text = message }] };

    /// <summary>The error message for the arguments of a call, or null when they can be bound. Unknown tools are left to the SDK.</summary>
    public static string? Validate(string? tool, IDictionary<string, JsonElement>? arguments)
    {
        if (tool is null || !Tools.Value.TryGetValue(tool, out var parameters))
            return null;

        foreach (var parameter in parameters)
        {
            var present = arguments is not null && arguments.TryGetValue(parameter.Name, out var value) && value.ValueKind != JsonValueKind.Undefined;
            var element = present ? arguments![parameter.Name] : default;
            if (!present || element.ValueKind == JsonValueKind.Null)
            {
                if (parameter.Required) return Required(parameter);
                continue;
            }
            var error = TypeError(parameter, element);
            if (error is not null) return error;
        }
        return null;
    }

    private static string Required(Parameter parameter) =>
        IdHints.TryGetValue(parameter.Name, out var hint)
            ? $"'{parameter.Name}' is required. Call {hint} to get valid ids."
            : $"'{parameter.Name}' is required.";

    private static string? TypeError(Parameter parameter, JsonElement value)
    {
        var type = Nullable.GetUnderlyingType(parameter.Type) ?? parameter.Type;
        if (type == typeof(Guid))
        {
            if (value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out _)) return null;
            return IdHints.TryGetValue(parameter.Name, out var hint)
                ? $"'{parameter.Name}' must be a valid id. Call {hint} to get valid ids."
                : $"'{parameter.Name}' must be a valid id.";
        }
        if (type == typeof(string))
            return value.ValueKind == JsonValueKind.String ? null : $"'{parameter.Name}' must be a string.";
        if (type == typeof(int))
            return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out _) ? null : $"'{parameter.Name}' must be an integer.";
        if (type == typeof(decimal))
            return value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out _) ? null : $"'{parameter.Name}' must be a number.";
        return null;
    }

    private static IReadOnlyDictionary<string, Parameter[]> Discover()
    {
        var tools = new Dictionary<string, Parameter[]>(StringComparer.Ordinal);
        foreach (var method in typeof(HouseFlowTools).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            var attribute = method.GetCustomAttribute<McpServerToolAttribute>();
            if (attribute?.Name is null) continue;
            tools[attribute.Name] = [.. method.GetParameters()
                .Where(p => p.ParameterType != typeof(CancellationToken) && p.Name is not null)
                .Select(p => new Parameter(p.Name!, p.ParameterType, !p.HasDefaultValue))];
        }
        return tools;
    }

    /// <summary>Id parameters of the tools, for the test that every one has a hint.</summary>
    public static IEnumerable<(string Tool, string Parameter)> IdParameters() =>
        Tools.Value.SelectMany(t => t.Value
            .Where(p => (Nullable.GetUnderlyingType(p.Type) ?? p.Type) == typeof(Guid))
            .Select(p => (t.Key, p.Name)));
}
