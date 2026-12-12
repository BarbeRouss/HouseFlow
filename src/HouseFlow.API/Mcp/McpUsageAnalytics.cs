using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using HouseFlow.API.Analytics;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace HouseFlow.API.Mcp;

/// <summary>
/// Usage measure of the MCP servers (issue #451): one <c>$mcp_tool_call</c> event per tool call, in the format of
/// PostHog MCP Analytics (there is no .NET SDK for it, the events are the documented ones). A single call-tool filter
/// around every tool, so a new tool is measured with no extra code.
/// <para>What is sent is chosen to be anonymous by construction: the server is stateless (no session, no user), so the
/// <c>distinct_id</c> is a random value drawn for each call and no person profile is created. Never an argument value, a
/// response, an error message, an account or token identifier or an IP address: only the tool, the server, the client
/// software, the duration and a fixed error code.</para>
/// </summary>
public static class McpUsageAnalytics
{
    public const string Source = "posthog_mcp_analytics";
    public const string ToolCallEvent = "$mcp_tool_call";
    public const string UnknownToolEvent = "$mcp_unknown_tool";
    public const string ExceptionEvent = "$exception";

    public const string ErrorValidation = "validation";
    public const string ErrorTool = "tool_error";
    public const string ErrorCancelled = "cancelled";
    public const string ErrorInternal = "internal";

