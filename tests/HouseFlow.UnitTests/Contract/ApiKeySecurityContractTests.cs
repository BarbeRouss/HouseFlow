using System.Reflection;
using System.Text.RegularExpressions;
using FluentAssertions;
using HouseFlow.API.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using NSwag;

namespace HouseFlow.UnitTests.Contract;

/// <summary>
/// Anti-drift test between the controllers and <c>specs/openapi.yaml</c> on API-key security (#398).
/// The integration host runs out-of-process (Aspire), so the routing table is not reachable from a
/// test: the controllers of the API assembly are read by reflection instead.
/// <para>
/// This test is the definition of "accepts an API key" for the public API documentation: an
/// action accepts a key when it is authorized (class or method level), is not anonymous, and every
/// <c>[Authorize]</c> on it either names no scheme (the default <c>MultiAuth</c> policy scheme
/// forwards a key to the <c>ApiKey</c> handler) or names <c>ApiKey</c>, and requires no role (the
/// key principal carries none). When the code and the spec disagree, the spec follows the code.
/// </para>
/// </summary>
public class ApiKeySecurityContractTests
{
    private const string ApiKeyScheme = "ApiKeyAuth";
    private const string ApiKeyAuthenticationScheme = "ApiKey";
    private const string ApiPrefix = "api/v1";

    private static readonly Type[] IgnoredControllers = [typeof(OAuthConnectController)]; // /connect/*: OAuth RFC endpoints
    private static readonly string[] IgnoredSpecPrefixes = ["/connect", "/mcp", "/mcp-docs", "/.well-known", "/health"];

    private sealed record Action(string Method, string Path, string Name, bool AcceptsApiKey);

    private static readonly Lazy<OpenApiDocument> Spec = new(LoadSpec);

