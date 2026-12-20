using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using FluentAssertions;
using HouseFlow.API.Controllers;
using HouseFlow.ApiDocs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace HouseFlow.IntegrationTests.Authorization;

/// <summary>
/// The guard of the REST authorization matrix (#529): the table, the routes of the API and the contract
/// <c>specs/openapi.yaml</c> must say the same thing, so that an operation added later cannot go without
/// an authorization test.
/// <para>
/// The API runs out-of-process under Aspire, so its <c>EndpointDataSource</c> is not reachable from a test:
/// the REST routes are read from the controllers of the API assembly (the same way as
/// <c>ApiKeySecurityContractTests</c>), and the endpoints that are not controllers are watched in the source
/// of the API (<see cref="NonControllerEndpoints_AreAllNamedExclusions"/>).
/// </para>
/// </summary>
public class RestRouteCompletenessTests
{
    private const string ApiPrefix = "/api/v1";

    /// <summary>
    /// What is left out of the matrix, and why. Closed list: <c>/health</c>, <c>/alive</c>, OpenAPI, <c>/mcp</c> and its
    /// metadata routes (the MCP tools are #530), the OpenIddict endpoints <c>/connect/*</c> and <c>/.well-known/*</c>
    /// (tested in <c>OAuth/</c>). No route of <c>/api/v1</c> can be excluded.
    /// </summary>
    /// <param name="Name">Short name.</param>
    /// <param name="Reason">Why it is not part of the REST matrix.</param>
    /// <param name="ControllerRoutePrefix">For the endpoints that are controller actions: the prefix of their routes, which must still match a real action.</param>
    /// <param name="SourceMarkers">For the others: text that must still appear in the source of the API, where the endpoint is registered.</param>
    private sealed record Exclusion(string Name, string Reason, string? ControllerRoutePrefix, params string[] SourceMarkers);

    private static readonly Exclusion[] Exclusions =
    [
        new("/health", "liveness probe, no data", null, "MapHealthChecks(\"/health\""),
        new("/alive", "liveness probe, no data", null, "MapHealthChecks(\"/alive\""),
        new("OpenAPI", "generated description of the API, development only", null, "UseOpenApi(", "UseSwaggerUi("),
        new("/mcp", "MCP tools: covered by the MCP matrix (#530)", null, "MapHouseFlowMcp(", "MapMcp(OAuthResources.McpPath", "MapMcp(DocsPath"),
        new("/.well-known/oauth-protected-resource", "MCP metadata route: covered by #530", null, "MapGet(ProtectedResourceMetadataPath"),
        new("/.well-known/oauth-authorization-server + openid-configuration", "OpenIddict metadata: tested in OAuth/", null, "SetConfigurationEndpointUris(\".well-known/"),
        new("/connect/*", "OpenIddict protocol endpoints: tested in OAuth/", "/connect"),
    ];

    private static readonly Regex NonControllerRegistration =
        new(@"\.(Map[A-Za-z]*|UseOpenApi|UseSwaggerUi)\(", RegexOptions.Compiled);

    private sealed record RouteInfo(string Method, string Path, string Source)
    {
        public string Key => $"{Method} {Path}";
    }

    // ------------------------------------------------------------------------------------------ sources

