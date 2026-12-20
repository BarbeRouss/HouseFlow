# Claude Connectors Directory: submission kit

Ready-to-paste material to submit the HouseFlow connector at <https://claude.ai/directory/manage> (choose **MCP connector**). Issue #402, parent #397. Texts are in English, as the directory is.

Sources read on 2026-12-04: <https://claude.com/docs/connectors/building/submission> and <https://claude.com/docs/connectors/building/review-criteria>.

**Status of this kit.** The texts and the production measurements below are done. The verification checklist (section 9) is **not filled yet** and must be run by BarbeRouss: the kit is **not verified** until every row is ticked. Section 8 also lists a deployment point to settle before submitting.

## 1. Listing name

Limit: 100 characters. Measured: **9**.

```text
HouseFlow
```

## 2. One-liner

Limit: 200 characters. Measured: **117**.

```text
Ask Claude about your home maintenance: houses, devices, past interventions and upcoming tasks, and log what you did.
```

## 3. Description

Limit: 2,000 characters. Measured: **1351**. It describes the 10 tools of the server (6 read, 4 write) as in `src/HouseFlow.API/Mcp/HouseFlowTools.cs`, no more and no less.

```text
HouseFlow keeps the maintenance of your home on track: houses, devices (boiler, heat pump, roof…), the interventions carried out and the next due dates. This connector lets Claude work with your own HouseFlow data, in plain language.

Read (6 tools): list your houses with their maintenance status, open a house with its devices, list the devices of a house, open a device with its maintenance types and next due dates, get the history of the interventions carried out on a device with the total spent, and list the upcoming maintenance tasks across all your houses, overdue ones first.

Write (4 tools): record an intervention that was carried out (date, cost, provider, notes), correct an intervention already recorded, add a device to a house, and change a device (name, type, brand, model, installation day).

You stay in control. When you connect, HouseFlow shows a consent screen where you choose read-only access or read and write access. The connector never deletes anything, never reaches your account data (email address, password, settings) and never sees another user's data. You can revoke the access at any time in HouseFlow, under Settings, Connected apps.

You need a free HouseFlow account. Sign in when Claude opens HouseFlow, check the access requested and click Allow. HouseFlow is hosted in the European Union (Azure, West Europe).
```

Re-check the three limits (run from the repo root; prints the measured length of each block above):

```bash
python3 - <<'EOF'
import re
t = open("docs/connectors/claude-directory.md", encoding="utf-8").read()
for title, limit in (("1. Listing name", 100), ("2. One-liner", 200), ("3. Description", 2000)):
    block = re.search(r"## " + re.escape(title) + r".*?```text\n(.*?)\n```", t, re.S).group(1)
    print(f"{title}: {len(block)} / {limit}", "OK" if len(block) <= limit else "TOO LONG")
EOF
```

## 4. Categories and slug

- Categories (1 to 5 allowed): **Productivity**, **Lifestyle**. This is a proposal: the submission page does not publish the list of categories, so pick the closest ones in the portal (a home-management category if there is one).
- Slug (permanent once published): `houseflow`.

## 5. Use cases (portal step "Use cases")

- **Primary use cases.** (1) Ask Claude what maintenance is due soon and what a device has cost so far. (2) Tell Claude what was done (a boiler service, a filter change) and have it recorded as an intervention. (3) Add a device to a house or correct its details by talking to Claude.
- **What users need before they can connect.** A HouseFlow account (free) with at least one house; a Claude plan that supports connectors. Nothing else to install.
- **Reads and writes.** Both. Read tools need the `houses:read` scope, write tools the `houses:write` scope, and the user chooses the scopes on the HouseFlow consent screen. No tool deletes anything (every tool is annotated `destructiveHint: false`).

## 6. Data handling (portal step "Data handling")