    private static OpenApiDocument LoadSpec()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "specs", "openapi.yaml")))
            dir = dir.Parent;
        dir.Should().NotBeNull("specs/openapi.yaml must be found by walking up from the test binaries");

        return OpenApiYamlDocument.FromFileAsync(Path.Combine(dir!.FullName, "specs", "openapi.yaml"))
            .GetAwaiter().GetResult();
    }

    // ------------------------------------------------------------------ controllers

    private static IEnumerable<Action> ControllerActions() =>
        typeof(ApiKeysController).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract && !IgnoredControllers.Contains(t))
            .SelectMany(ActionsOf);

    private static IEnumerable<Action> ActionsOf(Type controller)
    {
        var classRoute = controller.GetCustomAttributes<RouteAttribute>(inherit: true).FirstOrDefault()?.Template;

        foreach (var method in controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            if (method.GetCustomAttribute<NonActionAttribute>() != null) continue;

            // An override of a generated base carries no attribute itself: the verb and the [Route] come from the abstract operation.
            var methodRoute = method.GetCustomAttributes<RouteAttribute>(inherit: true).FirstOrDefault()?.Template;

            foreach (var http in method.GetCustomAttributes<HttpMethodAttribute>(inherit: true))
            {
                foreach (var verb in http.HttpMethods)
                    yield return new Action(
                        verb.ToUpperInvariant(),
                        Normalize(Combine(classRoute, http.Template ?? methodRoute)),
                        $"{controller.Name}.{method.Name}",
                        AcceptsApiKey(controller, method));
            }
        }
    }

    private static string Combine(string? classRoute, string? methodTemplate)
    {
        if (methodTemplate != null && (methodTemplate.StartsWith("~/") || methodTemplate.StartsWith('/')))
            return methodTemplate.TrimStart('~');
        return string.Join('/', new[] { classRoute, methodTemplate }.Where(s => !string.IsNullOrEmpty(s)));
    }

    /// <summary>Strips the <c>api/v1</c> prefix, route constraints and parameter names: <c>/devices/{}</c>.</summary>
    private static string Normalize(string template)
    {
        var path = "/" + template.Trim('/');
        path = Regex.Replace(path, @"\{[^}]*\}", "{}");
        if (path.StartsWith("/" + ApiPrefix, StringComparison.OrdinalIgnoreCase))
            path = path[("/" + ApiPrefix).Length..];
        return path.Length == 0 ? "/" : path.TrimEnd('/').ToLowerInvariant();
    }

    private static bool AcceptsApiKey(Type controller, MethodInfo method)
    {
        if (method.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true) != null
            || controller.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true) != null)
            return false;

        var authorize = controller.GetCustomAttributes(inherit: true).OfType<IAuthorizeData>()
            .Concat(method.GetCustomAttributes(inherit: true).OfType<IAuthorizeData>())
            .ToList();
        if (authorize.Count == 0) return false;

        return authorize.All(a =>
            string.IsNullOrWhiteSpace(a.Roles)
            && (string.IsNullOrWhiteSpace(a.AuthenticationSchemes)
                || a.AuthenticationSchemes.Split(',', StringSplitOptions.TrimEntries)
                    .Contains(ApiKeyAuthenticationScheme, StringComparer.OrdinalIgnoreCase)));
    }

    // ------------------------------------------------------------------ spec

    private sealed record Operation(string Method, string Path, string Id, OpenApiOperation Definition)
    {
        public bool ListsApiKey => (Definition.Security ?? []).Any(r => r.ContainsKey(ApiKeyScheme));
        public bool ListsBearer => (Definition.Security ?? []).Any(r => r.ContainsKey("bearerAuth"));
        public string Display => $"{Method} {Path} ({Id})";
    }

    private static IEnumerable<Operation> SpecOperations() =>
        Spec.Value.Paths
            .Where(p => !IgnoredSpecPrefixes.Any(prefix => p.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .SelectMany(p => p.Value.Where(o => o.Key is not (OpenApiOperationMethod.Options or OpenApiOperationMethod.Head or OpenApiOperationMethod.Trace))
                .Select(o => new Operation(o.Key.ToString().ToUpperInvariant(), Normalize(p.Key), o.Value.OperationId ?? "?", o.Value)));

    private static IEnumerable<Operation> AllSpecOperations() =>
        Spec.Value.Paths.SelectMany(p => p.Value
            .Where(o => o.Key is not (OpenApiOperationMethod.Options or OpenApiOperationMethod.Head or OpenApiOperationMethod.Trace))
            .Select(o => new Operation(o.Key.ToString().ToUpperInvariant(), Normalize(p.Key), o.Value.OperationId ?? "?", o.Value)));

    private static object? Extension(OpenApiOperation operation, string name) =>
        operation.ExtensionData != null && operation.ExtensionData.TryGetValue(name, out var value) ? value : null;

    // ------------------------------------------------------------------ tests

    [Fact]
    public void EveryControllerAction_HasAnOperation_AndEveryOperationHasAnAction()
    {
        var actions = ControllerActions().Select(a => $"{a.Method} {a.Path}").ToHashSet();
        var operations = SpecOperations().Select(o => $"{o.Method} {o.Path}").ToHashSet();

        actions.Should().NotBeEmpty();
        actions.Except(operations).Should().BeEmpty("every controller action must be described in specs/openapi.yaml");
        operations.Except(actions).Should().BeEmpty("every operation of specs/openapi.yaml must have a controller action");
    }

    [Fact]
    public void Operation_ListsApiKeyAuth_IfAndOnlyIfTheActionAcceptsAnApiKey()
    {
        var actions = ControllerActions().ToLookup(a => $"{a.Method} {a.Path}");
        var drift = new List<string>();

        foreach (var operation in SpecOperations())
        {
            var matches = actions[$"{operation.Method} {operation.Path}"].ToList();
            if (matches.Count == 0) continue; // reported by the test above
            var accepts = matches.Any(a => a.AcceptsApiKey);

            if (accepts != operation.ListsApiKey)
                drift.Add($"{operation.Display}: action {matches[0].Name} {(accepts ? "accepts" : "does not accept")} an API key, " +
                          $"the spec {(operation.ListsApiKey ? "lists" : "does not list")} {ApiKeyScheme}");

            // Same kind of requirement, no other scheme dropped: a key is an alternative to the JWT, never a replacement.
            if (accepts && !operation.ListsBearer)
                drift.Add($"{operation.Display}: accepts a key but no longer lists bearerAuth (JWT)");
        }

        drift.Should().BeEmpty("the controllers' authorization is the source of truth for the API-key contract");
    }

    [Fact]
    public void Operation_IsMarkedInternal_IfAndOnlyIfItDoesNotListApiKeyAuth()
    {
        // x-internal feeds the exclusion list of the API contract check (ADR-003 §4, scripts/ci/check-api-contract.sh):
        // an operation open to API keys is public and versioned, any other one is internal.
        var drift = new List<string>();

        foreach (var operation in AllSpecOperations())
        {
            // The YAML reader hands `true` back as a string.
            var internalMarker = Extension(operation.Definition, "x-internal")?.ToString();
            internalMarker.Should().BeOneOf([null, "true"], $"{operation.Display}: x-internal only ever takes the value true");

            var listsApiKey = (operation.Definition.Security ?? Spec.Value.Security ?? []).Any(r => r.ContainsKey(ApiKeyScheme));
            var isInternal = internalMarker == "true";

            if (isInternal == listsApiKey)
                drift.Add($"{operation.Display}: {(listsApiKey ? "lists" : "does not list")} {ApiKeyScheme} " +
                          $"and {(isInternal ? "is" : "is not")} marked x-internal");
        }

        drift.Should().BeEmpty("x-internal must be set on every operation without ApiKeyAuth, and on no other (ADR-003 §4)");
    }

    [Fact]
    public void ApiKeyOperations_ForIntegrators_HaveAnEnglishSummary()
    {
        var missing = SpecOperations()
            .Where(o => o.ListsApiKey && !IsHiddenFromIntegrators(o.Definition))
            .Where(o => string.IsNullOrWhiteSpace(Extension(o.Definition, "x-summary-en") as string))
            .Select(o => o.Display)
            .ToList();

        missing.Should().BeEmpty("the public API page shows an English title (x-summary-en) for every operation open to integrators");
    }

    [Fact]
    public void HiddenOperations_AreExplicit_AndAcceptAnApiKey()
    {
        var hidden = SpecOperations().Where(o => Extension(o.Definition, "x-houseflow-public") != null).ToList();

        hidden.Should().OnlyContain(o => IsHiddenFromIntegrators(o.Definition), "x-houseflow-public only ever takes the value false");
        hidden.Should().OnlyContain(o => o.ListsApiKey, "hiding an operation that rejects keys anyway is noise");
        hidden.Select(o => $"{o.Method} {o.Path}").Should().Contain(["POST /auth/logout"]);
    }

    [Fact]
    public void ApiKeyAuthScheme_DescribesBothHeaders_TheScopes_AndTheReadOnly403()
    {
        var scheme = Spec.Value.Components.SecuritySchemes[ApiKeyScheme];

        scheme.Name.Should().Be("X-API-Key");
        scheme.Description.Should().Contain("X-API-Key")
            .And.Contain("Authorization: Bearer hf_")
            .And.Contain("ReadOnly").And.Contain("ReadWrite")
            .And.Contain("403").And.Contain("ProblemDetails");
    }

    [Fact]
    public void Servers_ListTheProductionApiUnderApiV1()
    {
        Spec.Value.Servers.Select(s => s.Url).Should().Contain("https://api.houseflow.cloud/api/v1");
    }

    private static bool IsHiddenFromIntegrators(OpenApiOperation operation) =>
        Extension(operation, "x-houseflow-public") is false
        || Extension(operation, "x-houseflow-public")?.ToString()?.Equals("false", StringComparison.OrdinalIgnoreCase) == true;
}
