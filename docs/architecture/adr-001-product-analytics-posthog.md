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
in production.** Frontend only: no API, no OpenAPI, no migration; no PostHog data ever transits through the backend.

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