    private static DirectoryInfo RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "specs", "openapi.yaml"))) dir = dir.Parent;
        dir.Should().NotBeNull("specs/openapi.yaml must be found by walking up from the test binaries");
        return dir!;
    }

    private sealed record ContractOperation(string Method, string Path, bool Internal, bool ListsApiKey, bool HasSecurity)
    {
        public string Key => $"{Method} {Path}";
    }

    private static readonly Lazy<List<ContractOperation>> Contract = new(() =>
    {
        var spec = ApiDocsGenerator.Load(File.ReadAllText(Path.Combine(RepositoryRoot().FullName, "specs", "openapi.yaml")));
        var operations = new List<ContractOperation>();
        foreach (var (path, item) in spec["paths"]!.AsObject())
        {
            foreach (var (verb, node) in item!.AsObject())
            {
                if (verb is not ("get" or "post" or "put" or "delete" or "patch")) continue;
                var operation = node!.AsObject();
                var security = operation["security"] as JsonArray;
                operations.Add(new ContractOperation(
                    verb.ToUpperInvariant(),
                    Normalize(path),
                    operation["x-internal"]?.GetValue<bool>() == true,
                    security?.Any(requirement => requirement!.AsObject().ContainsKey("ApiKeyAuth")) == true,
                    security is { Count: > 0 }));
            }
        }
        return operations;
    });

    private static IEnumerable<RouteInfo> ControllerRoutes() =>
        typeof(ApiKeysController).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(controller =>
            {
                var classRoute = controller.GetCustomAttributes<RouteAttribute>(inherit: true).FirstOrDefault()?.Template;
                return controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    .Where(m => m.GetCustomAttribute<NonActionAttribute>() == null)
                    .SelectMany(m =>
                    {
                        // An override of a generated base carries no attribute itself: the verb and the [Route] come from the abstract operation.
                        var methodRoute = m.GetCustomAttributes<RouteAttribute>(inherit: true).FirstOrDefault()?.Template;
                        return m.GetCustomAttributes<HttpMethodAttribute>(inherit: true)
                            .SelectMany(http => http.HttpMethods.Select(verb =>
                                new RouteInfo(verb.ToUpperInvariant(), Normalize(Combine(classRoute, http.Template ?? methodRoute)), $"{controller.Name}.{m.Name}")));
                    });
            })
            .ToList();

    private static string Combine(string? classRoute, string? methodTemplate)
    {
        if (methodTemplate != null && (methodTemplate.StartsWith("~/") || methodTemplate.StartsWith('/')))
            return methodTemplate.TrimStart('~');
        return string.Join('/', new[] { classRoute, methodTemplate }.Where(s => !string.IsNullOrEmpty(s)));
    }

    /// <summary>Strips <c>/api/v1</c>, route constraints and parameter names: <c>/devices/{}</c>.</summary>
    private static string Normalize(string template)
    {
        var path = "/" + template.Trim('/');
        path = Regex.Replace(path, @"\{[^}]*\}", "{}");
        if (path.StartsWith(ApiPrefix, StringComparison.OrdinalIgnoreCase)) path = path[ApiPrefix.Length..];
        return path.Length == 0 ? "/" : path.TrimEnd('/').ToLowerInvariant();
    }

    private static IEnumerable<RouteInfo> RestRoutes() =>
        ControllerRoutes().Where(r => !Exclusions.Any(e => e.ControllerRoutePrefix is { } prefix
            && (r.Path.StartsWith(prefix, StringComparison.Ordinal))));

    private static IEnumerable<string> TableKeys() => RestAuthorizationMatrix.Rows.Select(r => $"{r.Method} {Normalize(r.Path)}");

    // ------------------------------------------------------------------------------------------ routes, table, contract

    [Fact]
    public void EveryRestRoute_IsInTheAuthorizationTable()
    {
        var table = TableKeys().ToHashSet();

        var missing = RestRoutes().Where(r => !table.Contains(r.Key)).Select(r => $"{r.Key} ({r.Source})").ToList();

        missing.Should().BeEmpty("every route needs a row in RestAuthorizationMatrix, for each of the nine actors; missing: {0}",
            string.Join(", ", missing));
    }

    [Fact]
    public void EveryRowOfTheTable_IsARealRoute()
    {
        var routes = RestRoutes().Select(r => r.Key).ToHashSet();

        var stale = TableKeys().Where(k => !routes.Contains(k)).ToList();

        stale.Should().BeEmpty("the table cites routes that no longer exist: {0}", string.Join(", ", stale));
    }

    [Fact]
    public void TheTable_AndTheContract_ListTheSameOperations()
    {
        var table = TableKeys().ToList();
        var contract = Contract.Value.Select(o => o.Key).ToList();

        contract.Should().NotBeEmpty();
        table.Should().OnlyHaveUniqueItems("an operation has one row");
        contract.Where(k => !table.Contains(k)).Should().BeEmpty("operations of specs/openapi.yaml with no row in the table");
        table.Where(k => !contract.Contains(k)).Should().BeEmpty("rows of the table with no operation in specs/openapi.yaml");
    }

    [Fact]
    public void EveryRoute_IsInTheContract()
    {
        // Routes, table and contract stay aligned: a route the table knows but the contract does not describe is a contract drift.
        var contract = Contract.Value.Select(o => o.Key).ToHashSet();

        var undocumented = RestRoutes().Where(r => !contract.Contains(r.Key)).Select(r => $"{r.Key} ({r.Source})").ToList();

        undocumented.Should().BeEmpty("routes of the API missing from specs/openapi.yaml: {0}", string.Join(", ", undocumented));
    }

    // ------------------------------------------------------------------------------------------ the table itself

    [Fact]
    public void EveryCell_IsFilled_WithAnExpectationAndItsReason()
    {
        foreach (var row in RestAuthorizationMatrix.Rows)
        {
            foreach (var actor in Enum.GetValues<Actor>())
            {
                row.Expectations.Should().ContainKey(actor, $"{row.Key} has no cell for {actor}");
                var cell = row.Expectations[actor];
                switch (cell)
                {
                    case Expect.Status status:
                        status.Code.Should().BeInRange(200, 599, $"{row.CaseKey(actor)}");
                        break;
                    case Expect.NotApplicable na:
                        na.Reason.Should().NotBeNullOrWhiteSpace($"{row.CaseKey(actor)} is « not applicable » without a reason");
                        row.Family.Should().NotBe(Family.House, $"{row.CaseKey(actor)}: the four house roles all apply to a house operation");
                        break;
                    case Expect.KnownGap gap:
                        gap.Issue.Should().BePositive($"{row.CaseKey(actor)}: a known gap names the issue that tracks it");
                        gap.Reason.Should().NotBeNullOrWhiteSpace();
                        break;
                    default:
                        Assert.Fail($"{row.CaseKey(actor)}: empty cell");
                        break;
                }
            }
            row.Expectations.Keys.Should().BeEquivalentTo(Enum.GetValues<Actor>());
        }
    }

    [Fact]
    public void TheTable_FollowsTheContractOnApiKeys()
    {
        var contract = Contract.Value.ToDictionary(o => o.Key);
        contract.Values.Count(o => o.Internal).Should().BeGreaterThan(0, "the contract marks operations x-internal");

        foreach (var row in RestAuthorizationMatrix.Rows)
        {
            var operation = contract[$"{row.Method} {Normalize(row.Path)}"];

            foreach (var key in new[] { Actor.ApiKeyReadOnly, Actor.ApiKeyReadWrite })
            {
                var code = row.Expectations[key] switch { Expect.Status s => s.Code, Expect.KnownGap g => g.Code, _ => 0 };
                code.Should().NotBe(0, $"{row.CaseKey(key)}: a key is never « not applicable »");

                // An internal operation that needs authentication is never open to a key (an anonymous one ignores it: not a gap).
                if (operation.Internal && operation.HasSecurity)
                    code.Should().NotBeInRange(200, 299, $"{row.CaseKey(key)}: x-internal operations never answer 2xx to an API key");

                // The contract lists ApiKeyAuth exactly where a ReadWrite key gets through.
                if (operation.HasSecurity && key == Actor.ApiKeyReadWrite)
                {
                    if (operation.ListsApiKey) code.Should().BeInRange(200, 299, $"{row.CaseKey(key)}: the contract lists ApiKeyAuth");
                    else code.Should().BeOneOf([401, 403], $"{row.CaseKey(key)}: the contract does not list ApiKeyAuth");
                }
            }
        }
    }

    // ------------------------------------------------------------------------------------------ exclusions

    [Fact]
    public void Exclusions_NeverHideARestRoute_AndEachOneStillMatchesSomething()
    {
        var routes = ControllerRoutes();
        var source = ApiSourceFiles().Select(f => File.ReadAllText(f)).ToList();

        // No exclusion can swallow an operation of the contract.
        var contract = Contract.Value.Select(o => o.Key).ToHashSet();
        foreach (var excluded in routes.Except(RestRoutes()))
            contract.Should().NotContain(excluded.Key, $"{excluded.Key} is in the contract: it cannot be excluded");

        foreach (var exclusion in Exclusions)
        {
            exclusion.Reason.Should().NotBeNullOrWhiteSpace();
            if (exclusion.ControllerRoutePrefix is { } prefix)
                routes.Should().Contain(r => r.Path.StartsWith(prefix, StringComparison.Ordinal),
                    $"exclusion {exclusion.Name} matches no route any more: remove it");
            foreach (var marker in exclusion.SourceMarkers)
                source.Should().Contain(text => text.Contains(marker, StringComparison.Ordinal),
                    $"exclusion {exclusion.Name} matches no endpoint any more (marker {marker}): remove it");
        }
    }

    [Fact]
    public void NonControllerEndpoints_AreAllNamedExclusions()
    {
        var allowed = Exclusions.SelectMany(e => e.SourceMarkers).Append("MapControllers(").ToList();
        var unknown = new List<string>();

        foreach (var file in ApiSourceFiles())
        {
            foreach (var (line, number) in File.ReadLines(file).Select((l, i) => (l, i + 1)))
            {
                var code = line.TrimStart();
                if (code.StartsWith("//") || code.StartsWith("///") || code.StartsWith("*")) continue;
                if (NonControllerRegistration.IsMatch(line) && !allowed.Any(marker => line.Contains(marker, StringComparison.Ordinal)))
                    unknown.Add($"{Path.GetRelativePath(RepositoryRoot().FullName, file)}:{number}: {code}");
            }
        }

        unknown.Should().BeEmpty("an endpoint registered outside the controllers is not covered by the REST matrix: " +
            "add it to the matrix as a route, or name it in Exclusions with its reason (closed list). Found: {0}", string.Join(" | ", unknown));
    }

    private static IEnumerable<string> ApiSourceFiles()
    {
        var api = Path.Combine(RepositoryRoot().FullName, "src", "HouseFlow.API");
        return Directory.EnumerateFiles(api, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));
    }
}
