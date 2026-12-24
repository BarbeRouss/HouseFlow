using System.Text;
using Hangfire;
using Hangfire.PostgreSql;
using HouseFlow.API.Analytics;
using HouseFlow.API.Authentication;
using HouseFlow.API.BackgroundJobs;
using HouseFlow.API.Configuration;
using HouseFlow.API.Extensions;
using HouseFlow.API.Filters;
using HouseFlow.API.Logging;
using HouseFlow.API.Mcp;
using HouseFlow.API.Middleware;
using HouseFlow.API.OAuth;
using HouseFlow.Application.Common;
using HouseFlow.Application.Interfaces;
using HouseFlow.Application.Services;
using HouseFlow.Core.Entities;
using HouseFlow.Core.Enums;
using HouseFlow.Infrastructure.Data;
using HouseFlow.Infrastructure.Jobs;
using HouseFlow.Infrastructure.Seeding;
using Microsoft.AspNetCore.Authentication;
using Azure.Core;
using Azure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;
using Serilog;
using BCryptNet = BCrypt.Net.BCrypt;

// Bootstrap logger (console only): live before the host and its configuration exist, so startup
// errors reach the console. The host replaces it below (LoggingSetup).
Log.Logger = LoggingSetup.CreateBootstrapLogger();
LoggingSetup.EnableSelfLog();

try
{

var builder = WebApplication.CreateBuilder(args);

// Global request body limit (issue #538). Kestrel enforces it on every body, chunked included; the
// HttpEdge middleware answers the same 413 on the declared Content-Length (TestServer ignores Kestrel options).
// [RequestSizeLimit] on an endpoint (e.g. /connect/register, 16 KB) stays stricter.
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = RequestLimits.MaxBodyBytes);

// Serilog: async console (Log Analytics) and, in production only, PostHog Logs over OTLP (issue #450).
builder.Host.UseSerilog((context, _, logger) => LoggingSetup.Configure(
    logger, context.Configuration, warning => Log.Warning("{Warning}", warning)));

// Add services to the container.
builder.Services.AddControllers(options =>
    {
        options.Filters.Add<DomainExceptionFilter>();
        options.Filters.Add<ApiKeyScopeEnforcementFilter>();
        options.Conventions.Add(new HouseFlow.API.Configuration.GuidRouteConstraintConvention());
    })
    .AddJsonOptions(options =>
    {
        // Support string-to-enum conversion for JSON requests
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });

// HTTP edge: trusted reverse proxy (Azure Container Apps ingress), ProblemDetails with a machine
// `code` for every error status — including bare `return NotFound()`, model validation, the JWT
// challenge and the rate limiter's 429 — and rate limiting (Azure environments only).
var rateLimitingEnabled = builder.Environment.IsProduction() || builder.Environment.EnvironmentName == "Staging";
builder.Services.AddHouseFlowHttpEdge(rateLimitingEnabled);

// Database: one registration for every environment (Development, Testing, CI, Staging, Production).
// Aspire injects ConnectionStrings:houseflow locally; Azure provides it through the container app.
// The data source is shared as a singleton: EF Core and Hangfire both draw their connections from it,
// so the Entra ID token (periodic password provider) is renewed for both.
{
    var connectionString = builder.Configuration.GetConnectionString("houseflow")
        ?? throw new InvalidOperationException("ConnectionStrings:houseflow not configured");

    var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);

    // Azure: if no password in the connection string, use Entra ID (Managed Identity) passwordless auth
    var connStringBuilder = new NpgsqlConnectionStringBuilder(connectionString);
    if (string.IsNullOrEmpty(connStringBuilder.Password))
    {
        var credential = new DefaultAzureCredential(new DefaultAzureCredentialOptions
        {
            ManagedIdentityClientId = Environment.GetEnvironmentVariable("AZURE_CLIENT_ID")
        });

        dataSourceBuilder.UsePeriodicPasswordProvider(async (_, ct) =>
        {
            var token = await credential.GetTokenAsync(
                new TokenRequestContext(["https://ossrdbms-aad.database.windows.net/.default"]), ct);
            return token.Token;
        }, TimeSpan.FromHours(1), TimeSpan.FromSeconds(10));
    }

    var dataSource = dataSourceBuilder.Build();
    builder.Services.AddSingleton(dataSource);

    // Retries Npgsql transient errors, including 40001 serialization failures.
    builder.Services.AddDbContext<HouseFlowDbContext>(options =>
        options.UseNpgsql(dataSource, npgsqlOptions => npgsqlOptions
            .UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)
            .EnableRetryOnFailure()));
}

