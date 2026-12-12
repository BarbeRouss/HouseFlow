# ADR-001 — Product analytics with PostHog (EU Cloud, consent, anonymous sessions)

- **Status**: accepted (BarbeRouss, 2026-12-08, issue #439); implemented in the PR closing #439.
- **Context owner**: product / architect. Written by dev.

## Context

HouseFlow had no measure of real usage: only `/admin/stats` (aggregated counters from the API). The owner wants page
views, clicks, journeys, retention and session replay, to decide on facts. Until now the product had **no third-party
tracker and no cookie banner**, on purpose (`docs/gdpr/README.md` §4): the privacy policy said so.

Constraints: no cost (a free tier with no credit card, collection stops at the limit), data in the EU, GDPR/CNIL
compliant, nothing sent from any environment but production, and no personal data leaking into session replays
(house and device names, notes, e-mails, OAuth and invitation tokens).

## Decision

**PostHog Cloud EU (Frankfurt), free tier, session replay with all text masked, loaded only after consent and only
in production.** Frontend only: no API, no OpenAPI, no migration; no browser PostHog data ever transits through the backend (the server-side MCP events of #451 are a separate flow: see the addendum).

- **Production only, by construction.** The public project key (`phc_...`, public by nature but configuration, not code)
  is the runtime config key `PostHogKey` of `wwwroot/appsettings.json`. `scripts/ci/write-runtime-config.sh` writes it
  only when given a valid 4th argument, and only the `apply-prod` deployment step passes it (GitHub repository
  *variable* `POSTHOG_KEY`). Preview, staging, preprod, local dev and E2E pass nothing: `AppConfig.AnalyticsEnabled`
  is false, so **no script, no request, no banner, no « Gérer mes cookies » link**. There is no "is this production?"
  check in the app to get wrong.
- **Consent first** (`AnalyticsService`, `AnalyticsConsentRules`, `CookieBanner`). Nothing about PostHog is in
  `index.html` or in the app bundle: `js/analytics.js` is imported, and it injects PostHog's loader, only once an
  `accepted` choice exists. The choice is stored in `localStorage` (`hf-analytics-consent`: `{choice, at}`), is not
  personal data, is never sent to a server and expires after 183 days (CNIL: 6 months at most). A refusal, no
  answer, an expired, corrupted or future-dated choice all mean: no PostHog. The banner is rendered once at the root
  of the app (every layout), « Accepter » and « Refuser » are the same component with the same style, it does not
  block the app (no overlay, no cookie wall), and « Gérer mes cookies » (footer) reopens it. Withdrawal calls
  `opt_out_capturing`, stops the recording, resets and removes the `ph_*` keys.
- **Anonymous sessions.** `person_profiles: 'never'`, never `identify` (no e-mail, name or internal id). A user id may be
  the subject of a later issue if per-user retention proves necessary.
- **Masking.** `mask_all_text`, `mask_all_element_attributes`, replay `maskAllInputs` and `maskTextSelector: '*'`,
  no network body/headers, no network performance capture, `ip: false` (and the project setting « Discard client IP
  data », to be enabled by the owner and recorded in the processing register).
- **URL stripping on every event** (`before_send`): query string and fragment removed from every URL property, token
  segment of `/invitations/{token}` replaced. Preferred over a list of sensitive routes: a route added later cannot
  leak a token. Replay is additionally paused on `/oauth/*` and `/invitations/*` (`urlBlocklist`).
- **Pageviews** on SPA navigation: `capture_pageview: 'history_change'` (Blazor navigates with `history.pushState`).

## Consequences

- First sub-processor of analytics and end of « no cookie banner » (production): privacy policy, processing register
  (TR-10), sub-processors (PostHog Inc., DPA to sign by the owner, DPF + SCC), retention policy and the GDPR README are
  updated in the same PR. The policy version moves to 2026-12-11: **every existing user must re-accept the policy at
  their next sign-in** (expected).
- Dormant until the owner creates the project (no card), signs the DPA, enables « Discard client IP data » and sets
  the repository variable `POSTHOG_KEY`; the next production deployment then turns analytics and the banner on.
  Session recording also has to be enabled in the PostHog project settings.
- Query parameters are never analysed (no use case today).
- The free tier limit stops the collection; there is no cost to control.

## Risks and trade-offs

- **Leak in a replay**: mitigated by the masking above; to be checked once on the first production replays.
  Attribute values in the replay DOM snapshot are not covered by `mask_all_element_attributes` (that setting is for
  autocapture): the blocklisted routes are the ones that carry secrets.
- **posthog-js is loaded from PostHog's CDN, not pinned**: a trusted third party with full JavaScript access to the
  page once consent is given. Accepted for simplicity: bundling the npm package would add a JavaScript build to a
  Blazor WebAssembly project.
- **CSP**: the frontend CSP is only `frame-ancestors 'none'` today, so it does not block PostHog. A stricter CSP must
  allow `https://eu-assets.i.posthog.com` (script), `https://eu.i.posthog.com` (connect) and `worker-src blob:`
  (replay).

## Alternatives rejected

- **Plausible / Matomo self-hosted**: no session replay (or a server to host and secure), which was the point.
- **Azure Application Insights**: no replay, cost risk, tied to the Azure subscription.
- **PostHog without consent (cookieless, memory persistence)**: session replay and autocapture are not strictly
  necessary to deliver the service, so they require consent anyway; a consent banner is the compliant choice.
- **Detecting production in the app** (host name check): fragile; the deployment writing the key is the single switch.

## Addendum — server-side events (issue #451, 2026-12-12)

PostHog now also receives events **from the API**, with **no consent**: the usage of the MCP servers (`/mcp`, `/mcp-docs`). It does
not contradict the decision above, because these events are **anonymous by construction** and involve **no tracker on the device**
(nothing is stored or read on the user's terminal), so neither a consent (art. 5(3) ePrivacy) nor a banner applies; the legal basis
is the legitimate interest (LIA § 4, register TR-11).

- **One interception point.** A single call-tool filter around the execution of every tool (`McpUsageAnalytics`), registered before
  the argument validation so that a validation error is measured too. No call in each tool: a new tool is measured with no code.
- **A random `distinct_id` per call.** The MCP server is stateless (no session, no user), so the identifier of an event is a UUID
  drawn for each call, with `$process_person_profile = false` and `$geoip_disable = true`: we measure calls, not unique users, and
  two calls of the same user cannot be linked. Never the account id, the `sub` of the token, the OAuth client id, an e-mail or an IP.
- **No values, no messages.** Only the tool name, the server called, the client software (name/version announced, `User-Agent`,
  `X-Anthropic-Client`, cut to 256 characters), the duration, the result and, on failure, a **fixed code** (`validation`,
  `tool_error`, `cancelled`, `internal`) — never `exception.Message`, a trace, an argument value, a response or the agent's free-text
  `context`, which can hold personal data. Argument **names** only, filtered to plain identifiers.
- **Never in the way of a tool.** The event goes into the SDK's bounded in-memory queue and is sent in batches; an unavailable
  PostHog, a full queue or a bug of the measure is swallowed and never changes the result, nor the latency, of the tool.
- **Production only, by construction**, with the same idea as the frontend: the project token reaches the API only through the
  production plan (`TF_VAR_posthog_project_token` in `pipeline.yml` → `PostHog__ProjectToken`); without it the API registers a null
  sink and builds nothing. Previews, preprod, local development and tests have no token.
- **Seam.** `IProductEventSink` hides the PostHog client (tests with no network, and a later server-side use such as feature flags).
- **No `$mcp_tool_call` for an unknown tool** (PostHog would create a fake tool): `$mcp_unknown_tool` instead, with the name cut to 100
  characters.