| Question | Answer |
|---|---|
| Whose API does the connector call? | HouseFlow's own first-party API, served from the same domain family as the service (`api.houseflow.cloud`, `www.houseflow.cloud`). Nothing is proxied from a third party. |
| Personal health data? | No. |
| Sponsored content? | No. |
| Financial transactions? | No. Intervention costs are stored as plain numbers for the user's own history; nothing is paid, transferred or invoiced. |
| AI-generated images, video or audio? | No. |
| Conversation data? | None collected. Tools receive only their own arguments; the server never queries Claude's memory, chat history or files. |
| Authentication | OAuth 2.1 with authorization code and PKCE, dynamic client registration and Client ID Metadata Documents; scopes `houses:read` and `houses:write`; the user can revoke in HouseFlow, Settings, Connected apps. |
| Where is the data hosted? | Microsoft Azure, West Europe (the Netherlands). Controller: Rouss Consulting SRL. See the privacy policy. |
| Test credentials | None in the portal or in this repo. If a Verified review asks for test access, BarbeRouss sends a dedicated test account by email (sample data only). |

## 7. URLs, company, icon

HTTP status checked on 2026-12-04 with read-only requests (`curl`, no login). **Important for the web pages:** the production web app answers HTTP 200 on every path (a single-page app returns its shell and renders "This page doesn't exist" client-side), so a 200 alone proves nothing for them. For the web pages the rendered page was therefore also checked in a browser (heading and content), see the last column.