    private const int MaxUnknownToolName = 100;
    private const int MaxClientValue = 256;
    private const int MaxParameterNames = 20;
    private static readonly Regex ParameterName = new("^[A-Za-z_][A-Za-z0-9_]{0,63}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Wires the measure around every <c>tools/call</c>. It has to be registered BEFORE the argument validation: the first
    /// filter registered is the outermost one, so a validation error is inside the measure and counted.
    /// </summary>
    public static IMcpServerBuilder WithUsageAnalytics(this IMcpServerBuilder builder) =>
        builder.WithRequestFilters(filters => filters.AddCallToolFilter(next => async (context, cancellationToken) =>
        {
            var sink = context.Services?.GetService<IProductEventSink>();
            if (sink is null or NullProductEventSink)
                return await next(context, cancellationToken);

            var call = Describe(context);
            return await RunAsync(call, sink, TimeProvider.System, () => next(context, cancellationToken));
        }));

    /// <summary>What the measure knows of a call. The argument values are used to find out whether the validation fails, and never leave.</summary>
    public sealed record Call(
        string? Tool,
        bool KnownTool,
        string ServerName,
        string? ServerVersion,
        IDictionary<string, JsonElement>? Arguments,
        string? ClientName,
        string? ClientVersion,
        string? ProtocolVersion,
        string? UserAgent,
        string? VendorClient);

    /// <summary>
    /// Runs the tool and reports it. The result (or the exception) is the tool's own, unchanged; whatever goes wrong in the
    /// measure is swallowed.
    /// </summary>
    public static async ValueTask<CallToolResult> RunAsync(
        Call call, IProductEventSink sink, TimeProvider clock, Func<ValueTask<CallToolResult>> next)
    {
        if (!call.KnownTool)
        {
            Report(() => sink.Enqueue(UnknownToolEvent, NewSessionId(), UnknownToolProperties(call)));
            return await next();
        }

        var startedAt = clock.GetUtcNow();
        var started = clock.GetTimestamp();
        var invalidArguments = Safely(() => McpArgumentValidation.Validate(call.Tool, call.Arguments) is not null);

        CallToolResult result;
        try
        {
            result = await next();
        }
        catch (OperationCanceledException)
        {
            Report(() => EmitCall(sink, call, startedAt, clock.GetElapsedTime(started), ErrorCancelled));
            throw;
        }
        catch
        {
            Report(() => EmitCall(sink, call, startedAt, clock.GetElapsedTime(started), ErrorInternal));
            throw;
        }

        var error = result.IsError == true ? (invalidArguments ? ErrorValidation : ErrorTool) : null;
        Report(() => EmitCall(sink, call, startedAt, clock.GetElapsedTime(started), error));
        return result;
    }

    private static void EmitCall(IProductEventSink sink, Call call, DateTimeOffset startedAt, TimeSpan duration, string? errorType)
    {
        var sessionId = NewSessionId();
        var properties = CommonProperties(call, sessionId);
        properties["$mcp_tool_name"] = call.Tool!;
        properties["$mcp_resource_name"] = call.Tool!;
        properties["$mcp_is_error"] = errorType is not null;
        properties["$mcp_duration_ms"] = (long)Math.Round(duration.TotalMilliseconds);
        properties["$mcp_parameter_names"] = ParameterNames(call.Arguments);
        if (errorType is not null)
        {
            // The code, never the text: our messages repeat names and values the user typed.
            properties["$mcp_error_type"] = errorType;
            properties["$mcp_error_message"] = errorType;
        }
        sink.Enqueue(ToolCallEvent, sessionId, properties, startedAt);

        if (errorType is null) return;
        sink.Enqueue(ExceptionEvent, sessionId, new Dictionary<string, object>
        {
            ["$process_person_profile"] = false,
            ["$geoip_disable"] = true,
            ["$session_id"] = sessionId,
            ["$mcp_tool_name"] = call.Tool!,
            ["$exception_source"] = "mcp.tool_call",
            ["$exception_list"] = new[] { new Dictionary<string, object> { ["type"] = errorType, ["value"] = errorType } }
        }, startedAt);
    }

    private static Dictionary<string, object> UnknownToolProperties(Call call)
    {
        var properties = new Dictionary<string, object>
        {
            ["$mcp_source"] = Source,
            ["$process_person_profile"] = false,
            ["$geoip_disable"] = true,
            ["$mcp_server_name"] = call.ServerName,
            // The name comes from the client: cut.
            ["$mcp_requested_tool_name"] = Truncate(call.Tool ?? string.Empty, MaxUnknownToolName)!
        };
        return properties;
    }

    private static Dictionary<string, object> CommonProperties(Call call, string sessionId)
    {
        var properties = new Dictionary<string, object>
        {
            ["$mcp_source"] = Source,
            ["$process_person_profile"] = false,
            ["$geoip_disable"] = true,
            ["$session_id"] = sessionId,
            ["$mcp_server_name"] = call.ServerName
        };
        // Everything below comes from the client or the request headers: cut, and left out when absent.
        Add(properties, "$mcp_server_version", call.ServerVersion);
        Add(properties, "$mcp_client_name", call.ClientName);
        Add(properties, "$mcp_client_version", call.ClientVersion);
        Add(properties, "$mcp_protocol_version", call.ProtocolVersion);
        Add(properties, "$mcp_client_user_agent", call.UserAgent);
        Add(properties, "$mcp_vendor_client", call.VendorClient);
        return properties;
    }

    private static void Add(Dictionary<string, object> properties, string key, string? value)
    {
        var text = Truncate(value, MaxClientValue);
        if (!string.IsNullOrWhiteSpace(text)) properties[key] = text;
    }

    /// <summary>The names (not the values) of the arguments, sorted. They come from the client: only plain identifiers, few of them.</summary>
    private static string[] ParameterNames(IDictionary<string, JsonElement>? arguments) =>
        arguments is null
            ? []
            : [.. arguments.Keys.Where(k => ParameterName.IsMatch(k)).OrderBy(k => k, StringComparer.Ordinal).Take(MaxParameterNames)];

    /// <summary>The fresh random id of a call: with no session on the server, nothing links two calls, nor a call to a person.</summary>
    private static string NewSessionId() => "ses_" + Guid.NewGuid().ToString("N");

    private static string? Truncate(string? value, int max) => value is { Length: > 0 } && value.Length > max ? value[..max] : value;

    private static void Report(Action emit)
    {
        try
        {
            emit();
        }
        catch
        {
            // Measuring never changes what the client receives.
        }
    }

    private static bool Safely(Func<bool> check)
    {
        try
        {
            return check();
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Reads what the measure needs from the request context. Never throws: an unreadable detail is simply absent.</summary>
    private static Call Describe(RequestContext<CallToolRequestParams> context)
    {
        string? tool = null;
        IDictionary<string, JsonElement>? arguments = null;
        var serverName = "houseflow";
        string? serverVersion = null;
        var known = true;
        string? clientName = null, clientVersion = null, protocolVersion = null, userAgent = null, vendor = null;

        try
        {
            tool = context.Params?.Name;
            arguments = context.Params?.Arguments;

            var options = context.Server?.ServerOptions;
            if (options?.ServerInfo is { } info)
            {
                serverName = info.Name;
                serverVersion = info.Version;
            }
            if (options?.ToolCollection is { } tools)
                known = tool is not null && tools.Any(t => t.ProtocolTool.Name == tool);

            var meta = context.Params?.Meta;
            if (meta?["io.modelcontextprotocol/clientInfo"] is JsonObject clientInfo)
            {
                clientName = AsString(clientInfo["name"]);
                clientVersion = AsString(clientInfo["version"]);
            }
            protocolVersion = AsString(meta?["io.modelcontextprotocol/protocolVersion"]);

            var headers = context.Services?.GetService<IHttpContextAccessor>()?.HttpContext?.Request.Headers;
            if (headers is not null)
            {
                userAgent = headers.UserAgent.ToString();
                vendor = headers["X-Anthropic-Client"].ToString();
                protocolVersion ??= headers["MCP-Protocol-Version"].ToString();
            }
        }
        catch
        {
            // Partial description: sent as is.
        }

        return new Call(tool, known, serverName, serverVersion, arguments, clientName, clientVersion, protocolVersion, userAgent, vendor);
    }

    private static string? AsString(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