// --migrate mode: apply migrations and exit (used by init containers)
// Must run before JWT/Hangfire/etc. config since init containers don't have those env vars
if (args.Contains("--migrate"))
{
    var migrateApp = builder.Build();
    using var scope = migrateApp.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<HouseFlowDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    try
    {
        logger.LogInformation("Running database migrations...");
        dbContext.Database.Migrate();
        logger.LogInformation("Database migrations applied successfully.");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "An error occurred while migrating the database.");
        throw;
    }

    return; // Exit after migration — do not start the web server
}

// --revoke-all-sessions mode: kill-switch used by the data-breach procedure (RGPD
// Art. 33/34 — "mesures prises pour remédier à la violation"). Revokes every active
// refresh token, API key and OAuth token, forcing a full re-login. Issued JWTs stay valid for
// their remaining lifetime (15 min max, they are stateless); after that nothing can be renewed.
//   dotnet HouseFlow.API.dll --revoke-all-sessions
// Runs before JWT/Hangfire config for the same reason as --migrate.
if (args.Contains("--revoke-all-sessions"))
{
    var revokeApp = builder.Build();
    using var scope = revokeApp.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<HouseFlowDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    var revokedAt = DateTime.UtcNow;
    const string reason = "Security: mass revocation";

    // ExecuteUpdateAsync bypasses the change tracker: no audit log is written per row
    // (the audit trail would otherwise duplicate every token row, cf. RGPD Art. 5(1)(c)).
    var tokens = await dbContext.RefreshTokens
        .Where(t => t.RevokedAt == null)
        .ExecuteUpdateAsync(s => s
            .SetProperty(t => t.RevokedAt, revokedAt)
            .SetProperty(t => t.ReasonRevoked, reason));

    var apiKeys = await dbContext.ApiKeys
        .Where(k => k.RevokedAt == null)
        .ExecuteUpdateAsync(s => s.SetProperty(k => k.RevokedAt, revokedAt));

    // OAuth (issue #304): every token of the third-party applications — their refresh tokens live
    // 30 days, and access tokens are checked against their entry on each use. The consents stay:
    // an application only gets new tokens through /connect/authorize, once its user logged in again.
    var oauthTokens = await dbContext.Set<OpenIddictEntityFrameworkCoreToken>()
        .Where(t => t.Status == OpenIddictConstants.Statuses.Valid)
        .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, OpenIddictConstants.Statuses.Revoked));

    logger.LogWarning(
        "Mass session revocation completed: {RefreshTokenCount} refresh tokens, {ApiKeyCount} API keys and {OAuthTokenCount} OAuth tokens revoked",
        tokens, apiKeys, oauthTokens);

    return; // Exit after revocation — do not start the web server
}

// Services
builder.Services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<HouseFlowDbContext>());
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ILoginThrottle, HouseFlow.Infrastructure.Auth.LoginThrottle>();
builder.Services.AddScoped<IHouseMemberService, HouseMemberService>();
builder.Services.AddScoped<IHouseService, HouseService>();
builder.Services.AddScoped<IDeviceService, DeviceService>();
builder.Services.AddScoped<IMaintenanceService, MaintenanceService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<RequestBusinessDate>();
builder.Services.AddScoped<IBusinessDate>(sp => sp.GetRequiredService<RequestBusinessDate>());
builder.Services.AddScoped<IMaintenanceCalculatorService, MaintenanceCalculatorService>();
builder.Services.AddScoped<IUserSettingsService, UserSettingsService>();
builder.Services.AddScoped<IApiKeyService, ApiKeyService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<IOAuthAccountData, HouseFlow.Infrastructure.OAuth.OAuthAccountData>();
builder.Services.AddScoped<IUserAccountService, UserAccountService>();
builder.Services.AddScoped<IConsentService, ConsentService>();