| Item | URL | HTTP | Rendered content (browser) |
|---|---|---|---|
| MCP server | `https://api.houseflow.cloud/mcp` | `GET` 405; unauthenticated `POST` 401 with `WWW-Authenticate: Bearer resource_metadata="https://api.houseflow.cloud/.well-known/oauth-protected-resource"` | Not applicable (that is the expected answer of an OAuth-protected MCP server; the 405 is a `GET` on a `POST` endpoint) |
| Documentation (public connector page, #401) | `https://www.houseflow.cloud/en/developers/claude` | 200 | **Not deployed yet:** renders "This page doesn't exist". See section 8. |
| Privacy policy | `https://www.houseflow.cloud/en/privacy` | 200 | "Privacy Policy" page, shows `privacy@houseflow.cloud` |
| Terms | `https://www.houseflow.cloud/en/terms` | 200 | "Terms of Service" page |
| Support contact | `privacy@houseflow.cloud` (published in the privacy policy and in the footer box of the public legal and connector pages; `GdprPolicy.PrivacyContactEmail`) | Not applicable (email address) | Not applicable |
| OAuth discovery | `https://api.houseflow.cloud/.well-known/oauth-protected-resource` and `/.well-known/oauth-authorization-server` | 200, 200 | JSON metadata |
| Icon | `https://www.houseflow.cloud/icon-512.png` | 200 | Image |

- **Company** (portal step "Company"): Rouss Consulting SRL, Belgian company, publisher of HouseFlow; website <https://www.houseflow.cloud>; primary contact for review updates: BarbeRouss (to fill in the portal, no address is written here).
- **Icon:** `src/HouseFlow.Web/wwwroot/icon-512.png`, a square PNG, 512 x 512 px (`file`: "PNG image data, 512 x 512, 8-bit/color RGBA"), 17,433 bytes. Reused as is: the submission page read on 2026-12-04 states no icon size or format, only that an icon is required, so no new file was added. If the portal asks for another size, `src/HouseFlow.Web/wwwroot/icon-192.png` (192 x 192) also exists.
- **Not requested here:** carousel screenshots (only for MCP Apps; HouseFlow is a plain tool connector) and allowed link URIs (the server does not use `ui/open-link`).

## 8. Production check of the server

### 8.1 Replicas and cold start

- Terraform: `api_min_replicas = local.is_permanent ? 1 : 0` (`infrastructure/terraform/environment/main.tf:103`), applied to the API Container App (`apps.tf:81`, `min_replicas = local.api_min_replicas`). Production is the permanent environment (`instances/prod.tfvars`: `expires_at = ""`), so **minimum replicas in production = 1**.
- Deployed value: **not read.** The agent VM has no Azure access (`az` is not installed, no credentials), so the Container App setting itself was not queried. The value above is the Terraform value only. To confirm: `az containerapp show -n <api app> -g rg-houseflow-prod --query properties.template.scale.minReplicas`.
- Because the minimum is 1, the app does not scale to zero: the "after idle" measurement is **not applicable and was not run** (nothing to wait for, and the agent does not sleep). The warm measurements below are therefore the representative ones.

### 8.2 OAuth endpoints, warm

Measured 2026-12-04 around 20:35 UTC from the agent VM (`houseflow-dev`), with `curl -w '%{time_total}'`: total time including DNS, TCP and TLS, new connection per request, 5 runs per endpoint. Directory limit: ten seconds. **All requests were far under it (worst 89 ms).**

| Request | HTTP statuses (5 runs) | Total time per run (ms) | Median | Worst |
|---|---|---|---|---|
| `GET /.well-known/oauth-protected-resource` | 200 | 48 / 86 / 48 / 51 / 63 | 51 ms | 86 ms |
| `GET /.well-known/oauth-authorization-server` | 200 | 89 / 47 / 76 / 48 / 48 | 48 ms | 89 ms |
| `POST /connect/token (invalid grant)` | 400 | 53 / 49 / 48 / 49 / 47 | 49 ms | 53 ms |
| `POST /connect/register (invalid body)` | 400 | 85 / 53 / 48 / 48 / 48 | 48 ms | 85 ms |

Notes:
- `POST /connect/register` was sent with the body `{}` only (answer: `invalid_client_metadata`, "client_name is required"): it fails validation before anything is stored, so **no OAuth client was created**. Runs were spaced by 16 s because this route is rate-limited to 5 requests per minute per client (`HttpEdge.cs`); all five answers were 400, none 429, so the timings are those of the handler, not of the limiter.
- `POST /connect/token` was sent with `grant_type=invalid_grant_type` (answer 400 `unsupported_grant_type`). Limit 30 per minute: not reached.
- No account, no credential and no valid registration was used or created on production.
- Not measured: the time of a full OAuth flow with a real client (needs a login), and the time of tool calls (need a token). Both belong to the checklist below.

### 8.3 Deployment point to settle before submitting

On 2026-12-04 (about 20:40 UTC) the production deployment of `main` (pipeline run 47413798414, commit `2160034`) was **waiting for approval** (jobs "Approbation prod" and "Approbation preprod"), and the earlier runs that carried #400 (tool titles and errors, 17:44 UTC) and #401 (public connector page, 18:25 UTC) were cancelled. The last successful `main` pipeline run (47381936452, commit `2605859`, 16:58 UTC) predates both. As a result production did **not yet** serve the connector page (see section 7, checked in a browser), and the tools deployed on `https://api.houseflow.cloud/mcp` are probably not yet the final 10 tools described here; this could not be checked, since listing the tools needs a token. **Before submitting:** approve the production deployment of `main` (BarbeRouss only), then re-check the connector page URL in a browser and run the checklist below against that deployment.

## 9. Verification checklist (to fill in by BarbeRouss)

Needs a Claude account that can add a custom connector and a **dedicated HouseFlow test account holding sample data only** (a house, two devices, a few interventions). Never put credentials in the portal or in this repo. The agent that prepared this kit could run none of these rows (no Claude account, no production login); **every box below is empty on purpose.**

Columns "MCP Inspector" (<https://modelcontextprotocol.io/docs/tools/inspector>, server `https://api.houseflow.cloud/mcp`) and "Custom connector": tick when the tool answered as expected. Names of arguments come from `HouseFlowTools.cs`. The tools that compute a status or check a date (`list_houses`, `get_house`, `list_devices`, `get_device`, `list_due_dates`, `log_intervention`, `update_intervention`) also take an optional `today` (`yyyy-MM-dd`, the user's local date); without it the server uses today's UTC date.

| Tool | Access | Sample request (Claude) and arguments | Expected result | MCP Inspector | Custom connector in Claude (prod) | Date and tester |
|---|---|---|---|---|---|---|
| `list_houses` | Read (`houses:read`) | “List my houses.” ``{}`` | The houses you can access, each with name, address and maintenance status; paging fields `total`, `offset`, `hasMore`. | [ ] | [ ] | |
| `get_house` | Read (`houses:read`) | “Give me the details of my main house.” ``{ "houseId": "<id from list_houses>" }`` | Address, status and the devices of that house with their maintenance status. | [ ] | [ ] | |
| `list_devices` | Read (`houses:read`) | “Which devices are in my main house?” ``{ "houseId": "<id>" }`` | The devices of the house with their maintenance status; paging fields. | [ ] | [ ] | |
| `get_device` | Read (`houses:read`) | “Show me the boiler: what maintenance does it need?” ``{ "deviceId": "<id from list_devices>" }`` | The device with its maintenance types (ids) and their next due dates. | [ ] | [ ] | |
| `list_interventions` | Read (`houses:read`) | “When was my boiler last serviced and how much did I spend on it?” ``{ "deviceId": "<id>" }`` | The interventions of the device (date, cost, provider, notes), newest first, with the total spent; paging fields. | [ ] | [ ] | |
| `list_due_dates` | Read (`houses:read`) | “Which maintenance tasks are coming up?” ``{}`` | Due dates across all houses, overdue ones first, with house and device; paging fields. | [ ] | [ ] | |
| `log_intervention` | Write (`houses:write`) | “Log that my boiler was serviced yesterday by Dupont Heating for €120.” ``{ "deviceId": "<id>", "maintenanceId": "<id from get_device>", "date": "yyyy-MM-dd", "cost": 120, "provider": "Dupont Heating" }`` | A new intervention is created and visible in the HouseFlow app; the next due date of that maintenance type moves forward. | [ ] | [ ] | |
| `update_intervention` | Write (`houses:write`) | “Correct that intervention: the cost was €135.” ``{ "deviceId": "<id>", "interventionId": "<id from list_interventions>", "cost": 135 }`` | The intervention is updated, other fields unchanged; visible in the HouseFlow app. | [ ] | [ ] | |
| `create_device` | Write (`houses:write`) | “Add a heat pump to my main house, installed on 15 March 2024.” ``{ "houseId": "<id>", "name": "Heat pump", "type": "Autre", "installDate": "2024-03-15" }`` | A new device in that house, visible in the HouseFlow app. | [ ] | [ ] | |
| `update_device` | Write (`houses:write`) | “Rename the heat pump to ‘Heat pump garage’.” ``{ "deviceId": "<id>", "name": "Heat pump garage" }`` | The device is renamed, other fields unchanged. | [ ] | [ ] | |

Cross-cutting rows:

| Check | Expected | MCP Inspector | Custom connector in Claude (prod) | Date and tester |
|---|---|---|---|---|
| Access refused without the right scope: connect with only `houses:read` (untick write on the consent screen), then ask Claude to log an intervention or add a device | The write tool is refused with a message asking to reconnect and grant write access; nothing is created in HouseFlow | [ ] | [ ] | |
| Read-only connection can still read | The 6 read tools answer | [ ] | [ ] | |
| Revoking the connector: HouseFlow, Settings, Connected apps, Revoke; then ask Claude for the list of houses | The call fails (invalid or revoked token); Claude asks to reconnect; reconnecting works | [ ] | [ ] | |
| Unauthenticated request | `POST https://api.houseflow.cloud/mcp` without token answers 401 with `WWW-Authenticate` pointing to the protected-resource metadata (read by the agent: yes, 2026-12-04) | [ ] | not applicable | |
| Connector page | `https://www.houseflow.cloud/en/developers/claude` renders the page with the 10 tools (after the deployment of section 8.3) | not applicable | [ ] | |

Final statement to write once everything is ticked: "All rows verified on <date> by <name> against production commit <sha>." Until then, this kit is **not verified**.
