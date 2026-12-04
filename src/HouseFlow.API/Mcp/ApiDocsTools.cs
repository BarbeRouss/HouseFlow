using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace HouseFlow.API.Mcp;

/// <summary>
/// Tools of the MCP documentation server (<c>/mcp-docs</c>, #396): the public API documentation, the same content as
/// the <c>/developers/api</c> page (<see cref="ApiDocsCatalog"/>). Anonymous and read-only: no user, no credential, no
/// database (no <see cref="McpCaller"/>, so no <c>AuditLogs</c> row). Descriptions are read by the LLM: they say what
/// each tool returns and how to chain them.
/// </summary>
[McpServerToolType]
public sealed class ApiDocsTools(ApiDocsCatalog catalog)
{
    public const string ListOperationsName = "list_operations";
    public const string GetOperationName = "get_operation";
    public const string SearchDocumentationName = "search_documentation";
    public const string GetAuthenticationGuideName = "get_authentication_guide";

    /// <summary>The names of the tools of this server: the data server (<c>/mcp</c>) exposes none of them.</summary>
    public static readonly IReadOnlySet<string> ToolNames = new HashSet<string>(StringComparer.Ordinal)
    {
        ListOperationsName, GetOperationName, SearchDocumentationName, GetAuthenticationGuideName
    };

    [McpServerTool(Name = ListOperationsName, Title = "List API operations", ReadOnly = true, Destructive = false), Description(
        "Lists the operations of the HouseFlow REST API that can be called with an API key (id, method, path, tag, " +
        "required scope, summary in French and English), in documentation order. Optionally filtered by tag. " +
        "Paginated: page starts at 1, pageSize defaults to 20 (maximum 50, larger values are clamped); " +
        "'nextPage' is null on the last page. Use an operationId with get_operation for the full details.")]
    public ApiDocsPage<ApiDocsOperationSummary> ListOperations(
        [Description("Only the operations of this tag (e.g. 'Houses'). Case-insensitive.")] string? tag = null,
        [Description("Page number, from 1 (default 1).")] int? page = null,
        [Description("Operations per page (1-50, default 20).")] int? pageSize = null) =>
        catalog.List(tag, page, pageSize);

    [McpServerTool(Name = GetOperationName, Title = "Get API operation", ReadOnly = true, Destructive = false), Description(
        "Full documentation of one operation of the HouseFlow REST API: method, path and full URL, summaries, " +
        "description, parameters, request body, response schemas by status code and the API key scope it requires " +
        "('ReadOnly' or 'ReadWrite'). Use an operationId from list_operations or search_documentation.")]
    public JsonObject GetOperation(
        [Description("Id of the operation, e.g. 'getHouses'.")] string operationId) =>
        catalog.Get(operationId)
        ?? throw new McpException($"Operation '{operationId}' not found. Use list_operations or search_documentation to find a valid operationId.");

    [McpServerTool(Name = SearchDocumentationName, Title = "Search API documentation", ReadOnly = true, Destructive = false), Description(
        "Searches the API documentation by keyword. Case- and accent-insensitive; an operation matches when it mentions " +
        "every word of the query in its id, method, path, tag, summaries (French and English) or description. " +
        "Returns the same list as list_operations (paginated: page from 1, pageSize default 20, maximum 50). " +
        "No match: an empty list with an explanatory 'message'.")]
    public ApiDocsPage<ApiDocsOperationSummary> SearchDocumentation(
        [Description("Keywords, e.g. 'devices' or 'create house'. At most 200 characters.")] string query,
        [Description("Page number, from 1 (default 1).")] int? page = null,
        [Description("Results per page (1-50, default 20).")] int? pageSize = null)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new McpException("'query' is required. Pass one or more keywords, e.g. 'houses'.");
        if (query.Trim().Length > ApiDocsCatalog.MaxQueryLength)
            throw new McpException($"'query' is too long (maximum {ApiDocsCatalog.MaxQueryLength} characters).");
        return catalog.Search(query, page, pageSize);
    }

    [McpServerTool(Name = GetAuthenticationGuideName, Title = "Get API authentication guide", ReadOnly = true, Destructive = false), Description(
        "How to authenticate against the HouseFlow REST API: the base URL, the header that carries the API key, " +
        "how a key is created and what its scope ('ReadOnly' or 'ReadWrite') allows. Read it before calling the API.")]
    public object GetAuthenticationGuide() => new { catalog.BaseUrl, catalog.Authentication };
}