// RGPD Art. 5(1)(e) — durées de conservation appliquées par DataRetentionJob.
// Validé au démarrage : une durée ou une taille de lot à 0, posée par variable
// d'environnement, désactivait silencieusement toute la purge (le job journalisait
// « 0 rows affected » sans erreur) ou purgeait tout immédiatement. Une conformité
// Art. 5(1)(e) qui s'éteint sans bruit est pire qu'un démarrage refusé.
builder.Services.AddOptions<DataRetentionOptions>()
    .Bind(builder.Configuration.GetSection(DataRetentionOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddScoped<DataRetentionJob>();
builder.Services.AddScoped<DemoDataSeeder>();

// Hangfire (background jobs) — uses a separate "hangfire" schema.
// Disabled by default: it polls PostgreSQL continuously (~6.6 SQL statements/s at rest)
// for a job (CleanupExpiredInvitationsJob) that only needs to run in Production. Every
// other environment (local dev, CI, preprod, ephemeral PR envs) opts out via this flag
// instead of paying that background load for nothing.
// Health checks: DbContext everywhere; the background-jobs freshness check (tag "jobs", served by /health/jobs
// only) is added below in production. Nothing about Hangfire reaches /alive or /health (#595).
var healthChecks = builder.Services.AddHealthChecks().AddDbContextCheck<HouseFlowDbContext>();
var hangfireEnabled = false;
if (builder.Configuration.GetValue<bool>("Hangfire:Enabled"))
{
    hangfireEnabled = true;

    builder.Services.AddHangfire((serviceProvider, config) => config
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UseFilter(new RecurringJobSuccessFilter(serviceProvider.GetRequiredService<TimeProvider>()))
        .UsePostgreSqlStorage(
            options => options.UseConnectionFactory(
                new DataSourceConnectionFactory(serviceProvider.GetRequiredService<NpgsqlDataSource>())),
            new PostgreSqlStorageOptions { SchemaName = "hangfire" }));

    builder.Services.AddHangfireServer();

    // /health/jobs: alert when the nightly purge has not fully succeeded for 36 h. No automatic restart.
    healthChecks.AddCheck<JobsHealthCheck>("jobs", tags: ["jobs"]);
}

// JWT Authentication
// JWT Key priority: 1. Environment variable 2. Configuration file 3. User secrets
var jwtKey = Environment.GetEnvironmentVariable("JWT__KEY")
    ?? builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("JWT Key not configured. Set JWT__KEY environment variable or Jwt:Key in configuration.");

var jwtIssuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException("JWT Issuer not configured");
var jwtAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException("JWT Audience not configured");

// Validate JWT key strength (minimum 256 bits = 32 bytes)
if (jwtKey.Length < 32)
{
    throw new InvalidOperationException("JWT Key must be at least 32 characters (256 bits) for security.");
}

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = "MultiAuth";
        options.DefaultChallengeScheme = "MultiAuth";
    })
    .AddJwtBearer("Bearer", options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.Zero // Remove default 5-minute tolerance
        };
    })
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>("ApiKey", null)
    .AddPolicyScheme("MultiAuth", "JWT or API Key", options =>
    {
        options.ForwardDefaultSelector = context =>
        {
            if (context.Request.Headers.ContainsKey("X-API-Key"))
                return "ApiKey";

            var authHeader = context.Request.Headers.Authorization.FirstOrDefault();
            if (authHeader?.StartsWith("Bearer hf_", StringComparison.Ordinal) == true)
                return "ApiKey";

            return "Bearer";
        };
    });

// Authenticated by default, public routes opt out explicitly (issue #542): see AuthorizationSetup.
builder.Services.AddHouseFlowAuthorization();

// OAuth 2.1 authorization server for third-party clients (Claude via MCP, issue #304): OpenIddict,
// protocol endpoints under /connect and /.well-known, keys derived from the JWT key.
builder.Services.AddHouseFlowOAuth(builder.Configuration, jwtKey, jwtIssuer);

// Server-side product events to PostHog (issue #451): on only when PostHog:ProjectToken is set (production deployment).
builder.Services.AddProductAnalytics(builder.Configuration);

// MCP server (issue #305): Streamable HTTP on /mcp, protected by the OAuth tokens above.
builder.Services.AddHouseFlowMcp();

// Data Protection key ring in the database (issue #503, ADR-005): kept across restarts, shared by every replica.
builder.Services.AddHouseFlowDataProtection();

// CORS — configurable via CORS__ORIGINS environment variable (comma-separated)
var corsOrigins = Environment.GetEnvironmentVariable("CORS__ORIGINS")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    ?? ["http://localhost:3000", "https://localhost:3000"];

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (corsOrigins.Length == 1 && corsOrigins[0] == "*")
            policy.SetIsOriginAllowed(_ => true);
        else
            policy.WithOrigins(corsOrigins);

        policy.WithMethods("GET", "POST", "PUT", "DELETE")
              .WithHeaders("Authorization", "Content-Type")
              // Sans cette exposition, un navigateur masque Content-Disposition en
              // cross-origin : le frontend ne pourrait pas nommer le fichier d'export
              // RGPD (GET /users/me/export) tel que le contrat OpenAPI le prévoit. Retry-After
              // non plus (hors liste CORS-safelisted) : le frontend en a besoin pour espacer ses
              // nouvelles tentatives après un 429.
              .WithExposedHeaders("Content-Disposition", "Retry-After")
              .AllowCredentials();
    });
});

var app = builder.Build();

// DEMO_MODE seeds an administrator with a known password: never in Production (security audit #531).
StartupGuards.EnsureDemoModeAllowed(app.Configuration, app.Environment);
StartupGuards.EnsureCorsOriginsAllowed(corsOrigins, app.Environment);

// Auto-migrate in Development (local dev + integration tests via Aspire)
// Production/Staging use --migrate flag or init containers for controlled deployments
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<HouseFlowDbContext>();
    dbContext.Database.Migrate();
}

