# ADR-003 — API versioning and breaking-change policy

- **Status**: accepted (decisions validated by BarbeRouss on 2026-12-14; architect plan, issue #424); amended by #465 for the pre-launch phase (section 2 bis).
- **Context owner**: architect. Written by dev.
- **Follow-ups**: #425 (CI contract check, version header), #426 (Home Assistant integration).

## Context

Until now the only client of the API was the Blazor frontend, deployed together with the API: a contract change could
never reach a client that did not know it. External clients are coming (the Home Assistant integration, users' scripts
with an API key, the MCP client). They are released on their own schedule, so an API change can now break them silently.
`specs/openapi.yaml` is the source of truth of the contract (`info.version: 1.0.0`, every route under `/api/v1`), but no
rule says when the version changes, what counts as a break, or how long an old behaviour is kept.

## Decision

### 1. What breaks the contract

The `oasdiff breaking` list is taken as is: removing or renaming a route or a field, making a parameter required,
changing a type, adding a required request field, and so on. Two additions of ours:

- **a value added to an enum in a response** is a break (a client with an exhaustive `switch` fails on it);
- **an error `code` changed or removed** is a break (clients react to `ErrorResponse.code`).

Adding an optional field, an optional parameter or a route breaks nothing. **Clients MUST ignore unknown fields** in
responses. A new enum value is the one addition clients cannot safely ignore, which is why it is classified as a break.
The Blazor client, the Home Assistant integration and any script must be written that way.

### 2. How to version

- **One living version, `/api/v1`.** `info.version` in `specs/openapi.yaml` follows SemVer: **MAJOR** = a break,
  **MINOR** = a compatible addition, **PATCH** = a fix with no effect on the contract. It stays `1.0.0` until the first
  contract change after this ADR (see 2 bis for the pre-launch phase, which uses `0.y.z`).
- **A break goes through deprecation first**: add the new behaviour, mark the old one `deprecated: true` in the contract,
  and send the `Sunset` header (RFC 8594, HTTP date) on the responses of the deprecated operation. The optional
  `Deprecation` header (RFC 9745) may accompany it. The `Sunset` date respects the minimum durations below.
- **A `/api/v2` prefix is opened only if a break is unavoidable.** `/api/v1` is then served in parallel for the
  support duration. Two versions in parallel are expensive for one developer: add rather than break as long as possible.

### 2 bis. Pre-launch phase (`0.y.z`) — amendment of #465

The policy above protects clients that exist. As long as the API is **not publicly announced** (no Home Assistant
integration released, no documented key for third parties), the only real client is the Blazor frontend, deployed with
the API. Until then:

- `info.version` is **`0.y.z`** (SemVer: in 0.x, any version may break). A break raises the **MINOR**; a compatible
  addition or a fix raises the PATCH. There is **no deprecation period, no `Sunset` header and no `/api/v2`**: the old
  route or field simply disappears. The `/api/v1` prefix does not change.
- The contract was implicitly `0.1.0` until #465 (`1.0.0` was a default that was never announced). #465 renames the
  maintenance vocabulary of the contract and of the MCP tools (`Maintenance`, `Intervention`, `DueDate`; see the
  glossary of `specs/requirements.md`) and bumps the version to **`0.2.0`**.
- **Opening to the public** is a decision of BarbeRouss. At that moment the version becomes **`1.0.0`**, the MCP tool
  names become permanent, and sections 1 to 5 apply in full (deprecation, support durations, `/api/v2`).
- The CI contract check (#425), if delivered, accepts in `0.y.z` a break accompanied by a MINOR bump.
- Analytics event names (PostHog) keep their historical names, even if they contain an old term: renaming them would cut
  the continuity of the series.

### 3. Support duration

- **12 months** for an obsolete major version, from the announcement to the shutdown.
- **6 months minimum** for a route or a field deprecated within the same major.

Both values can be changed by a new ADR.

### 4. Public and internal routes

- **Public**: every operation reachable with an API key or with the connector's OAuth token, i.e. with `ApiKeyAuth` in
  its `security` in the contract. Public operations are under the policy.
- **Internal**: every other operation. It is marked `x-internal: true` **at the operation level** (not the path) in
  `specs/openapi.yaml`. Internal operations are excluded from the CI check (#425) and may change without a version bump.
- **Outside the contract and the policy**: `/connect/*` and `/.well-known/*` (OAuth 2.1, they follow the RFCs), `/mcp`
  (versioned by the MCP protocol) and `/health`.

The criterion is `ApiKeyAuth` in `security`, applied route by route; it is not a guess from the path. Some routes
that look internal are therefore public (see below). Making one of them internal later means removing `ApiKeyAuth`
from it, which is a break and goes through this policy.

**Internal operations (21)**

- Anonymous: `POST /auth/register`, `POST /auth/login`, `POST /auth/refresh`, `GET /invitations/{token}` (invitation
  preview in the browser).
- Browser session only (`bearerAuth` alone): `POST|GET /users/api-keys`, `DELETE /users/api-keys/{id}`,
  `POST /oauth/session`, `GET /oauth/clients`, `GET|POST /oauth/authorizations`, `DELETE /oauth/authorizations/{id}`,
  `GET|PUT|DELETE /users/me`, `GET /users/me/export`, `GET|POST /users/me/consent`, `GET /admin/stats`,
  `GET /admin/users`, `PUT /admin/users/{id}/admin`.

**Public**: all the others (houses, devices, maintenances and interventions, dashboard, due dates,
members, collaborators, `/users/settings`, authenticated invitations), **including** `POST /auth/logout`,
`POST /auth/revoke`, `POST /houses/{houseId}/invitations`, `POST /invitations/{token}/accept|decline`,
`DELETE /invitations/{invitationId}` and `POST /invitations/{invitationId}/resend`, which accept `ApiKeyAuth`.

The source of truth of the list is the `x-internal: true` markers in `specs/openapi.yaml`; the list above is its state
when this ADR was accepted. The classification rests on the contract: if the contract and the real authentication
schemes diverge, the contract is wrong and is fixed (#425 may add a test that compares them).

### 5. Compatibility contract with Home Assistant

- **The API announces its version** in the response header **`HouseFlow-Api-Version: <info.version>`** (e.g. `1.0.0`),
  without the `X-` prefix (RFC 6648). It is present on **every** response under `/api/v1`, errors included (401, 4xx,
  5xx), so that the integration can read it even with an invalid key.
- **No dedicated version route**: any call (e.g. `GET /api/v1/houses`) returns the header. A `/version` route would add
  public surface for no need.
- **The integration reads the header at installation and at every refresh**, and declares the major version it
  supports. If the API major is newer than the supported one, or if the version is lower than the minimum the
  integration requires, Home Assistant shows a **repair issue** with a clear message instead of a silent error.
- **Every MAJOR bump of the API requires a release of the integration before the end of the support period.**
- The header and the version constant (one single source of truth, aligned with `info.version`) are implemented in #425;
  the integration side in #426. This ADR only fixes the principle and the name.

## What this ADR leaves open

- The header and the CI check are delivered by #425. The header comes from
  `ApiContract.Version` (middleware before the HTTP edge, kept equal to `info.version` by a unit test). The check is
  the `API Contract` job of `PR Checks` (`scripts/ci/check-api-contract.sh`, `oasdiff` pinned): it drops the
  `x-internal` operations from both contracts, then fails a breaking change that does not raise `info.version`
  (base in `0.y.z`: MAJOR or MINOR; base from `1.0.0`: MAJOR). **Reading a failure**: the message lists each break and
  the version to reach; set `info.version` to it (`0.y.z`: next MINOR, e.g. `0.6.2` → `0.7.0`; from `1.0.0`: next
  MAJOR) **and** `ApiContract.Version` to the same value. A compatible change keeps passing without a bump, with a note
  in the job summary: still bump MINOR for an addition and PATCH for a fix, as §2 says. The values of the `code` field of
  `ProblemDetails` are free text in the contract, so a changed code is not detected: make it an `enum` when the API
  goes `1.0.0`.
- The integration's repair-issue wording and its minimum-version setting: #426.

## Consequences

- Any PR that changes `specs/openapi.yaml` must classify its change (break, addition, fix) and bump `info.version`
  accordingly once the CI check exists (#425).
- A new operation is public by default; it is marked `x-internal: true` only if it cannot be called with `ApiKeyAuth`.
- No behaviour change in the API with this ADR: only documentation and contract markers.
