# ADR-002 — API logs to PostHog Logs over OTLP (Serilog sink, production only, scrubbed)

- **Status**: accepted (architect plan, issue #450); implemented in the PR closing #450.
- **Context owner**: architect. Written by dev.

## Context

The API logs with Serilog to the console only; Azure Container Apps forwards the output to Log Analytics. The owner
already reads product analytics in PostHog (ADR-001) and wants the API logs next to events and replays, to diagnose a
problem from a single tool. Log Analytics stays: it is the Azure diagnostic reference. Cost must stay 0 (the PostHog free
tier ingests 10 GB of logs per month and keeps them 14 days; at the limit the ingestion stops, nothing is billed).

## Decision

**Serilog keeps the logging; a second sink exports the same events to PostHog EU Logs over OTLP/HTTP protobuf, in
production only.** Nothing else in the logging changes.

- **The `Serilog.Sinks.OpenTelemetry` sink, not the OpenTelemetry logging bridge.** The bridge would route Serilog
  through `ILogger` and the OpenTelemetry SDK (two pipelines, more packages) for the same result. Traces and metrics are
  out of scope; if they are wanted one day, moving to the OpenTelemetry SDK is a separate ADR.
- **Where**: `src/HouseFlow.API/Logging/` only (composition root). `LoggingSetup` builds the whole `LoggerConfiguration`
  (levels and overrides moved as-is from `Program.cs`, async console unchanged) and adds the export through
  `UseSerilog((context, services, logger) => ...)`, because the bootstrap logger is created before the configuration
  exists. The minimum level and the overrides apply before the sinks, so the export sees exactly what the console sees
  (`Information`, OpenIddict at `Warning`...).
- **On only if configured** (`PostHogLogsOptions`): `PostHog:LogsEndpoint` (absolute https), `PostHog:ProjectToken` (`phc_...`, the
  same public key as the MCP usage events of #451) and `PostHog:Environment`. No endpoint: no exporter, no noise (the key
  alone only serves the MCP events). Endpoint without key, or malformed: no exporter and one
  console warning that never quotes the key. **The API always starts.** Terraform sets the three variables on the
  production Container App only (`posthog_logs_enabled = true` in `instances/prod.tfvars`, key from the repository
  variable `POSTHOG_KEY` passed to the prod plan only). Previews, preprod, dev, E2E and tests have none of them.
- **The key is not a secret**: it is the public project key (`phc_...`) the frontend already ships (#439). A plain
  environment variable, no Key Vault, no Container App secret. The endpoint is
  `https://eu.i.posthog.com/i/v1/logs`, authenticated with `Authorization: Bearer <key>`.
- **Never blocks a request**: the sink batches and sends in the background, the queue is bounded (10 000 events, the
  rest is dropped), and a failed batch is reported on the console by `SelfLog` — hence in Log Analytics. This replaces the
  « errors swallowed and counted » of the issue: a dedicated counter would need metrics, which are out of scope.
  `Log.CloseAndFlush()` (already at the end of `Program.cs`) sends the last batch. The `OTEL_EXPORTER_OTLP_*` environment
  variables cannot redirect the export (`ignoreEnvironment: true`).
- **Scrubbing on the export branch only** (`SensitivePropertyScrubber`, a sink wrapper): removes properties whose name
  marks personal data or a secret (`email`, `password`, `token`, `authorization`, `cookie`, `secret`, `phone`, `address`,
  the words `ip` and `key`), except identifiers and counters (`...Id`, `...Count`, `...Prefix`, `...Length`: `UserId`,
  `ApiKeyPrefix`, `RefreshTokenCount`); masks e-mail and IPv4 addresses that remain in a string value or in a message
  template; replaces the exception by its type and stack trace (an exception message or `Data` can carry a value, e.g. a
  PostgreSQL unique violation quoting the e-mail). A removed property named in the template renders as `{Name}`: nothing
  leaks through the rendered message. The list of names is a safety net; the rule stays « never log personal data »
  (`CLAUDE.md`), audited on every existing log call (only `UserId`, `FamilyId`, `ClientId`, `AuthorizationId`, API key
  prefix, third-party hosts, counts and fixed reasons are logged).
- **Switch off without a code change**: emptying `PostHog__LogsEndpoint` on the Container App
  creates a new revision with no export (console untouched). The next `terraform apply` would put the value back: the
  lasting switch-off is `posthog_logs_enabled = false` in `prod.tfvars`.

## Consequences

- PostHog becomes a recipient of server logs for **all users, with no banner**: legal basis legitimate interest
  (Art. 6(1)(f)), retention 14 days at PostHog. Register TR-04 (extended), sub-processors § 3 bis, retention policy § 7,
  LIA § 1.6 and the privacy policy FR/EN are updated in the same PR; the policy version moves to 2026-12-12 and **every
  user must re-accept it** at their next sign-in.
- The deployed prod API needs the repository variable `POSTHOG_KEY` (already required by #439) at the next prod plan.
- Volume: the API is low traffic and the console is already filtered; the free 10 GB per month is far away. If the limit
  is reached the PostHog ingestion stops (Log Analytics is unaffected).

## Risks and trade-offs

- A property with an unforeseen name could still carry personal data: the scrubber is a net, not a guarantee.
- Dropping exception messages from the export loses some diagnostic detail in PostHog; the console keeps them.
- Verification is only possible after `approve-prod`: in PostHog Logs, filter `service.name = houseflow-api` and look for
  « User logged in successfully » with `deployment.environment.name = prod` and no `Email`/`IpAddress` attribute.
