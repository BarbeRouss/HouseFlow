# HouseFlow - Project Knowledge Base

**Last Updated**: 2026-12-28 (#598)

This file describes the current state of the project only. History lives in Git and in the PRs; work in progress lives in
the issues. Rules (workflow, RGPD, lessons) are in `CLAUDE.md` and `tasks/lessons.md`.

## Project Overview

**HouseFlow** is a home maintenance tracking application: users manage houses, the devices of each house, the
maintenances (recurring upkeep of a device) and the interventions (what was actually done). Backend .NET 11 (Onion
Architecture), frontend Blazor WebAssembly (`src/HouseFlow.Web`), PostgreSQL.

Vocabulary (#465): **Maintenance** (a recurring upkeep of a device), **Intervention** (a recorded occurrence), **DueDate**
(next deadline, computed by the backend). These are the names in the code, the database and the API.

## Technology Stack

### Backend
- **.NET 11** (`net11.0`), ASP.NET Core Web API, Entity Framework Core 11 + PostgreSQL 16 (Npgsql; Azure, previews and dbtools run 16, the devcontainer and CI 17), **OpenIddict** (OAuth 2.1
  server), **Hangfire** (PostgreSQL storage, `hangfire` schema, enabled by `Hangfire:Enabled`), **Aspire** (AppHost, local
  orchestration only), **NSwag** (code generation from the contract), JWT, BCrypt.Net, Serilog.
- **Onion Architecture**, see *Architecture*.

### Frontend (`src/HouseFlow.Web`)
- **Blazor WebAssembly** (standalone, client-side). The project has **no reference to the backend**. Only the Lucide icons of
  Blazor Blueprint are used; the UI is custom Razor components (`Components/`) on a **Tailwind CSS v4** design system (see
  *Design System*). Tailwind is compiled by `dotnet build` (MSBuild target `BuildTailwindCss`) into `wwwroot/css/app.css`
  (`npm run build:css` / `watch:css` in `src/HouseFlow.Web` do the same by hand).
- **API client**: every tag of `specs/openapi.yaml` is generated (`nswag-web-client.json` → `Api/Generated/ApiClient.g.cs`,
  namespace `HouseFlow.Web.Api.Generated`, one client per tag, imported by `Api/ContractUsings.cs`). No API DTO is written
  by hand. `Api/ApiService.cs` is the façade used by the pages: it delegates to the generated clients (adding the user's
  `today` where the contract takes one); `ApiErrorMapper` turns a generated exception into the front's `ApiException`
  (`StatusCode`, ProblemDetails `Code`, `RetryAfter`; types in `Api/ApiErrors.cs`, `DataExportFile` in `Api/UiTypes.cs`).
  Contract enums are used as enums; `Api/ContractValues.cs` maps them to wire values (`Wire()`: CSS classes, `data-*`,
  translation keys). Hand-written types never carry the name of a contract type.
- **Auth**: access token **in memory only** (`Auth/TokenStore`, registered **singleton**: a scoped store would give
  `IHttpClientFactory`'s handler another instance; nothing in `localStorage`/`sessionStorage` except the session hint),
  `AppAuthStateProvider`, `AuthMessageHandler` (bearer, credentials, refresh on 401). See *Sessions*.
- **i18n**: JSON catalogs embedded from `Localization/Resources/{fr,en}.json`, see *Internationalization*.
- **Served** in dev, E2E and under Aspire by `HouseFlow.WebHost` on :3000 (`scripts/dev-web.sh`); it exposes
  `/appsettings.json` from `API_BASE_URL` / `DEMO_MODE` and sends the security headers (`SecurityHeaders.cs`; the WASM dev
  server sends none). Azure environments serve the published `wwwroot` from an Azure Static Web App; homelab previews and
  staging serve it from the `houseflow-preview-web` image built from `src/HouseFlow.WebHost/Dockerfile` (repo-root context).
- **Security headers / CSP** have one source, `globalHeaders` in `src/HouseFlow.Web/wwwroot/staticwebapp.config.json`
  (tokens `{API_ORIGIN}`, `{IMPORTMAP_HASH}`), resolved by `scripts/ci/write-runtime-config.sh` (Static Web App) and by
  `WebHost/SecurityHeaders.cs`. `index.html` may inline only the import map; other boot code goes in `wwwroot/js/boot*.js`.
- `index.html` declares `<base href="/">`: a `href="#x"` in a `.razor` leaves the page. Anchors use the page path plus `#id`
  (e.g. `ApiDocsPage.PathFor`); `PageAnchorLinksTests` enforces it.
- **Playwright** E2E at repo-root `e2e/` (`e2e/tests/*.spec.ts`), run with `bash scripts/verify-e2e.sh`.

### Infrastructure

Target and detail: `specs/infrastructure.md`, `infrastructure/rbac/README.md`, `dbtools/README.md`,
`docs/design/02-previews-homelab.md`, `deploy/preview/README.md`.

- **Who hosts what.** PR previews (`https://<n>.pr.houseflow.cloud`, `https://api-<n>.pr.houseflow.cloud`) and the permanent
  **staging** of `main` (`staging.yml`) run on the **homelab** (docker compose on the `houseflow-preview` LXC, workflows
  `preview.yml`, `preview-reaper.yml`, `staging.yml`, script `scripts/preview/preview.sh`). **Azure** hosts **production**
  (`pipeline.yml` on `main`: build, shared, certificate, plan, `prod-approval` by BarbeRouss only, apply, DNS and domains) and
  the **preprod**, on demand (#350: `preprod-*` jobs of `pipeline.yml`, approval `preprod-approval`, destroyed at the end of the
  run, safety net `reaper.yml` + `scripts/ci/destroy-environment.sh`, TTL 4 h). No PR creates an Azure resource. Never trigger
  `approve-prod`.
- **Terraform** (`infrastructure/terraform/`): one root `environment/` instantiated by a `name` and a tfvars in `instances/`
  (`prod.tfvars` permanent; `preprod.tfvars` with an expiry, `bastion_enabled = false`, `demo_mode = true`, production
  region and SKUs, no fallback), followed per instance by `dns/` (DNS records) and `custom-domains/` (Azure domain bindings):
  three states per instance. `shared/` keeps only the Key Vault, the certificate and dumps identities and the `db-dumps`
  container. `modules/` holds the DNS-zone module used by `dns/`.
- **An environment owns everything it depends on**: resource group, VNet, PostgreSQL Flexible Server (`psql-houseflow-<name>`,
  `B_Standard_B1ms`, private access, Entra-only auth, database `houseflow_<name>` created by Terraform), Container Apps
  environment, API Container App (`ca-api-<name>`, image `ghcr.io/barberouss/houseflow-api`, one kept replica in production,
  scale-to-zero on an instance with an expiry), Static Web App (`swa-<name>`, Free SKU), identity. Production is the instance
  with an empty `expires_at`; the resource-group lock and the kept replica are derived from `expires_at == ""` (locals of
  `environment/main.tf`), not settable.
- **Two Azure subscriptions** (production, and a disposable one hosting the preprod, same tenant), each with its own shared
  resource group, state storage and identities. One custom role, `HouseFlow Deployer`.
- **GitHub Actions** use two OIDC app registrations (`houseflow-github-prod`, `houseflow-github-preview`), no static Azure
  secret. GitHub environments: `prod`, `prod-approval` (human gate), `preview-homelab`, `preview` (disposable subscription:
  preprod and reaper), `preprod-approval`, `staging`.
- **Bastion** (SSH tunnel to the production database): stopped by default, started on demand by `bastion.yml` (BarbeRouss
  only), stops itself within 1 h.
- **`dbtools`** (`dbtools/`, image `ghcr.io/barberouss/houseflow-dbtools`): `dump` in production (cron 02:00 UTC: copy,
  `pseudonymize.sql`, `verify.sql`, publishes `db-dumps/latest.dump` only if no personal data remains); `restore` on the
  preprod (`scripts/ci/run-dbtools-job.sh`) and in homelab previews/staging (`preview.sh up`); the API then applies the
  branch's migrations. **Every text column added to the model must be classified in `PseudonymizationTests`** (and handled in
  `pseudonymize.sql` if personal), or the test fails.
- **Containers run as non-root** (`USER $APP_UID` in the API and WebHost Dockerfiles, `USER postgres` in dbtools); CI fails if
  `id -u` is 0.
- **Health probes** (ADR-006, #595): `/alive` checks nothing (the process answers: Container Apps restarts the API only if it
  hangs); `/health` checks the database; `/health/jobs` is Healthy while the last fully successful `data-retention` pass is
  under 36 h old (date written by `RecurringJobSuccessFilter` in the Hangfire storage, hash `houseflow:job-watch`; start marker
  written at boot; always 200 when Hangfire is disabled). A Hangfire failure never restarts the API.
- **Production alert**: an external UptimeRobot probe (Free plan, outside the VM and Azure) calls `/health`, the `www`
  home page and `houseflow.cloud`, and alerts Discord #houseflow and e-mail; a 4th probe on `/health/jobs` is created
  once #595 is deployed (`docs/operations/monitoring.md`).
- **Startup guards** (`API/Configuration/StartupGuards.cs`): `DEMO_MODE` in Production and `CORS__ORIGINS=*` outside
  Development are refused at startup.

## Architecture

```
src/
├── HouseFlow.Core/              # Entities, enums (HouseRole, InvitationStatus, ApiKeyScope), HouseColors
├── HouseFlow.Application/       # Services, DTOs of services, Common/, Contracts/, IApplicationDbContext (persistence port)
├── HouseFlow.Infrastructure/    # HouseFlowDbContext, Migrations, Jobs (DataRetentionJob), Seeding, Auth (LoginThrottle), OAuth
├── HouseFlow.API/               # Controllers, Mcp/, OAuth/, Middleware/, Configuration/, Authentication/ (composition root)
├── HouseFlow.AppHost/           # Aspire orchestration (local)
├── HouseFlow.Web/               # Blazor WebAssembly frontend
└── HouseFlow.WebHost/           # ASP.NET Core host of the Web static assets
tests/  HouseFlow.UnitTests, HouseFlow.IntegrationTests (real PostgreSQL)
```

- Business logic lives in `Application/Services/` (`AuthService`, `HouseService`, `DeviceService`, `MaintenanceService`,
  `MaintenanceCalculatorService`, `HouseMemberService`, `UserAccountService`, `UserSettingsService`, `ConsentService`,
  `ApiKeyService`, `AdminService`). Services depend on `IApplicationDbContext`, never on Npgsql or the Infrastructure
  project; `HouseFlowDbContext` implements it. `ApiKeyAuthenticationHandler` and `AuditContextMiddleware` (API layer, the
  composition root) use the concrete context.
- **Only the backend computes** due dates, statuses (R1), counters, `daysUntilDue` and ordering (ADR-004,
  `docs/architecture/adr-004-backend-computes-due-dates.md`; `Application/Common/MaintenanceSchedule.cs`,
  `MaintenanceOrdering.cs`). The Web only displays them; a client-side recomputation is a bug.
- **Business dates are `DateOnly` calendar days.** A request may carry `today` (the user's calendar day); it defaults to the
  UTC day and the API answers 400 beyond 2 days of skew. `IBusinessDate` (`Application/Common/BusinessDates.cs`,
  `API/Configuration/RequestBusinessDate.cs`) is the only source of "today".

### API-First workflow

**Source of truth: `specs/openapi.yaml`.** No API DTO is written by hand, backend or frontend.

1. Edit `specs/openapi.yaml`.
2. Run `./scripts/generate-api.sh` (loops over `nswag-*.json`, post-processing included). It generates DTOs in
   `Application/Generated/Contracts.g.cs` (namespace `HouseFlow.Contracts`), controller bases in
   `API/Generated/Controllers.g.cs` (`HouseFlow.API.Generated`) and the front client (above). The MSBuild targets
   `GenerateContracts`, `GenerateControllers`, `GenerateApiClient` regenerate on build when the contract or their
   `nswag-*.json` changes.
3. Let the build point at the rest: renamed fields or enum values break the backend and the front builds.
4. Run the tests.

- **Generated files are committed** (`src/*/Generated/*.g.cs`). Builds without the nswag tool (Dockerfiles, `Web Checks`,
  E2E, publish) pass `-p:SkipNswagGeneration=true`. The `api-codegen-drift` job of `pr.yml` re-runs the script and fails on
  any diff: run the script and commit.
- NSwag v14.8.0 (dotnet local tool, `dotnet tool restore`; `"runtime": "Net110"`). Enum post-processing: NSwag writes
  `[EnumMember(Value = ...)]`, which System.Text.Json ignores; the output is rewritten to `[JsonStringEnumMemberName(...)]`
  (`PostProcessGeneratedEnums` in `src/Directory.Build.targets`, `sed -E` in the script; identical bytes,
  `GeneratedEnumSerializationTests`).
- **No runtime OpenAPI document, no interactive API explorer** (#590): the API no longer references `NSwag.AspNetCore`; the only description
  of the API is `specs/openapi.yaml`. To explore it locally, use the public reference `/{locale}/developers/api` of the web
  app or the file itself. The start-up probe of the API (E2E job, `scripts/dev-api.sh wait`) is `/health`. The unit tests
  read the contract with `NSwag.Core.Yaml` (`ApiKeySecurityContractTests`).
- `Application/Contracts/` holds hand-written helpers next to the generated types (`ContractValidation.cs`,
  `UpdateMaintenanceRequest.Partial.cs`: the update body distinguishes an absent `intervalMonths` from `null`).
- **Controllers** inherit the generated bases (one concrete controller per base, named without `Base`) and declare no verb or
  route: those live only in the contract. Services keep their own DTOs, mapped in `API/Mapping/ContractMapping*.cs`.
  Controllers: `Auth`, `Users` (profile, export, consent, settings), `Admin`, `ApiKeys`, `OAuth`, `Houses`, `Devices`,
  `Maintenances`, `Interventions`, `Members`, `Invitations`. `OAuthConnectController` (`/connect/*`, RFC endpoints) is
  outside the contract. When a controller mixes authentication kinds (`UsersController`: JWT-only RGPD actions and
  `PUT /users/settings`, which accepts an API key), `[Authorize]` and the full route sit on each action, not on the class.
- **Versioning** (ADR-003, `docs/architecture/adr-003-api-versioning.md`): any contract change bumps `info.version` in
  `specs/openapi.yaml` **and** `ApiVersionHeaderMiddleware.Version` together (header `HouseFlow-Api-Version`), or
  `ApiVersionHeaderTests` and the `api-contract` CI job (`scripts/ci/check-api-contract.sh`) fail. A contract break goes to
  BarbeRouss first.
- **Authorization**: the fallback policy requires an authenticated user, so every public route needs an explicit
  `[AllowAnonymous]`. `HttpEdge:AllowedHosts` answers 400 for other `Host` values, except `/alive` and `/health` (`/health/jobs` is not exempt: its caller uses the API host). A new REST
  route or MCP tool needs a row in `RestAuthorizationMatrix` / `McpAuthorizationMatrix` (integration tests, completeness
  checks). Permissions R5 have a single source, `Application/Common/HousePermissions.cs`, exposed to the UI as
  `capabilities`. Security audit and fixes: `docs/security/audit-2026-12-20.md`.
- **Request limits**: bodies capped at 1 MB (Kestrel plus `RequestBodyLimitMiddleware`, because `TestServer` ignores Kestrel
  options), e-mail ≤ 255 characters, new password ≤ 72 UTF-8 bytes (BCrypt) (`Application/Common/RequestLimits.cs`).
- **Fixed-date schedule**: `anchorYear` is only used when `12 % intervalMonths != 0` (`MaintenanceSchedule.cs`).

### MCP server and OAuth 2.1

- `/mcp`: MCP server for AI clients (Claude), authorized by OAuth (OpenIddict) or an API key. Tools (`Mcp/HouseFlowTools.cs`):
  `list_houses`, `get_house`, `list_devices` (`includeArchived`), `get_device`, `list_interventions`, `list_due_dates`, `log_intervention`,
  `update_intervention`, `create_device`, `update_device`. `/mcp-docs` (anonymous, rate limited) serves the API
  documentation tools (`list_operations`, `get_operation`, `search_documentation`, `get_authentication_guide`).
- A new MCP tool also needs an `McpArgumentValidation.IdHints` entry per `Guid` parameter, a `ClaudeConnectorTools` entry and
  `claudeDoc.tool.*` i18n keys, or the completeness tests fail. Usage events go through `McpUsageAnalytics` (server-side
  PostHog, ADR-001 addendum).
- OAuth endpoints `/connect/authorize|token|userinfo|revocation|register` (dynamic client registration, public clients only,
  PKCE) in `OAuthConnectController`; consent screens `Features/OAuth/`; scopes `houses:read` / `houses:write` (+
  `offline_access`) registered in code; settings in the `OAuth` section of `appsettings.json`. Public documentation pages:
  `/{locale}/developers/api` (generated from the contract by `tools/HouseFlow.ApiDocs`) and `/{locale}/developers/claude`;
  the operation reference of the API page is drawn by
  self-hosted Scalar API Reference (#557, `@scalar/api-reference`, exact version in `package.json`, bundle copied to
  `wwwroot/lib/scalar` by `scripts/copy-scalar.mjs` / MSBuild `CopyScalarBundle`, interop `wwwroot/js/api-reference.js`,
  no CDN, no outgoing call); narrative sections stay; `api-reference.json` is kept for the doc MCP server (`ApiDocsCatalog`);
  submission kit: `docs/connectors/claude-directory.md`.
- **Data Protection keys** are stored in the database (`DataProtectionKeys`, ADR-005,
  `docs/architecture/adr-005-data-protection-keys.md`).

## Key Features

### Authentication & onboarding
- Registration with e-mail/password creates **no house**; the first house comes from onboarding (P05 `/setup/house`,
  `POST /houses`). Registering through an invitation link only gives the shared house (`AuthResponse.joinedHouseId`).
- Onboarding: P05 (first house) → P06 `/setup/devices` (catalogue of device types with an editable maintenance name, interval
  and optional last intervention date); both skippable.
- JWT access token 15 min + rotating refresh token in an HttpOnly cookie, see *Sessions*.
- Landing P01 `/{locale}` with a static dashboard preview from `Features/Shared/DemoData.cs` (no API call).

### Houses and members
- Houses list P08 (only entry point for creating a house, modal M1) and house page P09. Optional address fields,
  `colorKey` banner colour (6-key palette in `Core/HouseColors.cs`: indigo, orange, green, sky, yellow, pink; editable by the
  owner), no photo.
- Invite by **e-mail + role** (Owner / CollaboratorRW / CollaboratorRO / Tenant). No e-mail is sent: the owner copies the
  link. Invitations can be re-sent (new token, expiry reset to 7 days) or cancelled; the invitee accepts or declines on P04
  `/invitations/{token}` (works signed out). Registration with `?invitation=` accepts the invitation in the same
  Serializable transaction as `POST /invitations/{token}/accept`: an invitation cannot be consumed twice.

### Devices and maintenances
- Devices through modal M2 (catalogue `Features/Shared/DeviceCatalog.cs` + « Autre »; creating from the catalogue also
  creates its suggested maintenance in the same call). Device page P10 `/devices/{id}`: maintenances (C3 rows), history.
- **Interval** (M4): one nullable `IntervalMonths`, 1–120 (`Maintenance.MaxIntervalMonths`); `null` = « Sans période »
  (no due date, no status). 1, 3, 6, 12, 24 are UI presets, « Autre » is any other n.
- **Schedule mode** (`ScheduleMode`): `AfterLastTime` (default: last intervention + period; with a period but no
  intervention there is no due date and the status is `to_fill`, « À renseigner ») or `FixedDate` (calendar grid anchored by
  `AnchorDay` / `AnchorMonth` / `AnchorYear`, starting from today when there is no intervention).
- Maintenance status values of the contract: `overdue`, `pending`, `to_fill`, `up_to_date`, `no_period`, `none`.
- « Ajouter une intervention » on each C3 row opens M3 (date prefilled with today; cost, provider, notes optional; editable
  and deletable except by tenants; cost visibility follows `CanViewCosts`).
- **Archived devices** (`Device.ArchivedAt`, UTC, null = active): `POST /devices/{id}/archive` and `/unarchive` (public, owner and RW,
  idempotent: an archived device keeps its date). No global query filter: every read that is about *following* the devices
  (`HouseService` list and detail, `MaintenanceService.GetAllTasksAsync` for the dashboard / « À renseigner » / MCP due dates,
  the invitation chips) filters `ArchivedAt == null` explicitly, while the device page, history, export and deletes need them. The
  rule « no due date, status `none` » lives once in the calculator (`MaintenanceSnapshot.DeviceArchived`), reused by the device page,
  `archivedDevices` and the export. Writes to an archived device (update device, create / update / delete maintenance, create /
  update / delete intervention) answer 409 `device_archived` through `DeviceArchive.EnsureNotArchived`, called after the access check;
  delete stays allowed. `GET /houses/{id}?includeArchived=true` fills `HouseDetail.archivedDevices` (devices, counts, chips and
  statuses never include them). MCP: `list_devices` takes `includeArchived`; no archive tool. Frontend: `MaintenanceRowItem.From`
  makes an archived device's rows read-only, P09 has the collapsed « Appareils archivés » section, P10 the banner and « Réactiver ».
- Status R1 and due dates R2 are computed server side at the caller's `today`; the dashboard P07 `/dashboard`
  (`GET /dashboard`) lists everything to handle across houses, including the « À renseigner » section.

### Analytics and usage measure
- Product analytics (PostHog EU, session replay with all text masked) are loaded **only in production and only after
  consent** (`Services/AnalyticsService.cs`, `Rules/AnalyticsConsentRules.cs`, `Features/Legal/CookieBanner.razor`;
  `docs/architecture/adr-001-product-analytics-posthog.md`). API logs go to PostHog Logs in production only
  (`adr-002-server-logs-posthog.md`). Never put personal data in an event.

## Database Schema

Entities in `src/HouseFlow.Core/Entities/`, context `Infrastructure/Data/HouseFlowDbContext.cs`, migrations in
`Infrastructure/Migrations/`. Entities have `CreatedAt` / `UpdatedAt`; soft-deletable ones also `DeletedAt`
(`ISoftDeletable`). Every change is written to `AuditLog` by `SaveChangesAsync`, which never records `PasswordHash`, `Token`,
`ReplacedByToken`, `KeyHash`, OpenIddict `Payload` / `ReferenceId` / `ClientSecret`.

- **User**: `Id`, `Email` (unique, canonical), `FirstName`, `LastName`, `PasswordHash` (BCrypt), `Theme`, `Language`,
  `IsAdmin`, `ConsentGivenAt`, `ConsentPolicyVersion`, `ProcessingRestrictedAt` (RGPD Art. 18: login/refresh refused, data
  intact), `LastLoginAt` (indexed; 24 h precision).
- **RefreshToken**: `UserId`, `Token` (SHA-256 hash, unique), `FamilyId` (indexed: tokens issued from one login), `RememberMe`,
  `ExpiresAt`, `CreatedByIp`, `RevokedAt`, `RevokedByIp`, `ReplacedByToken`, `ReasonRevoked` (`Replaced by new token`,
  `Revoked by user`, `Reuse detected`), `GraceUsedAt`; optimistic concurrency on PostgreSQL `xmin` (shadow property).
- **House**: `Name`, `Address`, `ZipCode`, `City`, `Country` (optional), `ColorKey` (required, ≤ 16), `UserId` (owner).
  No organization layer.
- **Device**: `Name`, `Type`, `Brand`, `Model`, `InstallDate` (`DateOnly?`), `ArchivedAt` (`DateTime?`, null = active), `HouseId`.
- **Maintenance**: `Name`, `IntervalMonths` (`int?`), `ScheduleMode`, `AnchorDay`, `AnchorMonth`, `AnchorYear`, `Notes`,
  `DeviceId`. There is no stored due date: it is computed.
- **Intervention**: `Date` (`DateOnly`), `Cost` (`decimal?`), `Provider`, `Notes`, `MaintenanceId`.
- **HouseMember**: `Role` (Owner, CollaboratorRW, CollaboratorRO, Tenant), `CanLogInterventions` (default true),
  `CanViewCosts`, `UserId`, `HouseId`; unique (`UserId`, `HouseId`).
- **Invitation**: `Token` (unique), `Email` (≤ 255, personal data), `Role`, `Status` (Pending, Accepted, Expired, Revoked,
  Declined), `ExpiresAt`, `AcceptedAt`, `RevokedAt`, `DeclinedAt`, `HouseId`, `CreatedByUserId`, `AcceptedByUserId`.
- **ApiKey**: `Name`, `Prefix`, `KeyHash`, `Scope` (`ReadOnly` / `ReadWrite`), `LastUsedAt`, `RevokedAt`, optional `ExpiresAt`
  (an expired key no longer counts as active), `CreatedByIp`.
- **LoginThrottle**: per-account failed-login counter keyed by an HMAC of the e-mail (`FailureCount`, `LastFailureAt`,
  `LockedUntil`); `docs/architecture/login-throttle-and-replicas.md`.
- **AuditLog**: `EntityType`, `EntityId`, `Action`, `UserId`, `Username`, `Timestamp`, `OldValues`, `NewValues`,
  `ChangedProperties`, `IpAddress`, `UserAgent`, `AdditionalData`.
- **DataProtectionKeys** (ASP.NET key ring) and **OpenIddict** tables: `OpenIddictApplications` (clients registered through
  DCR, public, no secret), `OpenIddictAuthorizations` (user consents, at most one valid per user and client),
  `OpenIddictTokens` (codes, access and refresh tokens), `OpenIddictScopes` (empty: scopes are registered in code).
  Pseudonymized dumps delete the OpenIddict tables; `--revoke-all-sessions` revokes every valid token.

## Design System

Source of truth: **`specs/ux/`**: `README.md` (hi-fi handoff: tokens, components, breakpoints, assets; wins on conflict), then
`ecrans-houseflow.html`, `popups-houseflow.html`, `spec-refonte-v2.html`. `docs/design/01-refonte-ux.md` is the functional
summary (P01–P15, M1–M7, C1–C8, R1–R7) and lists the implementation arbitrations. Everything lives in
`src/HouseFlow.Web/Styles/app.input.css`: hex CSS variables in `@layer base` (`:root` light, `.dark` dark) mapped to Tailwind
in `@theme inline`. There is no `tailwind.config.js` and no `globals.css`.

- **Colour tokens** (one name = one README token; `bg-*`, `text-*`, `border-*`…): surfaces/text `background` (#f7f5f1 / dark
  #121117), `card`, `foreground`, `muted-foreground`, `border`, `input`, `divider`, `surface-soft`, `input-bg`, `segment`;
  brand `primary` (#6366f1, text on it `primary-foreground`), `primary-text`, `primary-soft`, `primary-hover`, `brand-panel`;
  statuses R1 `late`, `due`, `ok` (+ `-soft`, `on-due`); `destructive` (+ `-border`, `-hover`, `-foreground`); `accent`,
  `ring`, `warning*` (C8 banner), `toast*` (C5).
- **Tints** derived with `color-mix()` from one attribute: device tile `[data-type="heat|wood|air|water|safe|pac|other"]`
  (`.hf-device-tile`; `Device.Type` → tint + Lucide icon in `Components/DeviceVisuals.cs`), house banner
  `.hf-house-banner[data-house-color=…]`.
- **Scales**: radii `rounded-field` 10, `-tile` 12, `-card` 16, `-banner` 18, `-modal` 20; shadows `shadow-segment|modal|sheet|
  toast|popover|hero|bar|preview` (cards have no shadow, only a 1 px `border`); widths `max-w-app` 1000, `max-w-reading` 720,
  `max-w-form` 520, `max-w-login` 400, `max-w-setup` 1160; breakpoints `sm` 640, `lg` 1024.
- **Typography**: self-hosted fonts (`wwwroot/fonts/*.woff2`, never Google Fonts: RGPD) **Bricolage Grotesque** for headings,
  **Instrument Sans** for text. Utilities `hf-hero`, `hf-h1`, `hf-h1-form`, `hf-h2`, `hf-section-label`, `hf-meta`,
  `hf-gutter`.
- **`hf-*` building blocks** (plain CSS in `@layer components`, never behind a variant or `@apply`): buttons `hf-btn` +
  `-primary|-outline|-danger|-ghost|-danger-ghost|-muted|-link|-hero`, sizes `-sm|-block|-icon` (all ≥ 44 px); fields
  `hf-label`, `hf-input` (`aria-invalid="true"` for errors), `hf-input-compact`, `hf-help`, `hf-field-error`, `hf-checkbox`,
  `hf-segmented` / `hf-segment` (`role="radio"`); surfaces `hf-card`, `hf-box` + `hf-row`, `hf-alert-error`; status pill
  `hf-pill[data-status=late|due|ok|none]` + `hf-dot`; `hf-skeleton` (off with `prefers-reduced-motion`), `hf-tabbar-space`.
- **App icon**: `wwwroot/icons/icon-{ok,due,late,none}.svg` (header logo) and `favicon-*.svg`; the calendar cell takes the
  global status colour; `ok` is the fixed icon of public pages and the PWA (`manifest.webmanifest`). See `AppIconService`.
- **Rules** (enforced in review): tokens only in `Features/`, `Layout/`, `Components/` (no raw hex, no `blue-*`/`gray-*`); no
  gradients or translucent surfaces; text contrast ≥ 4.5:1 in both themes; touch targets ≥ 44 px; inputs ≥ 16 px under
  640 px.
- **Tailwind v4 pitfalls**: classes composed in C# are scanned (`@source` covers every `.razor`/`.razor.cs`, `Api/`,
  `Components/`, `Features/` and `Localization/**/*.cs`); `text-xs`…`text-4xl` line-heights are pinned to the v3 values; `hidden` sorts before
  `inline-flex`, so on a component that already sets a display hide with `max-sm:hidden`, not `hidden sm:inline-flex`.

## Internationalization (i18n)

- **Languages**: French (default) and English. Locale = first URL segment (`/fr/dashboard`); `<html lang>` follows it
  (`index.html` at boot, then `Components/LocaleBoundary.razor`). A known route typed without locale is redirected to
  `/fr/…` keeping its query string (`AppRoutes.LocalelessRedirect`, from `NotFoundPage`); an unknown single segment is a 404.
  Public pages have a FR/EN switcher.
- **Catalogs**: `Localization/Resources/{fr,en}.json` (nested namespaces read as dotted keys by `Localization/Localizer.cs`:
  `{var}` substitution and ICU `{count, plural, one {…} other {…}}`). Components inherit `Components/AppComponentBase` and call
  `T("ns.key", new { … })`; the base class re-renders on locale change and offers `FormatDate`, `RelativeDate`,
  `FormatMoney`.
- **Conventions**: every new string goes in **both** files (same key set), no hard-coded UI text (placeholders, toast and
  aria labels included). English copy: sentence case, « Sign in », « house » (never « home »).
- **Frozen texts**, never reworded without the legal procedure (`CLAUDE.md` RGPD section): `legal.*`, `consent.*`,
  `invitations.privacyNotice*`, `footer.*`, the `Features/Legal/*Content*` components, and the FR values selected by the
  frozen `gdpr-*.spec.ts` E2E specs.

## Dark Mode

`ThemeService` applies the `dark`/`light` class on `<html>` (`hf.applyTheme` in `wwwroot/js/app.js`) and persists the choice
in `localStorage` (`houseflow_theme`). Theme (light / dark / **system by default**, `Components/ThemeToggle.razor`) and
language (`Components/LocaleSwitcher.razor`) are chosen in **P11 `/settings#preferences`**. An inline script in `index.html`
applies the stored theme before Blazor boots (no flash). Every token has a dark variant; `color-scheme` follows the theme.

## Loading UX

- `Components/AsyncSection.razor` (C6) is the standard way to load a section: `Load`, `Loading` (skeleton), `Empty`/`IsEmpty`,
  `ChildContent`, `Error(ex, retry)`, `HandleNotFound` (404/403 → inline `ErrorPage` P13). `ReloadAsync()` keeps the previous
  value and shows a failed reload as a non-intrusive error with « Réessayer ». After a mutation:
  `await _section.ReloadAsync(); await NavCounter.RefreshAsync();`.
- **Any data coming from the API shows a skeleton while loading, never « Loading… » text**: `Skeleton`, `SkeletonRows`,
  `SkeletonHeader`, `SkeletonHouseCards`; `ProgressRing` renders a skeleton while its counts are null.
  `Services/SkeletonCountCache.cs` remembers, in memory, how many rows each list had at its last load (3 the first time).
- `BusyLabel` on submit buttons; modals catch `HttpRequestException` / `TaskCanceledException` and show an error banner or
  toast (never the Blazor error screen). `Components/RetryIndicator.razor` (`Api/RetryState.cs`) shows a « reconnecting »
  banner while a transient request is retried.

## Frontend Architecture

Spec: `specs/ux/` (priority order in *Design System*) and `docs/design/01-refonte-ux.md`.

### Routes (all `/{locale}/…`, pages in `src/HouseFlow.Web/Features/`)
| Page | Route | Component |
|---|---|---|
| P01 Présentation | `/`, `/{locale}` (signed in → P07) | `Shared/Landing.razor` |
| P02 Connexion | `/login?returnUrl=&reason=restricted` | `Auth/Login.razor` |
| P03 Inscription | `/register?returnUrl=&invitation=` | `Auth/Register.razor` |
| P04 Invitation | `/invitations/{token}[?accept=1]` (works signed out) | `Invitations/AcceptInvitation.razor` |
| P05 Setup · maison | `/setup/house` | `Setup/SetupHouse.razor` |
| P06 Setup · équipements | `/setup/devices` | `Setup/SetupDevices.razor` |
| P07 Accueil | `/dashboard` | `Dashboard/Dashboard.razor` |
| P08 Maisons | `/houses` | `Houses/HousesPage.razor` |
| P14 Collaborateurs | `/collaborators` | `Houses/CollaboratorsPage.razor` |
| P09 Maison | `/houses/{id}` | `Houses/HouseDetailPage.razor` |
| P10 Appareil | `/devices/{id}` | `Devices/DeviceDetailPage.razor` |
| P11 Compte | `/settings` (`#profil #preferences #donnees #api #suppression`) | `Settings/Settings.razor` + sections |
| P12 Administration | `/admin` (non-admin → P13 403) | `Admin/AdminPage.razor` |
| P13 Erreurs 404/403 | any unknown route; 404/403 API answers | `Shared/NotFoundPage.razor`, `Components/ErrorPage.razor` |
| Confidentialité / CGU | `/privacy`, `/terms` | `Legal/PrivacyPolicy.razor`, `Legal/TermsOfService.razor` (via `LegalPage`) |
| OAuth | `/oauth/authorize`, `/oauth/consent` | `OAuth/OAuthAuthorize.razor`, `OAuth/OAuthConsent.razor` |
| Développeurs | `/developers/api`, `/developers/claude` | `Developers/ApiDocsPage.razor`, `Developers/ClaudeConnectorPage.razor` |

There is no `/houses/new` nor `/houses/{id}/devices/new`: creation is modal M1 on P08 (or P05) and M2 on P09 (or P06).

**Flows**: register → P05 → P06 → P07 (each « Passer » skips); register/login from an invitation → `AuthResponse.joinedHouseId`
→ P09; P04 « J'ai déjà un compte » → `/login?returnUrl=/{loc}/invitations/{t}?accept=1` (auto-accept after login), P03 reads
the token from such a returnUrl (`AppRoutes.InvitationTokenOf`) and locks the e-mail. Logout → P01; account deletion (M7) →
P02; restricted account on refresh → P02 `?reason=restricted`. R6: an app page without session → `/login?returnUrl=<page>`; a
signed-in user on `/login` goes to the (safe) returnUrl or P07.

**Modals**: M1 `Houses/HouseModal`, M2 `Devices/DeviceModal`, M3 `Components/MaintenanceRecordModal`, M4
`Components/MaintenanceModal`, M5 `Houses/MembersModal`, M6 `Components/ConfirmDialog`, M7 in `DeleteAccountSection`.

### Layouts (`Layout/`)
- `MainLayout`: public (footer + toasts, no header); parent of `AuthLayout` (guest-only P02/P03) and `SetupLayout`
  (`ProtectedLayoutBase`, stepper « Compte · Maison · Équipements »).
- `DashboardLayout` (`ProtectedLayoutBase`) → `AppShell` (signed-in chrome: `Header` ≥ 640 px, `ConsentBanner`, content,
  `Footer`, `TabBar` < 640 px, `ToastHost`).
- `ErrorLayout`: P13 and P01 (`AppShell` when a session is active, public otherwise); `OAuthLayout`: OAuth screens.
- `ProtectedLayoutBase.cs`: R6 redirect to `/login?returnUrl=` (history replaced), re-checked on auth-state change.

### Shared components (`Components/`)
- Base and states: `AppComponentBase`, `AsyncSection`, `Skeleton*`, `ErrorPage`, `BusyLabel`, `RetryIndicator`.
- Chrome: `Header`, `TabBar`, `NavBadge`, `Footer`, `ConsentBanner` (frozen texts), `ToastHost`, `Logo`, `AppIconScope`
  (claims the app icon for a layout), `LocaleBoundary`, `ThemeToggle`, `LocaleSwitcher`, `Stepper`.
- Domain: `MaintenanceRow` (C3) + `MaintenanceRowItem.cs`, `MaintenanceActions` (hosts M3/M4/M6 and the deletion undo),
  `MaintenanceRecordModal`, `MaintenanceModal`, `LastInterventionPicker` + `LastInterventionDate.cs`, `DuePreview.cs`,
  `HouseCard`, `DeviceRow`, `DeviceTile`, `DeviceVisuals.cs`, `DashboardHeader`, `Breadcrumb`, `StatusBadge`,
  `ProgressRing`, `Avatar`, `AvatarStack`.
- Overlays and menus: `Modal` (bottom sheet < 640 px; closes on backdrop only when mousedown and click are both on it),
  `ConfirmDialog` (focus on « Annuler »), `MenuButton`, `MenuItem`, `OverflowMenu`.

### Services (`Services/`, scoped)
- `ToastService`: one toast (6 s, held on hover/focus): `Show(text, params ToastAction[])`, `ShowError`, `Dismiss()`.
- `NavCounterService`: `ToProcess` / `Overdue` / `Total` (null until loaded) from `GET /dashboard`; `Status` (`AppStatus`:
  overdue > 0 → Late, else to-process > 0 → Due, else total > 0 → Ok, else None); `EnsureLoadedAsync`, `RefreshAsync` (call
  after every mutation that changes a status), `Reset`.
- `AppIconService`: which app icon is shown (header logo + favicon via `hf.setAppIcon`): the most recent `AppIconScope` wins;
  public layouts fix `Ok`, `SetupLayout` fixes `None`, `AppShell` follows `NavCounterService.Status`.
- `SessionService`: the single logout path (revokes the session, clears tokens/counters/toasts, arms `RedirectGuard`).
- `AnalyticsService`: consent-gated PostHog loader. `SkeletonCountCache`: see *Loading UX*.
- Routing helpers in `Auth/AppRoutes.cs` (`CurrentLocale`, `LoginUrl`, `SafeReturnUrl` (same-origin relative paths only),
  `AfterLogin`, `InvitationTokenOf`, `LocalelessRedirect`, `SectionOf`). JS interop in `wwwroot/js/app.js` (`hf.modal`,
  `hf.menu`, `hf.sections`, `hf.legal`, `hf.setLang`, `hf.applyTheme`, `hf.setAppIcon`, `hf.downloadFile`).

### Rules (`Rules/`, plain C#, tests in `tests/HouseFlow.UnitTests/Web/`)
Nothing in `Rules/` computes a status or a due date (ADR-004); it only formats and reads.
- `ClientDate`: the user's own calendar day (browser local date; `WithToday(url)` adds `?today=yyyy-MM-dd`), no time-zone
  conversion anywhere.
- `StatusRules` and `DateFormatter` (`DueStatus.cs`): API status → UI state (`FromApi`, `HasDueDate`) and label key (`LabelKey`); R4 relative dates (« en retard de N j », relative up to 60 days, « mars 2027 » beyond); `MoneyFormatter.Euros`.
- `IntervalRules`: presentation and input on a plain `int? intervalMonths` (`IsPreset`, `Words`, fixed-date labels,
  date picker ↔ anchor `ToAnchor` / `ToDate`; the year is always sent, the backend drops it when the grid does not need it).
- `DuePreview` (`Components/`): the live « Prochaine échéance » of M4 and P06 through `POST /maintenances/preview` (debounce
  300 ms, cancels the call in flight, ignores a late answer, keeps the previous value while loading, no value on error).
- `PasswordRules`, `AnalyticsConsentRules`.

## Running the Application

### Prerequisites
.NET 11 SDK, Node.js 20+, PostgreSQL (16 in deployed environments, 17 in the devcontainer and CI; Aspire can start it). Dev work is meant to run in the devcontainer
(`.devcontainer/README.md`, `scripts/feature-env.sh up|url|exec <name>`).

### Development
- **Aspire** (recommended): `dotnet run --project src/HouseFlow.AppHost` starts PostgreSQL (5432), `HouseFlow.API` (5203),
  `HouseFlow.WebHost` (the Blazor frontend, 3000) and the Aspire dashboard.
- **Manual**: `cd src/HouseFlow.API && dotnet run` (API), `bash scripts/dev-web.sh` (frontend on :3000; the API side has
  `scripts/dev-api.sh`).
- **Development seed**: `admin@admin.com` / `admin` is created at API startup in Development only (not a platform admin).
  `DEMO_MODE=true` (previews, local dev, never production) seeds the demo account `demo@demo.com` (`DemoDataSeeder`, static
  data set), which is a platform admin.

### Sessions (`AuthService`, `AuthController`)
- Login with `rememberMe: true`: refresh token and cookie valid **365 days**, renewed on every refresh (sliding); otherwise
  **24 h** server side and a **session cookie**. Registration opens a plain session. Each login opens a **family**
  (`FamilyId`); `/auth/refresh` rotates inside it. `Token` stores the SHA-256 hash, never the cookie value.
- **Reuse detection**: presenting an already-rotated token within a **30 s grace period** (two tabs booting with the same
  cookie, or a lost refresh response) returns the parent's single **grace sibling**, derived deterministically
  (HMAC-SHA512 under a key derived from `Jwt:Key`) so every replay gets the same one while it is unused. Beyond the window or
  once the sibling is used, the whole family is revoked (`Reuse detected`) and the caller gets 401; other devices are
  untouched.
- **Concurrent rotation**: the optimistic concurrency token on `xmin` makes the loser of a race re-read and take the grace
  path; only a lost race (Postgres `23505` or the `xmin` conflict) is caught there, any other database error is a 5xx.
  Covered on real PostgreSQL by `SessionHardeningTests`.
- `/auth/logout` revokes every active token of the cookie's **family** (set-based `ExecuteUpdate`, no per-token audit entry),
  including a grace sibling. **10 sessions max** per user (a new login evicts the least recently used family); revoked or
  expired tokens are pruned after 7 days.
- The cookie is `HttpOnly`, `Path=/api/v1/auth`, `Secure` outside Development, `SameSite` from `Auth:CookieSameSite` (**Lax**
  by default: CSRF protection on refresh/logout; `None` only where front and API are on different sites: the local/CI E2E
  API, which reproduces that cross-site case in `session-persistence.spec.ts`). `AuthController` tries every `refreshToken`
  cookie sent and `ClearLegacyIfPresent` removes an old `/`-path duplicate (it caused 401 on refresh).
- **Frontend**: the access token is in memory; the session survives reloads and restarts through the cookie exchanged at boot
  (`SessionRefresher`, `App.razor`). The boot refresh only runs when the **session hint** (`localStorage` `houseflow_session`
  = "1", set on login/register/refresh, removed on logout or when the server rejects the cookie) is present: a logged-out
  visitor gets the login page with no API round-trip (the API of an ephemeral environment cold-starts in ~30 s). While
  restoring, `App.razor` shows the `index.html` splash and gives up after 45 s. Only a 401 on refresh ends the session; 429,
  5xx and network errors are transient.
- **Rate limits** (`API/Configuration/HttpEdge.cs`, Production and Staging only, per client IP, IPv6 per /64): login and
  register 5/min (`Credentials`), refresh/logout/revoke 60/min (`Session`: every page load refreshes), OAuth token 30/min,
  client registration 5/min, public docs 60/min, 200/min overall. A 429 is ProblemDetails `rate_limited` with `Retry-After`
  (exposed to CORS; `UseCors` runs before `UseRateLimiter`). The counters are per process, so ceilings are multiplied by the
  replica count. On top, a **per-account login throttle** in the database (5th consecutive failure locks 1 min, then 2, 4, 8,
  15; 429 `login_throttled`): `docs/architecture/login-throttle-and-replicas.md`.
- **E-mails are canonical** (`EmailNormalizer`: trimmed, lower-case) on register, login, profile update and invitations.
- Not yet: revoking every session on password change (there is no password-change endpoint).

### Administration
Users flagged `IsAdmin` get the `Admin` role claim in their JWT and can open `/{locale}/admin` (global stats, user list with
search/pagination, grant/revoke admin). Backend: `AdminController` (`[Authorize(Roles = "Admin")]`) → `AdminService`. API keys
never carry the role. Role changes apply at the target's next login or JWT refresh (15 min max). First admins come from
`Admin:BootstrapEmails` (`src/HouseFlow.API/appsettings.json`; override `Admin__BootstrapEmails__N`; `AdminBootstrap` promotes
existing accounts at startup and new ones at registration). `scripts/dev-api.sh` and the CI E2E job add
`e2e-admin@houseflow.test` for the admin Playwright suite.

### Testing
- **Unit and integration**: `dotnet test` (`tests/HouseFlow.UnitTests`, `tests/HouseFlow.IntegrationTests`: real PostgreSQL,
  database `houseflow_test` reset by `IntegrationTestFixture`; `POSTGRES_HOST` in the devcontainer). Frontend build:
  `dotnet build src/HouseFlow.Web`; JS syntax: `node --check src/HouseFlow.Web/wwwroot/js/*.js`.
- **E2E** (Playwright, `e2e/`): `bash scripts/verify-e2e.sh` always restarts the API and the frontend (a dev server started
  before a `dotnet build` serves a stale `_framework` manifest and the WASM app never boots). Several worktrees on one
  machine: `POSTGRES_HOST=localhost API_PORT=5301 WEB_PORT=3301 DB_NAME=houseflow_a bash scripts/verify-e2e.sh`. Fixtures
  `e2e/fixtures/` (`auth.ts`, `maintenance-seed.ts`, `db.ts`), page objects `e2e/pages/`; selectors use `data-testid` or roles,
  never Tailwind classes. The frozen `gdpr-*.spec.ts` must pass **without being edited**.
- **Completeness and drift tests**: REST and MCP authorization matrices (see *Architecture*), `PageAnchorLinksTests`,
  `GeneratedEnumSerializationTests`, `PseudonymizationTests`.
- **Devcontainer gotchas** (`.devcontainer/README.md`): serialise heavy commands with `flock -o /tmp/hf-heavy.lock <cmd>`;
  Playwright's Chromium needs `cd e2e && npx playwright install chromium` once per container; after `docker compose` restarts,
  delete root-owned `obj/**/*.Up2Date|*.cache` files if MSBuild fails (MSB3374), and run `dotnet tool restore` again for NSwag;
  never build the same projects from the host and the container. A stuck build: `dotnet build-server shutdown`. The host
  browser reaches the app through the ports of `scripts/feature-env.sh url <name>` (`HOST_WEB_PORT` / `HOST_API_PORT`).

## RGPD / Data Protection

Dossier: `docs/gdpr/` (register Art. 30 `processing-register.md`, LIA, retention policy, subprocessors, rights-requests
log, `README.md`), `docs/security/breach-notification-procedure.md`, `breach-register.md`, `SECURITY.md`. Maintenance rule
in `CLAUDE.md`: any new personal data, purpose, recipient or retention period updates the register, the privacy policy (and
both policy-version constants), the retention policy/job and the subprocessors list in the same PR.

- **Legal basis**: account, houses, devices, maintenance = contract (Art. 6(1)(b)); security, audit, refresh tokens,
  invitations = legitimate interest. The registration checkbox accepts the **Terms of Service** and gives notice of the Privacy
  Policy (Art. 13); it is not an Art. 7 consent. Technical names keep `consentAccepted`, `ConsentGivenAt`,
  `ConsentPolicyVersion`. Storage strictly necessary (refresh cookie, `houseflow_session`, `houseflow_theme`) needs no
  banner; analytics (PostHog) is consent-gated (see *Analytics*).
- **Endpoints** (`specs/openapi.yaml`, *USER ACCOUNT & RGPD*, all authenticated): `GET /users/me` (Art. 15, includes
  `consentRequired`), `PUT /users/me` (16, 409 if e-mail taken), `DELETE /users/me` (17: body `{password}`, immediate hard
  delete; owned houses go to the oldest collaborator (RW then RO) else are deleted; memberships, refresh tokens and API keys
  removed; audit logs anonymised and an `AccountDeleted` trace kept), `GET /users/me/export?format=json|csv` (15 + 20; never
  secrets nor third-party identities; 1 export/hour → 429; audit `DataExport`; CSV neutralises spreadsheet formulas),
  `POST /users/me/consent` (re-acceptance of the current version), `POST /auth/register` (`consentAccepted` must be `true`).
- **Retention** (`DataRetentionJob`, Hangfire daily 03:00 UTC, section `DataRetention` of `appsettings.json`, batched,
  idempotent; a pass with a failed rule throws so that Hangfire replays it and `/health/jobs` sees no success): IP truncation after 30 days on audit logs, refresh tokens and API keys (`IpAddressAnonymizer`); revoked or
  expired refresh tokens and revoked or expired API keys purged after 30 days; audit logs anonymised after 1 year, deleted after 3
  years; soft-deleted entities, expired invitations and unused OAuth clients after 30 days; idle `LoginThrottle` rows after
  24 h. Inactive accounts (3 years): manual procedure.
- **Security (Art. 32)**: password 8 characters with lower, upper, digit and special (see `SECURITY.md`); refresh tokens
  hashed; CI `dependency-audit` job (`dotnet list package --vulnerable` + `npm audit`; fails on High/Critical in direct packages
  of deployed projects) + weekly Dependabot; `dotnet HouseFlow.API.dll --revoke-all-sessions` kill-switch (breach procedure);
  no e-mail, IP or token in logs; production data leaving production is pseudonymised and verified by `dbtools/`.
- **Frontend**: `Features/Legal/` (`LegalConstants.PolicyVersion` must equal `GdprPolicy.CurrentPolicyVersion`),
  `Components/Footer.razor`, `Components/ConsentBanner.razor` (non-blocking re-acceptance banner), Settings sections
  *Profil* / *Mes données* / *Supprimer mon compte*. E2E: `e2e/tests/gdpr-account.spec.ts`, `gdpr-consent-legal.spec.ts`.
- Decided: controller = Rouss Consulting SRL, contact `privacy@houseflow.cloud`, lead supervisory authority = APD (Belgium).
  Open human actions: `docs/gdpr/README.md` § 7.
