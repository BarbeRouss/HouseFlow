using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Serves HouseFlow.Web's (referenced project) compiled wwwroot/_framework output via
// its static web assets manifest instead of a physically-copied wwwroot folder — needed
// because Aspire's AddProject runs this via `dotnet run` without a launchSettings.json,
// so ASPNETCORE_ENVIRONMENT defaults to Production, where this isn't wired up automatically.
// In the published Docker image there is no manifest and the WASM output sits physically
// in wwwroot (see Dockerfile), so this is a no-op there.
builder.WebHost.UseStaticWebAssets();

var app = builder.Build();

// Runtime config read by the WASM app at boot (HouseFlow.Web/Program.cs). Served from the
// host's environment so ONE image works for every environment that runs it: the homelab
// previews and the staging (image built from src/HouseFlow.WebHost/Dockerfile, configured
// through environment variables), plus local dev, E2E and Aspire (which sets API_BASE_URL +
// DEMO_MODE on this host). The Azure environments do NOT go through here: the frontend is
// served by a Static Web App, which has no process to override anything, so the deployed
// config is the appsettings.json file itself, written at deploy time by
// scripts/ci/write-runtime-config.sh.
// Defaults mirror the WriteRuntimeConfig MSBuild target (local dev). Being an endpoint,
// it takes precedence over the appsettings.json file sitting in wwwroot.
// Keys are PascalCase on purpose: the WASM app reads them with a case-sensitive
// JsonDocument lookup, so the default camelCase policy would silently break it.
//
// Devcontainer (scripts/feature-env.sh → scripts/dev-web.sh): Docker publishes the
// container's :3000/:5203 on dynamic HOST ports, so a browser on the host must call the API
// through a different port than in-container clients (E2E: localhost:3000 → localhost:5203).
// When HOST_WEB_PORT + HOST_API_PORT are set, a request that came in through the published
// web port (its Host header carries that port) gets the published API port, on the same
// hostname; every other request keeps API_BASE_URL. Both unset → unchanged behaviour.
var apiBaseUrl = Environment.GetEnvironmentVariable("API_BASE_URL") ?? "http://localhost:5203";
var demoMode = Environment.GetEnvironmentVariable("DEMO_MODE") ?? "false";
var hostWebPort = int.TryParse(Environment.GetEnvironmentVariable("HOST_WEB_PORT"), out var webPort) ? webPort : (int?)null;
var hostApiPort = int.TryParse(Environment.GetEnvironmentVariable("HOST_API_PORT"), out var apiPort) ? apiPort : (int?)null;

// Same resolution for the runtime config and for the connect-src of the security headers below.
string ResolveApiBaseUrl(HttpRequest request) =>
    hostWebPort is not null && hostApiPort is not null && request.Host.Port == hostWebPort
        ? $"{request.Scheme}://{request.Host.Host}:{hostApiPort}"
        : apiBaseUrl;

// Security headers (#537): the values come from staticwebapp.config.json, the file the Static Web App applies in Azure.
// Registered BEFORE the static files and the fallback so they also sit on the index.html served for a deep route
// (/fr/login). The config file is read by this host, not served by it (the Static Web App does not serve it either).
var securityHeaders = SecurityHeaders.Load(app.Environment.WebRootFileProvider);
app.Use(async (context, next) =>
{
    if (context.Request.Path.Equals("/" + SecurityHeaders.ConfigFile, StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    securityHeaders.Apply(context.Response, ResolveApiBaseUrl(context.Request));
    await next();
});

// A terminal middleware rather than app.MapGet: in development MapStaticAssets maps the appsettings.json file of
// HouseFlow.Web on the same route, and the file would win over the endpoint. Here nothing can.
app.Use(async (context, next) =>
{
    if (HttpMethods.IsGet(context.Request.Method)
        && context.Request.Path.Equals("/appsettings.json", StringComparison.OrdinalIgnoreCase))
    {
        await Results.Json(new { ApiBaseUrl = ResolveApiBaseUrl(context.Request), DemoMode = demoMode },
            new JsonSerializerOptions { PropertyNamingPolicy = null }).ExecuteAsync(context);
        return;
    }
    await next();
});

if (app.Environment.IsDevelopment())
{
    // Static web assets manifest mode (dev-web.sh, E2E CI): the fingerprinted name of blazor.webassembly.js
    // (the one index.html references) is only an endpoint of the manifest, not a file the file provider
    // resolves, so UseStaticFiles answers 404. MapStaticAssets serves every manifest endpoint, fingerprinted
    // or not. It replaces UseBlazorFrameworkFiles here: that one is a branch whose terminal delegate throws as
    // soon as an endpoint is matched.
    app.MapStaticAssets();
}
else
{
    // Published image: the WASM output sits physically in wwwroot.
    app.UseBlazorFrameworkFiles();
    app.UseStaticFiles();
}
app.MapFallbackToFile("index.html");

app.Run();