// Bootstrap administrators (all environments): accounts listed under Admin:BootstrapEmails
// that already exist get the admin flag now; the others get it when they register.
{
    using var scope = app.Services.CreateScope();
    var adminService = scope.ServiceProvider.GetRequiredService<IAdminService>();
    var promoted = await adminService.PromoteBootstrapAdminsAsync();
    if (promoted > 0)
    {
        scope.ServiceProvider.GetRequiredService<ILogger<Program>>()
            .LogInformation("{Count} bootstrap administrator(s) promoted", promoted);
    }
}

// Seed default admin user (Development only - NOT for production)
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<HouseFlowDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    const string adminEmail = "admin@admin.com";
    if (!dbContext.Users.Any(u => u.Email == adminEmail))
    {
        var adminUser = new User
        {
            Id = Guid.NewGuid(),
            Email = adminEmail,
            PasswordHash = BCryptNet.HashPassword("admin"),
            FirstName = "Admin",
            LastName = "User",
            CreatedAt = DateTime.UtcNow
        };
        dbContext.Users.Add(adminUser);
        dbContext.SaveChanges();
        // RGPD Art. 5(1)(c) / Art. 32 — pas d'adresse email dans les journaux applicatifs.
        logger.LogInformation("Default admin user seeded (development only)");
    }
}

// Seed the demo account and its static dataset when DEMO_MODE is enabled (previews, staging, preprod,
// local dev with DEMO_MODE=true). The demo account is a platform administrator so demo environments
// showcase the admin interface (see AdminBootstrap: DEMO_MODE is never enabled in production).
// Idempotent: nothing is created or modified when the account already exists (#435).
if (AdminBootstrap.IsDemoMode(app.Configuration))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync();
}

// Hangfire dashboard + recurring jobs
if (hangfireEnabled)
{
    if (app.Environment.IsDevelopment())
    {
        app.UseHangfireDashboard("/hangfire");
    }

    var jobManager = app.Services.GetRequiredService<IRecurringJobManager>();

    // RGPD Art. 5(1)(e) — applique toutes les durées de conservation (IP, journaux
    // d'audit, tokens, clés API, entités soft-deleted, invitations) en une seule passe.
    var retentionOptions = app.Services.GetRequiredService<IOptions<DataRetentionOptions>>().Value;
    jobManager.AddOrUpdate<DataRetentionJob>(
        "data-retention",
        job => job.ExecuteAsync(CancellationToken.None),
        retentionOptions.Cron);

    // Starting point of /health/jobs: a fresh storage (or the first deployment of this check) gets 36 h
    // before the alert, the time for the first pass to write the real date.
    using (var storageConnection = app.Services.GetRequiredService<JobStorage>().GetConnection())
        JobWatch.EnsureStart(storageConnection, JobWatch.DataRetentionJobId, app.Services.GetRequiredService<TimeProvider>().GetUtcNow());

    // Le nettoyage des invitations est désormais une règle de DataRetentionJob : retire
    // l'ancienne tâche récurrente restée enregistrée dans le stockage Hangfire.
    jobManager.RemoveIfExists("cleanup-expired-invitations");
}

// Configure the HTTP request pipeline.
// Apex domain → www (issue #217): first, so that these requests skip the whole API edge. Not
// registered unless ApexRedirect:Host is configured (production only).
if (ApexRedirectOptions.From(app.Configuration) is { Enabled: true } apexRedirect)
    app.UseMiddleware<ApexRedirectMiddleware>(apexRedirect);

// HouseFlow-Api-Version on every /api/v1 response, before the edge so that its errors (429, handled
// exceptions) carry it too (ADR-003 §5, #425).
app.UseMiddleware<ApiVersionHeaderMiddleware>();

// Forwarded headers (trusted ingress) → status code pages → HTTPS redirection → security headers
// → CORS → rate limiter: see HttpEdge.UseHouseFlowHttpEdge for why this order.
app.UseHouseFlowHttpEdge(rateLimitingEnabled);

app.UseHouseFlowMcpChallenge();
app.UseHouseFlowMcpDocsAnonymous(); // /mcp-docs takes no credential: stripped before any authentication handler sees it
app.UseAuthentication();
app.UseAuthorization();

// Set audit context (user identity, IP, user agent) for every request
app.UseMiddleware<AuditContextMiddleware>();

app.MapControllers();
app.MapHouseFlowMcp();

// /alive: the process answers (no check, so no restart for a database or background-job problem).
// /health: the database. /health/jobs: freshness of the nightly purge (200 when Hangfire is disabled).
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = c => !c.Tags.Contains("jobs")
}).AllowAnonymous();
app.MapHealthChecks("/health/jobs", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = c => c.Tags.Contains("jobs")
}).AllowAnonymous();
app.MapHealthChecks("/alive", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
}).AllowAnonymous();

app.Run();

}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
