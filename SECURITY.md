# Security Policy

## Overview

HouseFlow is a home maintenance tracker: a .NET API, a Blazor WebAssembly front end and an MCP / OAuth 2.1
interface for AI clients, hosted on Azure (West Europe).

This document describes the security measures that are in place **today** and how to report a vulnerability.
Every measure below was checked against the code or the configuration it cites, in the security audit of
2026-12-20: [`docs/security/audit-2026-12-20.md`](docs/security/audit-2026-12-20.md) (findings, risk and decision
for each point; the report is the reference, this file is its summary). Measures that are not in place yet are
listed under [Known limitations](#known-limitations), never above.

## Security measures

### 1. Authentication and sessions

- **Passwords**: 8 characters minimum with a lowercase letter, an uppercase letter, a digit and a special
  character (`specs/openapi.yaml`, `RegisterRequest.password`), and at most 72 characters and 72 UTF-8 bytes
  (BCrypt reads 72 bytes only, so a longer password is refused rather than silently truncated); a password to
  verify (sign-in, account deletion) is bounded at 1024 characters. Hashed with BCrypt, never logged and never
  copied into the audit trail.
- **Access token**: a signed JWT (HS256) valid 15 minutes; issuer, audience, lifetime and signature are validated
  without clock tolerance. The signing key comes from the environment (`JWT__KEY`) and the API refuses to start
  with a key shorter than 32 characters. The admin role travels in the JWT only, never in an API key.
  The front end keeps the access token in memory.
- **Refresh token**: 512 random bits, only its SHA-256 hash is stored, rotated at every use. Replaying a token
  that was already rotated revokes the whole token family (except for a 30-second grace window for concurrent
  tabs). At most 10 sessions per user; signing out revokes the family; a restricted account (GDPR Art. 18)
  cannot refresh. Lifetime: 24 hours, or 365 sliding days with "Remember me".
- **Refresh cookie**: `HttpOnly`, `Secure` everywhere except Development, `SameSite=Lax`, path limited to
  `/api/v1/auth`. The token is never returned in a response body.
- **Kill switch**: `dotnet HouseFlow.API.dll --revoke-all-sessions` revokes every refresh token and API key
  (incident procedure: [`docs/security/breach-notification-procedure.md`](docs/security/breach-notification-procedure.md)).
- **API keys**: 32 random bytes, only the SHA-256 hash is stored, shown once, at most 5 active keys per user. A key
  can be given a lifetime at creation (30 days, 90 days, 1 year or none); an expired key answers 401 like an unknown
  one, no longer counts in the limit of 5 and is purged 30 days after its expiry.
  A `ReadOnly` key cannot write (enforced by a global filter). Keys cannot manage keys, the profile, OAuth
  grants or administration (JWT only) and are refused by the MCP server.
- **OAuth 2.1 for AI clients** (`/connect/*`, OpenIddict): authorization-code flow only, PKCE S256 required,
  15-minute access tokens, 30-day refresh tokens with strict rotation (a replay revokes the whole authorization),
  token audience bound to the resource (RFC 8707), token and authorization re-read at every call so a revoked
  consent cuts access at once. Dynamic client registration accepts public clients only, with `https://` or
  loopback redirects, and an explicit consent screen showing the client and its redirect host. Client ID
  Metadata Documents are fetched through a hardened client (public address resolved and checked at connection
  time, port 443, no redirect, 16 KB, 5 s).
- **Startup guards** (`src/HouseFlow.API/Configuration/StartupGuards.cs`): the API refuses to start in Production
  with `DEMO_MODE`, and outside Development with `CORS__ORIGINS=*`.

### 2. Authorization

- A house member's rights (owner, read-write collaborator, read-only collaborator, tenant) are defined in one
  place (`HousePermissions`) and checked **server-side, per resource**. A user who is not a member of a house
  gets 404; a member without the right gets 403.
- The admin endpoints require the `admin` role carried by the JWT.
- The MCP server (`/mcp`) accepts OAuth tokens only, with the right audience and a scope covering the tool.
  The public documentation server (`/mcp-docs`) strips every credential before authentication.
- **Authenticated by default**: a fallback policy requires a signed-in user on every endpoint that declares no
  authorization, so a route added without `[Authorize]` answers 401. Anonymity is declared with an explicit
  `[AllowAnonymous]` / `.AllowAnonymous()`: `register`, `login`, `refresh`, `GET /invitations/{token}`,
  `/connect/authorize`, `/connect/token`, `/connect/register`, `/health`, `/health/jobs`, `/alive`, `/mcp-docs` and
  `/.well-known/oauth-protected-resource*` (the OpenIddict discovery and key documents are served before
  authorization). A request to an unknown route without credentials gets 401, not 404.
- **Accepted hosts**: the `Host` header must be one of `HttpEdge:AllowedHosts` (the API's own host names, set per
  environment), otherwise 400, so that the URLs built from it (consent page, protected-resource metadata)
  cannot be steered. `/health` and `/alive` are exempt (the platform probes send the pod address; `/health/jobs` is not, its caller uses the API host); an empty
  list disables the filter. The default Azure host name (`*.azurecontainerapps.io`) is not accepted.
- The REST authorization is tested operation by operation (9 actors x 51 operations), with a completeness guard
  that fails the CI when a route is not classified.

### 3. Input handling

- Contract constraints (`specs/openapi.yaml`) are generated into DataAnnotations and enforced on every request
  (HTTP 400 `validation_failed`).
- Request bodies are limited to 1 MB (HTTP 413; `/connect/register` keeps a stricter 16 KB); e-mail addresses to 255
  characters.
- No raw SQL: all queries go through Entity Framework. The CSV export neutralises spreadsheet formulas.
- Rate limiting per client IP (IPv6: per /64), active in Production and Staging, HTTP 429 with `Retry-After`:
  authentication (login, registration) 5/min; session (refresh, sign-out, revocation) 60/min; OAuth token 30/min;
  OAuth client registration 5/min; MCP documentation 60/min; global fallback 200/min. Counters live in the
  memory of one process (see `docs/architecture/login-throttle-and-replicas.md`).
- Invitation tokens are 256 random bits, single-use and bound to the invited e-mail address.
- Login answers identically for an unknown account and a wrong password.
- Failed logins are also throttled **per account** (issue #539), which is what the 8-character password policy relies on
  (CNIL 2022): after 5 consecutive failures on an e-mail address, attempts are refused (HTTP 429 `login_throttled`,
  `Retry-After`) for 1 minute, then 2, 4, 8 and 15 minutes at most, without checking the password, whether or not
  the address has an account. A success or 24 hours without failure resets the counter. The state is in the database
  (a keyed hash of the e-mail, not the address), so it holds with several replicas. A third party who knows an
  address can delay its owner's login by at most 15 minutes at a time: accepted, rather than a permanent lock-out.

### 4. HTTP headers and front end

- The API sends `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy:
  strict-origin-when-cross-origin`, a restrictive `Permissions-Policy`, `Content-Security-Policy: default-src
  'none'; frame-ancestors 'none'` and HSTS (one year, `includeSubDomains; preload`) on HTTPS responses
  (`SecurityHeadersMiddleware`).
- CORS allows the front-end origin only, with credentials; methods are limited to GET, POST, PUT and DELETE.
- The front end sends `Content-Security-Policy: frame-ancestors 'none'` and `X-Frame-Options: DENY`
  (`staticwebapp.config.json`); see [Known limitations](#known-limitations) for what it does not send yet.
- Blazor encodes output by default and the front-end code uses no raw HTML, `eval` or `document.write`.
- The only third-party script is PostHog (EU), loaded after the visitor's consent, with masked capture.

### 5. Data and logs

- **No personal data in application logs**: events are correlated by user id, never by e-mail, IP address, token
  or password. The log export to PostHog goes through a scrubber that removes sensitive properties and masks
  e-mail addresses and IPv4 addresses.
- **Audit trail** (`AuditLogs`): every change to every entity, with secrets (`PasswordHash`, tokens, API key
  hashes) excluded; anonymised after 1 year and purged after 3 years
  ([`docs/gdpr/data-retention-policy.md`](docs/gdpr/data-retention-policy.md)).
- **Database**: Azure Database for PostgreSQL with no public access, reachable from the private network only,
  Entra ID authentication without a password, encrypted at rest by the platform.
- **Non-production copies** are pseudonymised by a script that is verified by an integration test; the data
  protection key ring is removed from them.
- No production secret is stored in the repository: secrets are injected through environment secrets and
  Container Apps secrets.

### 6. Infrastructure and CI

- Two Azure subscriptions (production and disposable), one identity per subscription, GitHub-to-Azure
  authentication by federated OIDC with no long-lived Azure secret (`infrastructure/rbac/`).
- GitHub Actions are pinned by commit SHA, workflow permissions are declared per workflow, and no workflow uses
  `pull_request_target`, `issue_comment` or `workflow_run`. A guard script (`scripts/ci/check-self-hosted-guard.sh`)
  keeps self-hosted runners away from untrusted triggers.
- Base container images are pinned by digest.
- Dependencies: Dependabot every week (NuGet, npm, GitHub Actions) and a CI job that fails on High or Critical
  vulnerabilities in direct packages. At the date of the audit no vulnerable package was reported.
- The SSH bastion is stopped by default and started on demand by the maintainer, then stopped automatically.

## Known limitations

These points were identified by the audit and are tracked for correction; they are not presented as measures
in place.

- The front end does not set a full Content Security Policy nor the usual hardening headers yet.
- Sign-in attempts are limited per IP address (in memory of one process) and, since issue #539, per account (in the
  database, progressive delay up to 15 minutes; see section 3).
- The API container does not run under a dedicated non-root user yet.
- Not implemented: e-mail verification, two-factor authentication, password reset and password change.
- GitHub repository settings (workflow approval for outside contributors, branch protection, secret scanning)
  could not be read during the audit and are not claimed here.

## Reporting a vulnerability

Please report it to **security@houseflow.cloud** and include:

- a description of the vulnerability,
- the steps to reproduce it,
- its potential impact,
- a suggested fix, if you have one.

We aim to acknowledge your report within 5 working days. This is an indicative target, not a contractual
commitment. Please give us a reasonable time to fix the issue before any public disclosure, and do not access or
modify data that is not yours.

**In scope**: the HouseFlow API, the HouseFlow front end and the HouseFlow infrastructure.

**Out of scope**: denial-of-service attacks, social engineering of users or staff, and third-party services
(report those to the provider).

## Audit

The latest audit is [`docs/security/audit-2026-12-20.md`](docs/security/audit-2026-12-20.md).

## Related documents

- Personal data protection: [`docs/gdpr/README.md`](docs/gdpr/README.md) (processing register, retention policy,
  sub-processors).
- Personal data breach procedure: [`docs/security/breach-notification-procedure.md`](docs/security/breach-notification-procedure.md).
