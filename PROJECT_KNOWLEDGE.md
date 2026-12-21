# HouseFlow - Project Knowledge Base

**Last Updated**: 2026-12-21 (#557 : essai Scalar pour la référence de l'API publique, PR en draft ; #569 : restes de code mort — membres de page objects E2E sans usage, `IHouseMemberService.ShouldHideCostsAsync` / `ProjectHousesWithRole`, `ApiException.IsTooManyRequests`, `AppRoutes.IsResourceId`, `FormatMonthYear`, tokens CSS `--color-chip` / `--shadow-panel`) — previously 2026-12-21 (#568 : providers `ovh` / `time` et `OVH_*` retirés de la racine Terraform `environment` et de ses jobs) — previously 2026-12-21 (#505 : alerte Discord quand la prod est en échec — sonde `/health` sans modèle en cron Hermes, `scripts/ops/`, `docs/operations/hangfire-alert.md`) — previously 2026-12-21 (#556 : liens d'ancrage de la documentation de l'API — chemin de la page au lieu de `href="#x"`) — previously 2026-12-21 (#554 : contrat OpenAPI 0.13.0 — `colorKey` nullable, le périmètre maison du front sur le client généré, `Api/Dtos.cs` supprimé — enums du contrat, `Guid`, `DateOnly`, `ContractValues`, `colorKey` nullable dans `CreateHouseRequest` / `UpdateHouseRequest`) — previously 2026-12-21 (#551 : les cinq contrôleurs du périmètre compte héritent des bases générées — `Auth`, `Users`, `Admin`, `ApiKeys`, `OAuth`, réponses mappées vers les types du contrat, `refreshToken` jamais dans un corps) — previously 2026-12-20 (#553 : client et DTO du front générés depuis `specs/openapi.yaml` pour le périmètre compte — `nswag-web-client.json`, `Api/Generated/ApiClient.g.cs`, `ApiService` réduit à la conversion des erreurs) — previously 2026-12-20 (#552 : les six contrôleurs du périmètre maison héritent des bases générées — `override` sans verbe ni route, réponses mappées vers les types du contrat, `today` lié en `DateOnly?`, contrainte `:guid` ciblée des invitations) — previously 2026-12-20 (#542 : correctif F6 de l'audit — politique de repli « utilisateur authentifié » avec `[AllowAnonymous]` explicites, filtre d'hôte `HttpEdge:AllowedHosts`, sondes `/alive` et `/health` exemptées) — previously 2026-12-20 (#540 : expiration optionnelle des clés API — `ApiKeys.ExpiresAt`, `expiresInDays` 30/90/365, contrat OpenAPI 0.12.0, migration `AddApiKeyExpiresAt`) — previously 2026-12-20 (#550 : outillage de génération — enums générés sérialisés selon le contrat, job CI `api-codegen-drift`, un contrôleur par base générée) — previously 2026-12-20 (#539 : limitation des échecs de connexion par compte — table `LoginThrottles`, 429 `login_throttled`, migration `AddLoginThrottles`) — previously 2026-12-20 (#537 : correctif F1 de l'audit — CSP du front en `Content-Security-Policy-Report-Only` et en-têtes de sécurité, appliqués par `HouseFlow.WebHost` depuis `staticwebapp.config.json`, jetons `{API_ORIGIN}` / `{IMPORTMAP_HASH}` résolus au déploiement par `write-runtime-config.sh`, scripts inline de `index.html` sortis dans `js/boot*.js`, E2E `csp.spec.ts`, E2E de la CI servi par WebHost) — previously 2026-12-20 (#538 : limite globale de corps de requête à 1 Mo, e-mail 255, mot de passe 72 caractères / 72 octets à l'inscription et 1024 à la vérification, contrat OpenAPI 0.11.0) — previously 2026-12-20 (#532 : `SECURITY.md` réécrit en anglais et annexe C du registre RGPD alignée sur l'audit du 2026-12-20 — documentation seule) — previously 2026-12-20 (#530 : matrice d'autorisation MCP — 14 outils × 11 acteurs (9 colonnes), garde-fou de complétude par réflexion + `tools/list`, tests seuls) — previously 2026-12-20 (#531 : rapport d'audit de sécurité `docs/security/audit-2026-12-20.md` (6 sections), garde-fous de démarrage `StartupGuards` — `DEMO_MODE` refusé en Production, `CORS__ORIGINS=*` refusé hors Development) — previously 2026-12-20 (#529 : matrice d'autorisation REST — 9 acteurs × 51 opérations, test de complétude routes ↔ table ↔ contrat, tests seuls) — previously 2026-12-20 (#524 : contrat OpenAPI 0.10.0 — `GET /houses/{id}/devices` et `GET /devices/{id}/maintenances` retirés (les vues détail portent les listes), champs `score` / `globalScore` retirés, sans migration) — previously 2026-12-20 (#525 : `GET /due-dates` retiré, une seule opération pour les échéances — `GET /dashboard`, outil MCP `list_due_dates` inchangé, contrat OpenAPI 0.9.0) — previously 2026-12-20 (#523 : retrait de `POST /auth/revoke`, `GET /users/me/consent` et `GET /users/settings` du contrat — doublons de `/auth/logout` et de `GET /users/me`, contrat OpenAPI 0.8.0, sans migration, aucun écran modifié) — previously 2026-12-20 (#517 : squelettes pour toute donnée issue de l'API — `Skeleton Size` (badge / jours / fraction / titre de section), `SkeletonCountCache` (nombre de lignes = dernier chargement), `aria-busy` + région polie sur `AsyncSection`, frontend seul) — previously 2026-12-20 (#514 : le Web n'affiche plus que les états, l'ordre et les jours reçus de l'API — tris, `NeedsFirstIntervention`, `HasPeriod`-pour-décider, `DueStatus.ForMaintenance`, comptage d'étiquette et calcul de jours supprimés, frontend seul) — previously 2026-12-20 (#513 : le backend décide des états `to_fill` / `no_period`, des compteurs, de `daysUntilDue` et de l'ordre des listes — contrat OpenAPI 0.7.0, ADR-004 amendé, sans migration) — previously 2026-12-20 (#510 : compteur `toFillCount` des résumés appareil/maison, « À renseigner » au lieu de « Sans période » / « Aucun entretien » sur P09 et P08 ; #508 : `dbtools/clear.sql` extrait du script `dbtools` — les séquences d'identité (`DataProtectionKeys_Id_seq`) ne sont plus supprimées seules, staging se restaure de nouveau ; test `DbToolsClearTests`) — previously 2026-12-19 (#504 : Hangfire utilise le `NpgsqlDataSource` partagé (jeton Entra renouvelé toutes les heures) et un health check `hangfire` sur `/alive` et `/health`) — previously 2026-12-19 (#503 : clés Data Protection ASP.NET en base — table `DataProtectionKeys`, migration `AddDataProtectionKeys`, ADR-005, purgée des dumps pseudonymisés) — previously 2026-12-19 (#498 : M4 — le champ d'ancrage « À date fixe » suit l'intervalle (1 mois = jour seul, « Autre » = 1 mois inclus) via `IntervalRules.AsksDayOnly`, `DuePreview.Invalid` affiche un 400 d'aperçu en erreur de champ, frontend seul) — previously 2026-12-19 (#425 : job CI `api-contract` (oasdiff) — une rupture du contrat public exige la montée de `info.version` ; en-tête `HouseFlow-Api-Version` sur `/api/v1`, contrat 0.6.2) — previously 2026-12-19 (#492 : plus de ligne « Prochaine échéance » dans M4 en « Après la dernière intervention » — `MaintenanceModal.ShowsFirstDue` limité à « À date fixe », frontend seul) — previously 2026-12-19 (#489 : « Ajouter une intervention » remplace « C'est fait » — le bouton de ligne ouvre M3, date du jour préremplie, plus de ⋯ sur P07, frontend seul) — previously 2026-12-19 (#488 : squelette à la place de la valeur de « Prochaine échéance » pendant l'aperçu — M4 et P06, `Skeleton Inline`, sans changement d'API) — previously 2026-12-18 (#481 : section « À renseigner (n) » sur P07 — `Dashboard.toFill`, `DueDate.nextDueDate` nullable, contrat OpenAPI 0.6.1 (ajout compatible), sans migration) — previously 2026-12-18 (#478 : plus de date devinée — entretien « À renseigner » sans intervention, `lastInterventionDate`, colonne `BaselineDueDate` supprimée, contrat OpenAPI 0.6.0) — previously 2026-12-18 (#468 : textes légaux — « intervention » pour ce qui a été réalisé, politique et Conditions en version 2026-12-18, ré-acceptation de tous les comptes) — previously 2026-12-18 (#479 : seul le backend calcule les échéances — `POST /maintenances/preview`, `InterventionCreated.maintenanceNextDueDate`, règles d'échéance supprimées du Web, ADR-004, contrat OpenAPI 0.5.0) — previously 2026-12-18 (#480 : dates sans fuseau — `DateOnly` partout, colonnes `date`, « aujourd'hui » = date du navigateur envoyée en `today`, `ParisClock` supprimé, contrat OpenAPI 0.4.0, migration `ConvertBusinessDatesToDate`) — previously 2026-12-18 (#477 : un seul intervalle `IntervalMonths` (entier nullable, 1–120, `null` = « Sans période ») à la place de `Periodicity` / `CustomMonths` / `CustomDays` — rupture assumée du contrat OpenAPI en 0.3.0, migration `ReplacePeriodicityWithIntervalMonths`, `IntervalRules` côté Web) — previously 2026-12-18 (#471 : formulaire d'entretien M4, variante B — une phrase à compléter, deux boutons, sans « Dernière intervention », sans changement d'API) — previously 2026-12-18 (#465 : langage commun jusqu'au code, à la base et à l'API — `Maintenance` / `Intervention` / `DueDate`, contrat OpenAPI en 0.2.0, migration `RenameMaintenanceVocabulary`) — previously 2026-12-18 (#462 : vocabulaire entretien / intervention / échéance sur tous les textes visibles) — previously 2026-12-18 (#461 : créer un appareil (M2) ne crée plus d'entretien — P10 propose l'entretien suggéré du catalogue, M4 prérempli) — previously 2026-12-18 (#463 : « À date fixe » — un sélecteur de date au lieu de jour / mois / année, sans changement d'API) — previously 2026-12-15 (#459 : « Dernière intervention » = « Je ne sais pas » ou « Date précise », nouveau `kind` `Date` de l'API) — previously 2026-12-14 (#424 : politique de versionnement de l'API — ADR-003, `x-internal: true` sur 21 opérations de `specs/openapi.yaml`) — previously 2026-12-12 (#450 : journaux de l'API exportés vers PostHog Logs en OTLP, prod seulement, filtrés — `LoggingSetup`, `SensitivePropertyScrubber`, ADR-002) — previously 2026-12-12 (#449 : PostHog conserve les paramètres `utm_*` — `cleanUrl` en liste blanche) — previously 2026-12-12 (#451 : mesure d'usage du serveur MCP — événements `$mcp_tool_call` anonymes vers PostHog EU, filtre `McpUsageAnalytics`, `IProductEventSink`, prod seulement) — previously 2026-12-11 (#440 : bascule de l'apex en HTTPS, `apex_redirect = true` en prod) — previously 2026-12-11 (#429 : sélecteur « Dernière intervention » en deux temps — `LastInterventionPicker`, `LastInterventionChoice.InMonth()` vide ; puis, dans la même PR, Fréquence sur une ligne et « À date fixe » pour 2 ans et Autre — `Maintenance.AnchorYear`, migration `AddMaintenanceAnchorYear`) — previously 2026-12-11 (#439 : mesure d'audience PostHog EU avec consentement — `AnalyticsService`, `CookieBanner`, `PostHogKey` dans la config runtime, production seulement, ADR-001) — previously 2026-12-11 (#428 : formulaire d'entretien — Fréquence en grille 2 colonnes puis Planification, `MaintenanceModal`) — previously 2026-12-11 (#434 : retrait du nettoyage `LEGACY(#411)` de l'ancienne pile `recette`) — previously 2026-12-11 (#430 : sélecteur de langue FR / EN sur P01–P03, `LocaleUrl`) — previously 2026-12-11 (#435 : jeu de données statique du compte démo — `DemoDataSeeder`, sans migration) — previously 2026-12-08 (#420 : entretien « Sans période » — `Periodicity.None`, sans migration) — previously 2026-12-05 (#416 : mémo d'un entretien — `Maintenance.Notes`, migration `AddMaintenanceNotes`) — previously 2026-12-05 (#381 : deux cookies `refreshToken` — le refresh les essaie tous) — previously 2026-12-05 (#413 : texte technique des workflows GitHub et de leurs scripts en anglais) — previously 2026-12-05 (#411 : renommage de l'environnement permanent du homelab en `staging`, `staging.houseflow.cloud`) — previously 2026-12-04 (#411 : staging permanent sur le homelab — `staging.yml`, `staging.houseflow.cloud`, déployée à chaque push sur `main`) — previously 2026-12-04 (#396 : serveur MCP public de documentation de l'API `/mcp-docs`, anonyme et en lecture seule, même source que la page `/developers/api`) — previously 2026-12-04 (#402 : kit de soumission à l'annuaire Claude `docs/connectors/claude-directory.md`, mesures prod des endpoints OAuth) — previously 2026-12-04 (#399 : page publique de documentation de l'API `/{locale}/developers/api`, générée au build depuis `specs/openapi.yaml` par `tools/HouseFlow.ApiDocs`) — previously 2026-12-04 (#350 : preprod Azure à la demande depuis `main` dans `pipeline.yml` — `preprod-approval` en parallèle de `prod-approval`) — previously 2026-12-04 (#401 : page publique `/{locale}/developers/claude` du connecteur Claude ; #400 : outils MCP — titres, erreurs « introuvable » par type, message de scope actionnable, validation des arguments avant le binding) — previously 2026-12-04 (#398 : contrat OpenAPI des clés API + test anti-dérive) — previously 2026-11-25 (#384 : bastion SSH arrêté par défaut, démarré à la demande par `bastion.yml`, arrêt automatique ≤ 1 h) — previously 2026-11-25 (#389 : `GET /oauth/clients?clientId=` — `client_id` URL en requête, plus en chemin) — previously 2026-11-25 (#386 : P11 « Applications connectées » — bloc « Connecter Claude » : URL du serveur MCP = `AppConfig.ApiBaseUrl` + `/mcp` (`McpServerUrl`, sans appel réseau ; garde-fou E2E contre `/.well-known/oauth-protected-resource`), « Copier » via `hf.tryCopyToClipboard` (renvoie `false` si refus), composant `ConnectClaudeBlock`) — previously 2026-11-23 (#378 : EF Core 11.0.0, Npgsql EF 11.0.0, OpenIddict.EntityFrameworkCore 7.9.0, composant client Aspire retiré, DbContext enregistré une seule fois) — previously 2026-11-19 (#377 : socle .NET 11 — `net11.0`, SDK/images 11.0, paquets ASP.NET Core / Extensions / Serilog en 11.0.0, EF Core et Npgsql restent en 10) — previously 2026-11-13 (#306 : outils MCP d'écriture `update_intervention`, `create_device`, `update_device`, politique de confidentialité en 2026-11-13 ; #361 : restes de previews Azure par PR retirés des commentaires et de la doc ; #217 : redirection de l'apex `houseflow.cloud` vers `www` en HTTPS — `ApexRedirectMiddleware`, hostname de la Container App de l'API, `apex_redirect` ; #157 : page Collaborateurs P14 en lecture seule ; #353 : retrait de la preview Azure par PR — `pr-preview.yml`, `reaper.yml`, `destroy-environment.sh`, `pr.tfvars` ; previews = homelab, prod = Azure, preprod à venir #350) ; 2026-11-12 (#333 : `OAuth__Issuer` / `OAuth__Resources__0` fixés par Terraform sur l'API de prod seulement ; #294 : entretien « À date fixe » — `Maintenance.ScheduleMode` / `AnchorDay` / `AnchorMonth`, migration `AddMaintenanceFixedDateSchedule` ; #352 : workflow `preview.yml` — build arm64 hébergé vers GHCR, déploiement sur le runner de la LXC, garde-fou des jobs auto-hébergés, reaper ; #351 : pile docker compose des previews de PR sur le homelab, `preview.sh`, `HttpEdge` configurable ; #274 : revue RGPD annuelle ouverte par `gdpr-annual-review.yml` ; #230 : ressources partagées nommées d'après leur souscription — `rg-houseflow-shared-{prod,ephemeral}`, `id-houseflow-cert-{prod,ephemeral}` ; #292 : fenêtre « à faire » = 10 % de la période (R1) ; `claude-issue.yml` workflow and `claude` label routine removed — decision of 2026-11-05) — previously 2026-10-09 (OAuth 2.1 authorization server embedded with OpenIddict for MCP clients, #304 — DCR, code + PKCE S256, rotating refresh tokens, RFC 8707 audience, `oauthSession` cookie, consent screen `/oauth/consent`, « Applications connectées », migration `AddOpenIddict`, kill-switch and pseudonymized dumps cover OAuth tokens) — previously 2026-09-30 (backend fixes from the PR #287 validation: trusted Container Apps ingress — real client IP, `Secure` cookie, HSTS, prod affected too; refresh rate-limit policy + 429 ProblemDetails; logout revokes the token family; `xmin` rotation concurrency; canonical lower-case emails + migrations `AddRefreshTokenConcurrencyToken`, `NormalizeEmailCase`; ProblemDetails `code` on every 4xx) — previously 2026-09-29 (final visual design `specs/ux` applied — single UX source of truth, `docs/design/spec-refonte-v2.html` removed; new light/dark tokens, self-hosted fonts, « Système » theme, app icon + favicon by global status, PWA manifest, `HouseCard` / `DeviceTile` / `Breadcrumb` / `AppIconService`, `HouseRow` / `HouseSelector` / `StatusDot` removed, P06 name + frequency per device, P11 single column, M1 colour picker; house colour `House.colorKey` — 6-key palette, rotation per owner, `nextColorKey`, migration `AddHouseColorKey`; banner data `deviceTypes`, `membersCount`, `InvitationInfo.houseDeviceTypes`) — previously 2026-09-28 (RW collaborator can invite a tenant again — `capabilities.canInviteTenants`, M5 restricted mode; legal texts FR/EN rewritten for the invitee email and the tenant's edit right, policy version 2026-09-28; register points 11-12 closed) — previously 2026-09-27 (refonte UX complète, frontend + API — P01–P15, M1–M7, C1–C8, onboarding `/setup/house` → `/setup/devices`, nouvelles layouts / composants partagés / `Rules/`, R1 Europe/Paris, R2 échéance jamais nulle, `GET /dashboard`, R5 + `capabilities`, ProblemDetails `code`, invitations avec e-mail / refus / renvoi, inscription sans maison automatique — voir *Frontend Architecture* et Recent Changes ; migration Tailwind CSS v3 → v4 : configuration CSS-first dans `Styles/app.input.css`, CLI `@tailwindcss/cli` ; `LastLoginAt` écrit aussi au rafraîchissement de session — un utilisateur en « Se souvenir de moi » n'est plus qualifié inactif ; relecture juridique des pages légales : identification BCE/TVA, base légale de la preuve d'acceptation, destinataires — politique en version 2026-09-26 ; modes opératoires RGPD : test de restauration de sauvegarde et exercice de simulation de violation ; méthode d'établissement de la date du DPA Microsoft — RGPD #132–#139 : droits des personnes, rétention, consentement, registre des traitements ; #253 : spike `claude --cloud` depuis GitHub Actions — pas faisable, le dialogue d'une session automatisée passera par la PR ; #252 : `queue: max` sur le groupe de concurrence `ovh-dns-zone` — file d'attente réelle au lieu d'annulation ; #238 : DNS d'un environnement en racines à part, `dns` et `custom-domains`, pour que le verrou `ovh-dns-zone` ne couvre que les écritures OVH ; #198 : stratégie de retry EF Core alignée entre production et local ; #199 : dump nocturne pseudonymisé de la prod, restauré à la création de chaque environnement de PR) — previously 2026-10-09 (MCP write tool `log_intervention`, scope `houses:write`, #306) — previously 2026-10-09 (MCP server `/mcp` — Streamable HTTP, OAuth-protected, 6 read-only tools, RFC 9728 metadata, #305) — previously 2026-10-09 (OAuth 2.1 authorization server embedded with OpenIddict for MCP clients, #304 — DCR, code + PKCE S256, rotating refresh tokens, RFC 8707 audience, `oauthSession` cookie, consent screen `/oauth/consent`, « Applications connectées », migration `AddOpenIddict`, kill-switch and pseudonymized dumps cover OAuth tokens) — previously 2026-09-30 (backend fixes from the PR #287 validation: trusted Container Apps ingress — real client IP, `Secure` cookie, HSTS, prod affected too; refresh rate-limit policy + 429 ProblemDetails; logout revokes the token family; `xmin` rotation concurrency; canonical lower-case emails + migrations `AddRefreshTokenConcurrencyToken`, `NormalizeEmailCase`; ProblemDetails `code` on every 4xx) — previously 2026-09-29 (final visual design `specs/ux` applied — single UX source of truth, `docs/design/spec-refonte-v2.html` removed; new light/dark tokens, self-hosted fonts, « Système » theme, app icon + favicon by global status, PWA manifest, `HouseCard` / `DeviceTile` / `Breadcrumb` / `AppIconService`, `HouseRow` / `HouseSelector` / `StatusDot` removed, P06 name + frequency per device, P11 single column, M1 colour picker; house colour `House.colorKey` — 6-key palette, rotation per owner, `nextColorKey`, migration `AddHouseColorKey`; banner data `deviceTypes`, `membersCount`, `InvitationInfo.houseDeviceTypes`) — previously 2026-09-28 (RW collaborator can invite a tenant again — `capabilities.canInviteTenants`, M5 restricted mode; legal texts FR/EN rewritten for the invitee email and the tenant's edit right, policy version 2026-09-28; register points 11-12 closed) — previously 2026-09-27 (refonte UX complète, frontend + API — P01–P15, M1–M7, C1–C8, onboarding `/setup/house` → `/setup/devices`, nouvelles layouts / composants partagés / `Rules/`, R1 Europe/Paris, R2 échéance jamais nulle, `GET /dashboard`, R5 + `capabilities`, ProblemDetails `code`, invitations avec e-mail / refus / renvoi, inscription sans maison automatique — voir *Frontend Architecture* et Recent Changes ; migration Tailwind CSS v3 → v4 : configuration CSS-first dans `Styles/app.input.css`, CLI `@tailwindcss/cli` ; `LastLoginAt` écrit aussi au rafraîchissement de session — un utilisateur en « Se souvenir de moi » n'est plus qualifié inactif ; relecture juridique des pages légales : identification BCE/TVA, base légale de la preuve d'acceptation, destinataires — politique en version 2026-09-26 ; modes opératoires RGPD : test de restauration de sauvegarde et exercice de simulation de violation ; méthode d'établissement de la date du DPA Microsoft — RGPD #132–#139 : droits des personnes, rétention, consentement, registre des traitements ; #253 : spike `claude --cloud` depuis GitHub Actions — pas faisable, le dialogue d'une session automatisée passera par la PR ; #252 : `queue: max` sur le groupe de concurrence `ovh-dns-zone` — file d'attente réelle au lieu d'annulation ; #238 : DNS d'un environnement en racines à part, `dns` et `custom-domains`, pour que le verrou `ovh-dns-zone` ne couvre que les écritures OVH ; #198 : stratégie de retry EF Core alignée entre production et local ; #199 : dump nocturne pseudonymisé de la prod, restauré à la création de chaque environnement de PR)

## Project Overview

**HouseFlow** is a home maintenance tracking application that helps users manage multiple properties, devices, and maintenance schedules. Built with a .NET 11 backend and a Blazor WebAssembly frontend (`src/HouseFlow.Web`).

## Technology Stack

### Backend
- **.NET 11** (`net11.0`)
- **ASP.NET Core Web API**
- **Entity Framework Core 11** with PostgreSQL (Npgsql EF provider 11.0.0, `OpenIddict.EntityFrameworkCore` 7.9.0; #378)
- **Aspire 13.6.5** (hosting + AppHost SDK) for orchestration; no Aspire client component in the API anymore (#378). Aspire 17 is a separate PR
- **NSwag** for OpenAPI/Swagger documentation and backend code generation from spec
- **JWT** for authentication
- **BCrypt.Net** for password hashing
- **Onion Architecture** (Clean Architecture)

### Frontend (`src/HouseFlow.Web`)
- **Blazor WebAssembly** (standalone, .NET 11, client-side rendering)
- **Blazor Blueprint** component library (`BlazorBlueprint.Components` / `.Icons.Lucide`) referenced + `AddBlazorBlueprintComponents()` — only the Lucide icons are used; the app's own UI is built with custom Razor components (`Components/`, see *Frontend Architecture*) on a **Tailwind CSS v4** design system whose tokens live in the `@theme inline` block of `Styles/app.input.css` (hex CSS variables light/dark from `specs/ux/README.md` — primary #6366f1, background #f7f5f1 — plus radii, shadows, content widths; self-hosted Bricolage Grotesque + Instrument Sans; see *Design System*). Tailwind is compiled by `dotnet build` (MSBuild target `BuildTailwindCss`) or `npm run build:css` → `wwwroot/css/app.css`.
- **API client** (#553, #554): every tag of `specs/openapi.yaml` (`Auth`, `Users`, `Admin`, `ApiKeys`, `OAuth`, then `Houses`, `Devices`, `Maintenances`, `Interventions`, `Members`, `Invitations`) is generated (`nswag-web-client.json` → `Api/Generated/ApiClient.g.cs`, namespace `HouseFlow.Web.Api.Generated`, one client per tag, imported everywhere by `Api/ContractUsings.cs`); `Api/Dtos.cs` no longer exists — no API DTO is written by hand. `Api/ApiService.cs` is the façade of the pages: every call delegates to a generated client (adding the user's `today` where the contract takes one), `ApiErrorMapper` turns a `GeneratedApiException` into the front's `ApiException` (`StatusCode` + ProblemDetails `Code` (`ApiErrorCodes`) + `RetryAfter`; the error types live in `Api/ApiErrors.cs`, `DataExportFile` in `Api/UiTypes.cs`). Enums of the contract are used as enums; `Api/ContractValues.cs` maps them to wire values (`Wire()`: CSS classes, `data-*`, translation keys) and bridges the contract's inline subsets (`MaintenanceWithStatusStatus`, `DueDateStatus`… → `MaintenanceStatus`). No project reference to the backend.
- **Auth**: **in-memory only** token store (`Auth/TokenStore`, registered **singleton** — a scoped store would give `IHttpClientFactory`'s handler a different instance; nothing is written to `localStorage`/`sessionStorage`), custom `AuthenticationStateProvider`, `AuthMessageHandler` (bearer + credentials-include + refresh-on-401). `App.razor` calls `POST /auth/refresh` at every boot (reload, new tab, browser restart) to turn the HttpOnly refresh cookie into an access token — see "Sessions" below.
- **i18n**: JSON message catalogs embedded from `Localization/Resources/{fr,en}.json` (copied from the old `src/messages`), resolved by `Localizer` (`{var}` + simple ICU plural); locale = first URL segment.
- **Served in dev/E2E** by `HouseFlow.WebHost` on :3000 (`scripts/dev-web.sh`, devcontainer), as under Aspire; CI E2E (`pr.yml`) serves it the same way since #537 (the WASM dev server sends no security headers).
- **Deployed (preprod/prod)** as the `houseflow-frontend` Docker image built from `src/HouseFlow.WebHost/Dockerfile` (repo-root context): the WASM app is published *standalone* (only that publish resolves the `index.html` fingerprint placeholders), then its `wwwroot` is overlaid on the published `HouseFlow.WebHost`, which serves it on :3000. The host exposes `/appsettings.json` from the `API_BASE_URL` / `DEMO_MODE` environment variables (`WebHost/Program.cs`), so the same image serves preprod and prod — Terraform sets `API_BASE_URL` on each frontend Container App. PR previews use Azure Static Web Apps instead (no image, see `pr-preview.yml`).
- **`HouseFlow.WebHost`** (`src/HouseFlow.WebHost/Dockerfile`, repo-root context) publishes the WASM app *standalone* (only that publish resolves the `index.html` fingerprint placeholders), overlays its `wwwroot` on the published host and serves it on :3000, exposing `/appsettings.json` from the `API_BASE_URL` / `DEMO_MODE` environment variables (`WebHost/Program.cs`). It is no longer deployed to Azure — every environment, production included, serves the frontend from an Azure Static Web App and the `houseflow-frontend` image is not built. The host remains the way the frontend runs under Aspire.
- **Playwright** E2E at repo-root `e2e/` (17 spec files incl. `gdpr-*.spec.ts`, count under *Testing*); run with `bash scripts/verify-e2e.sh` (always restarts the API + frontend; ports/DB overridable — see *Running the Application*).

### Infrastructure

Cible décrite dans `specs/infrastructure.md` (une racine Terraform, deux souscriptions) — détail
complet là-bas, résumé ici. **Qui héberge quoi** : les previews de PR tournent sur le **homelab**
(`preview.yml`, #348), ainsi que le **staging** permanent de `main` (`staging.yml`, #411) ; **Azure porte la production et la preprod** (#350 : la version de `main` en cours de livraison,
déployée par `pipeline.yml` à la demande, dans le même run que la prod). Il n'existe pas d'environnement Azure par PR (retiré par #353) :


- **Terraform** (`infrastructure/terraform/`) — une racine `environment/`, instanciée par
  un `name` et un jeu de variables versionné dans `instances/`, suivie pour chaque instance de
  `dns/` (enregistrements OVH, seule racine sous le verrou `ovh-dns-zone`) puis de
  `custom-domains/` (liaisons de domaine Azure) — trois states par instance, voir #238. Deux instances :
  `prod.tfvars` (permanente, sept réglages, dont l'allow-list `preserved_emails`) et `preprod.tfvars` (#350, à échéance :
  `bastion_enabled = false`, `demo_mode = true`, ni région ni SKU — défauts de `variables.tf`, comme la prod) ;
  `pr.tfvars` a été supprimé (#353). `shared/` ne garde que le Key Vault,
  `id-houseflow-cert-prod`, `id-houseflow-dumps-writer` et le conteneur `db-dumps` ; `modules/ovh-dns-zone/` pose les enregistrements (appelé par `dns/`). Les racines `env-*`,
  `deploy-*`, l'ancienne stack `dns` centrale et `modules/env` n'existent plus
- **Un environnement possède tout ce dont il dépend** — son resource group, son VNet, son serveur
  PostgreSQL, son CAE, son identité. La production est l'instance dont l'échéance est vide ; une
  instance à échéance (la preprod) porte un tag `ttl` (et `owner-run`, voir #350)
- **Le verrou du resource group et le réplica d'API maintenu se déduisent de `expires_at == ""`**
  (locals de `environment/main.tf`) au lieu d'être des variables. En faire des réglages rendait
  représentable l'environnement à la fois à échéance et verrouillé — un resource group promis à une
  destruction qu'il ne peut pas subir
- **PostgreSQL 16** — un Flexible Server par environnement (`psql-houseflow-<nom>`,
  `B_Standard_B1ms`, 32 Go, accès privé), authentification Entra exclusive. La base
  `houseflow_<nom>` est créée par Terraform, plus par un job SQL
- **Frontend** — Static Web App en SKU Free (`swa-<nom>`), partout y compris en production ;
  l'image `houseflow-frontend` n'est plus construite. Le `wwwroot` publié est téléversé avec le
  jeton de déploiement de la SWA
- **API** — Container App `ca-api-<nom>`, image `ghcr.io/barberouss/houseflow-api`, un réplica
  maintenu en production, scale-to-zero sur une instance à échéance (la preprod)
- **Deux souscriptions Azure** — production d'un côté, souscription « jetable » de l'autre (storage de
  states, identité de lecture des dumps ; héberge la preprod), même tenant. Chacune a son resource group partagé nommé d'après elle (`rg-houseflow-shared-prod` /
  `-ephemeral`), son storage de states, son `id-houseflow-cert-prod`/`-ephemeral` et son identité
  de dumps (`id-houseflow-dumps-writer` côté production, `id-houseflow-dumps-reader` côté jetable)
- **RBAC** — un seul rôle custom actif, `HouseFlow Deployer`, au scope souscription et sans droit
  d'attribution de rôle ; `HouseFlow Shared Tenant` a été supprimé. Détail :
  `infrastructure/rbac/README.md`
- **GitHub Actions** — 2 app registrations OIDC (`houseflow-github-prod`,
  `houseflow-github-preview`), une par environnement GitHub qui accède à Azure, sans secret Azure
  statique. Les environnements GitHub sont `prod`, `prod-approval` (gate humaine, aucune identité),
  `preview-homelab` (previews du homelab) et `preview` (souscription jetable : la preprod, #350, et le reaper)
- **Workflow d'infrastructure** : `pipeline.yml` (merge `main` → build, shared, certificat, plan prod,
  approbation, apply prod, DNS et domaines de prod) avec, depuis #350, les jobs `preprod-*` (preprod Azure de la
  version de `main` en cours de livraison, à la demande via l'approbation `preprod-approval`) ; `reaper.yml` + `scripts/ci/destroy-environment.sh`
  (destruction par tag `ttl`, souscription jetable seulement). `pr-preview.yml` et `instances/pr.tfvars` (un
  environnement Azure complet par PR) ont été supprimés par #353. Les previews de PR sont portées par
  `preview.yml` / `preview-reaper.yml` (homelab)
- ~~Claude Code routine fired by `claude-issue.yml`~~ — removed 2026-11-05 (see Recent Changes)
- **GHCR** for container images (PAT `read:packages` for Azure pull)
- **Bastion Container App** (SSH tunnel) for private DB access via DBeaver, en
  production uniquement — **arrêté par défaut, démarré à la demande, arrêt automatique ≤ 1 h**
  (#384 : état `Stopped` natif, workflow `bastion.yml` réservé à BarbeRouss, filet cron 30 min,
  job `bastion-stopped` dans `pipeline.yml`)
- **`dbtools`** (`dbtools/`, image `ghcr.io/barberouss/houseflow-dbtools`, un Container Apps Job
  par environnement) — **`dump`** en prod (cron 02:00 UTC) : copie de la base, `pseudonymize.sql`,
  `verify.sql`, publication de `db-dumps/latest.dump` seulement si aucune donnée personnelle ne
  reste ; **`restore`** sur une instance à échéance (la preprod, lancé par le job `preprod-infra` via
  `scripts/ci/run-dbtools-job.sh` ; les previews du homelab restaurent le dump via `preview.sh up`), puis l'API applique les
  migrations de la branche.
  Toute colonne texte ajoutée au modèle doit être classée dans `PseudonymizationTests` (et
  traitée dans `pseudonymize.sql` si elle est personnelle) — le test échoue sinon. Détail :
  `dbtools/README.md`

## Architecture

### Onion Architecture Layers

```
src/
├── HouseFlow.Core/              # Domain entities and interfaces
│   ├── Entities/                # House, Device, User, etc.
│   └── Enums/                   # HouseRole, InvitationStatus
├── HouseFlow.Application/       # Business logic, DTOs, and persistence port
│   ├── DTOs/                    # Data Transfer Objects
│   ├── Interfaces/              # Service interfaces + IApplicationDbContext (persistence port)
│   └── Services/                # AuthService, HouseService, DeviceService, etc. (real application services)
├── HouseFlow.Infrastructure/    # Technical adapters only — no business logic
│   ├── Data/                    # EF Core DbContext (implements IApplicationDbContext)
│   ├── Migrations/              # EF Core migrations
│   └── Jobs/                    # Hangfire recurring jobs
├── HouseFlow.API/              # REST API controllers (composition root)
│   └── Controllers/             # API endpoints
├── HouseFlow.AppHost/          # Aspire orchestration
├── HouseFlow.Web/              # Blazor WebAssembly frontend (.razor components)
└── HouseFlow.WebHost/          # ASP.NET Core host serving HouseFlow.Web static web assets
```

**Note (2026-08-19)**: Business logic previously lived in `Infrastructure/Services/` (an onion
violation — Infrastructure implementing Application's interfaces). It has been moved to
`Application/Services/`. Services now depend on `IApplicationDbContext`
(`Application/Interfaces/IApplicationDbContext.cs`) instead of the concrete EF Core
`HouseFlowDbContext`, so Application never references Npgsql or the Infrastructure project —
only the EF Core abstractions (`Microsoft.EntityFrameworkCore` + `.Relational`, needed for
`DbSet<T>` and transaction isolation levels). `HouseFlowDbContext` implements the interface.
`ApiKeyAuthenticationHandler` and `AuditContextMiddleware` in the API layer still use the
concrete `HouseFlowDbContext` directly — that's fine since API is the composition root.

### API-First Development Workflow

**CRITICAL**: This project follows an **API-First (Contract-First)** approach:

1. **Update OpenAPI Spec** (`specs/openapi.yaml`)
2. **Frontend client**: the Blazor WebAssembly app (`src/HouseFlow.Web`) has **no project reference** to the backend. Its client and DTOs (every tag) are generated by `generate-api.sh` (step 3) into `src/HouseFlow.Web/Api/Generated/ApiClient.g.cs`: a renamed field or enum value breaks the front build. Nothing is copied by hand any more (#554).
3. **Regenerate Backend Code** from spec:
   ```bash
   ./scripts/generate-api.sh
   ```
   This generates:
   - **DTOs** in `Application/Generated/Contracts.g.cs` (namespace `HouseFlow.Contracts`)
   - **Controller bases** in `API/Generated/Controllers.g.cs` (namespace `HouseFlow.API.Generated`)

   Type aliases in `ContractAliases.cs` map old DTO names to generated types:
   - `RegisterRequestDto` → `HouseFlow.Contracts.RegisterRequest`
   - `LoginRequestDto` → `HouseFlow.Contracts.LoginRequest`
   - `CreateHouseRequestDto` → `HouseFlow.Contracts.CreateHouseRequest`
   - `UpdateHouseRequestDto` → `HouseFlow.Contracts.UpdateHouseRequest`
   - `CreateDeviceRequestDto` → `HouseFlow.Contracts.CreateDeviceRequest`
   - `UpdateDeviceRequestDto` → `HouseFlow.Contracts.UpdateDeviceRequest`
   - `CreateInterventionRequestDto` → `HouseFlow.Contracts.CreateInterventionRequest`
   - `DeviceMaintenanceRequestDto` → `HouseFlow.Contracts.CreateMaintenanceRequest` (body embedded in `CreateDeviceRequest.maintenance`)

   DTOs not yet in the spec (Members, UserSettings, etc.) remain manual in `Application/DTOs/`.

4. **Update remaining Backend Code** if needed:
   - Manual DTOs in `Application/DTOs/` (for types not in spec)
   - Entities in `Core/Entities/`
   - Services in `Application/Services/`
5. **Run Tests** to verify everything works

**Source of Truth**: `specs/openapi.yaml`

#### Backend Code Generation (NSwag)

- **Tool**: NSwag v14.8.0 (dotnet local tool, `net11.0` runtime — `"runtime": "Net110"` in the two `nswag-*.json`)
- **Configs**: `nswag-dtos.json` (DTOs), `nswag-controllers.json` (controller bases), `nswag-web-client.json` (typed client + DTOs of the Blazor front, #553)
- **MSBuild integration**: targets `GenerateContracts` (Application), `GenerateControllers` (API) and `GenerateApiClient` (Web) regenerate when `specs/openapi.yaml` **or** their `nswag-*.json` changes during build (both are `Inputs`)
- **Script**: `./scripts/generate-api.sh` regenerates every file (loops over `nswag-*.json`, post-processing included); it is the entry point used by the CI
- **Enum post-processing** (#550): NSwag writes `[EnumMember(Value = @"up_to_date")]`, which System.Text.Json ignores (it would write `Up_to_date`). After each generation the output is rewritten to `[JsonStringEnumMemberName("up_to_date")]` (.NET 9+, honoured by `JsonStringEnumConverter<T>`): `PostProcessGeneratedEnums` task in `src/Directory.Build.targets` (shared by the three projects since #553), `sed -E` in the script. Both use the same regular expression and must produce identical bytes (`GeneratedEnumSerializationTests` covers the round-trip).
- **Generated files are committed** (`src/*/Generated/*.g.cs`): the API Docker image has no nswag tool and publishes with `-p:SkipNswagGeneration=true`. To keep them honest, the `api-codegen-drift` job of `pr.yml` runs `dotnet tool restore`, `scripts/generate-api.sh` and `git diff --exit-code -- 'src/**/Generated'`: a contract change without the regenerated files fails the PR (fix: run the script and commit).
- `ContractValidation.cs` is hand-written and lives in `src/HouseFlow.Application/Contracts/` (not in `Generated/`).
- **Controllers**: one concrete controller per generated base class, named like it without `Base` (`AuthController`, `HousesController`, `DevicesController`, `MaintenancesController` (+ `GetDashboard`, `CreateMaintenance`), `InterventionsController` (+ `CreateIntervention`, `GetDeviceInterventions`), `MembersController`, `InvitationsController`, `ApiKeysController`, `OAuthController`, `UsersController` (profile, export, consent, settings), `AdminController`), one file each, no inheritance yet. `OAuthConnectController` (`/connect/*`, RFC endpoints) is outside the contract. When a controller mixes actions with different authentication (`UsersController`: JWT-only RGPD actions + `PUT /users/settings` that accepts an API key), `[Authorize]` and the full route sit on each action, not on the class (class and action attributes add up).

## Key Features Implemented

### Authentication & Onboarding
- User registration with email/password
- JWT-based authentication (15-min access token in memory + rotating refresh token in an HttpOnly cookie)
- "Remember me" at login: 365-day sliding session; otherwise a browser-session cookie (24 h server-side)
- Refresh-token families per login, reuse detection (stolen cookie ⇒ that family is revoked), 10 sessions max per user
- Registration creates **no house** (since 2026-09-27): the first house is created by onboarding (P05 `/setup/house`, `POST /houses`); a user registering through an invitation link only gets the shared house (`AuthResponse.joinedHouseId`)

- Onboarding after registration: P05 `/setup/house` (first house) → P06 `/setup/devices` (catalogue of 6 device types; each checked one has an editable maintenance name (≤ 100), a frequency 3 mois / 6 mois / 1 an / 2 ans and « Dernière intervention »), both skippable
- Landing page P01 `/{locale}` with a non-interactive dashboard preview fed by `Features/Shared/DemoData.cs` (no API call)

### House Management
- Houses list P08 `/houses` (only entry point for creating a house, modal M1) and house page P09 `/houses/{id}` (breadcrumb, banner in the house colour, devices C4 rows, members M5, edit/delete via ⋯); houses shown as C4 cards (P07, P08)
- Optional address fields (address, zipCode, city)
- Banner colour `colorKey` (6-key palette, rotation per owner, editable by the owner in M1) — no house photo
- Invite members by **email + role** (Owner / CollaboratorRW / CollaboratorRO / Tenant); no email is sent — the owner copies the link; invitations can be re-sent (new token) or cancelled; the invitee accepts or declines on P04 `/invitations/{token}` (works signed out)
- Permissions R5 (single source `Application/Common/HousePermissions.cs`), exposed to the UI as `capabilities`

### Device Management
- Add / edit devices through modal M2 (catalogue `Features/Shared/DeviceCatalog.cs` + « Autre », optional brand/model/installation date; creating from the catalogue also creates its maintenance type in the same call)
- Device page P10 `/devices/{id}`: breadcrumb « Maisons › {maison} › {appareil} », maintenance types (C3 rows), history table + total

### Maintenance Tracking
- Maintenance interval (M4): one number of calendar months, `intervalMonths` 1–120 (1 mois, 3 mois, 6 mois, 1 an, 2 ans are only presets of the UI; « Autre » = any other n, « tous les n mois / ans »); `null` = « Sans période »
- Scheduling mode of a type: « Après la dernière fois » (default, last record + period) or « À date fixe » (calendar grid, #294 — see *Recent Changes (2026-11-12) — Entretien à date fixe*)
- « Ajouter une intervention » on each C3 row opens M3 (date prefilled with today, cost/provider/notes optional; editable, deletable except by tenants)
- Status R1 (overdue / à faire / à jour, evaluated at the caller's `today`, #480) and due dates R2 (never null) computed server side; dashboard P07 `/dashboard` lists every task to handle across houses (`GET /dashboard`)

## Database Schema

### Key Entities

**User**
- Id (Guid)
- Email (unique)
- FirstName
- LastName
- PasswordHash (BCrypt)
- Theme, Language
- ConsentGivenAt (DateTime?, RGPD — date d'acceptation des CGU / prise de connaissance de la politique)
- ConsentPolicyVersion (string?, version de la politique acceptée — cf. `GdprPolicy.CurrentPolicyVersion`)
- ProcessingRestrictedAt (DateTime?, RGPD Art. 18 — compte gelé : login/refresh refusés, données intactes; posé/levé manuellement)
- LastLoginAt (DateTime?, indexé — dernière connexion par mot de passe, base de la règle « comptes inactifs 3 ans »)
- IsAdmin (bool, default false — platform administrator, see "Administration")
- CreatedAt

**RefreshToken** (one row per issued token; rotation revokes the old row and links it via `ReplacedByToken`)
- Id, UserId, Token (unique), ExpiresAt, CreatedAt / CreatedByIp
- FamilyId (Guid, indexed) — the chain of tokens issued from one login (one per device/browser)
- RememberMe (bool) — 365-day sliding lifetime + persistent cookie, vs 24 h + session cookie
- RevokedAt / RevokedByIp / ReplacedByToken / ReasonRevoked (`Replaced by new token`, `Revoked by user`, `Reuse detected`)
- UpdatedAt

**RefreshToken** — `Token` stores the **SHA-256 hash** of the cookie value (never the clear value);
rotation with reuse detection (a replayed rotated token revokes the whole family).

**AuditLog** — automatic change trail (see `HouseFlowDbContext.SaveChangesAsync`); never records
`PasswordHash`, `Token`, `ReplacedByToken` or `KeyHash`; anonymised/purged by `DataRetentionJob`.

**House** (direct user ownership, no Organization layer)
- Id (Guid)
- Name (required)
- Address (optional)
- ZipCode (optional)
- City (optional)
- ColorKey (string, required, max 16 — banner colour, one of `Core/HouseColors.Palette`: indigo, orange, green, sky, yellow, pink)
- UserId → User (owner)
- CreatedAt
- UpdatedAt

**Device**
- Id (Guid)
- Name
- Type
- Brand (optional)
- Model (optional)
- InstallDate (optional)
- HouseId → House
- CreatedAt
- UpdatedAt

**Maintenance**
- Id (Guid)
- Name
- IntervalMonths (int?, 1–120 = `Maintenance.MaxIntervalMonths`; null = « Sans période »: no due date, no status)
- (plus de `BaselineDueDate` depuis #478 : sans enregistrement, pas d'échéance en « Après la dernière fois », la grille à partir d'aujourd'hui en « À date fixe »)
- DeviceId → Device

**Intervention**
- Id (Guid)
- Date
- Cost
- Provider
- Notes
- Status
- MaintenanceId → Maintenance

**HouseMember** (Phase 2)
- Id (Guid)
- Role (Owner, CollaboratorRW, CollaboratorRO, Tenant)
- CanLogInterventions (bool, default true)
- UserId → User
- HouseId → House
- Unique index on (UserId, HouseId)

**Invitation** (Phase 2)
- Id (Guid)
- Token (unique UUID string)
- Email (string?, 255 — invitee email, required at creation since 2026-09-27, personal data TR-03; null on legacy rows)
- Role (HouseRole)
- Status (Pending, Accepted, Expired, Revoked, Declined)
- ExpiresAt (7 days from creation, reset by « Renvoyer ») / DeclinedAt (DateTime?)
- HouseId → House
- CreatedByUserId → User
- AcceptedByUserId → User (nullable)

**OpenIddict — OAuth 2.1 authorization server (#304, migration `20261009134046_AddOpenIddict`)**
- `OpenIddictApplications` — clients registered through DCR (`ClientId` 32 hex chars, `DisplayName` = self-declared
  `client_name`, `RedirectUris`, `Permissions` incl. `scp:houses:read` / `scp:houses:write`, `Requirements` PKCE,
  `Properties` `client_id_issued_at` / `client_uri`; `ClientSecret` always null — public clients only)
- `OpenIddictAuthorizations` — the users' consents (`Subject` = User.Id, `ApplicationId`, `Scopes`, `Status` valid/revoked,
  `Type` permanent; at most one valid per user and client, widened by a new consent)
- `OpenIddictTokens` — authorization codes, access and refresh tokens (`Subject`, `Type`, `Status`, `ExpirationDate`,
  `AuthorizationId`; `Payload` / `ReferenceId` never copied into the audit trail)
- `OpenIddictScopes` — empty (scopes are registered in code, `OAuthScopes`)
- Audited by `HouseFlowDbContext` like the other entities; pseudonymized dumps (`dbtools`) delete the three tables;
  `--revoke-all-sessions` revokes every valid token. Purge / retention / RGPD register → #307.

## Design System

Source of truth: **`specs/ux/`** — `README.md` (hi-fi handoff: tokens, components, breakpoints, assets; wins on
conflict), then `ecrans-houseflow.html` (15 pages × 3 widths × 2 themes), `popups-houseflow.html` (section 4: M1–M7,
toast, mobile sheet) and `spec-refonte-v2.html` (behaviour: R1–R7, C1–C8). `docs/design/01-refonte-ux.md` is the
functional summary and lists the implementation arbitrations (§ 6). Everything lives in
`src/HouseFlow.Web/Styles/app.input.css`: hex CSS variables in `@layer base` (`:root` = light, `.dark` = dark) mapped to
Tailwind v4 in `@theme inline`. There is no `tailwind.config.js` and no `globals.css`.

**Colour tokens** (one name = one README token; `bg-*`, `text-*`, `border-*`, `fill-*`, `stroke-*`):
- surfaces/text: `background` #f7f5f1 / dark #121117, `card`, `foreground`, `muted-foreground`, `border` (cards, ring
  track, skeletons), `input` (field and secondary-button border), `divider` (between rows), `surface-soft` (table head,
  modal footer), `input-bg`, `segment` (segmented controls);
- brand: `primary` #6366f1 (both themes; text on it = `primary-foreground` #fff), `primary-text` (links, active tab,
  outline « Ajouter une intervention »), `primary-soft` (active tab, ADMIN badge), `primary-hover`, `brand-panel` (P02 panel);
- statuses R1 (text/dot = base, pill background = soft): `late`/`late-soft`, `due`/`due-soft`, `ok`/`ok-soft`,
  `on-due` (text on a `due` fill, nav badge);
- `destructive` (+ `-border`, `-hover`, `-foreground`) for delete buttons; `chip` (pastille on a house banner);
  helpers `accent` (hover/pressed surface), `ring` (= primary); `warning`, `warning-soft`, `warning-border` (C8 banner);
  `toast`, `toast-foreground`, `toast-muted`, `toast-action`, `toast-success` (C5, #18171f in both themes).
- Renamed from the v2 wireframe palette (gone): `primary-strong` → `primary-text`, `overdue*` / `destructive-strong` →
  `late`, `destructive-soft` → `late-soft`, `*-strong` → base colour, `bg-muted` → `bg-segment`, `popover` → `card`.
- **Tints** derived with `color-mix()` from one attribute: device tile `[data-type="heat|wood|air|water|safe|pac|other"]`
  (`.hf-device-tile`; mapping `Device.Type` → tint + Lucide icon in `Components/DeviceVisuals.cs`, legacy « Chaudière
  Fioul » → heat, other legacy types → other/`wrench`); house banner `.hf-house-banner[data-house-color=indigo|orange|
  green|sky|yellow|pink]` (attribute may sit on an ancestor; `.hf-chip` for pastilles on it, `.hf-house-swatch` = solid
  colour for the M1 picker).

**Scales**: radii `rounded-field` 10, `-tile` 12, `-card` 16, `-banner` 18, `-modal` 20; shadows `shadow-segment`,
`-modal`, `-sheet`, `-toast`, `-popover`, `-hero`, `-panel`, `-bar`, `-preview` (cards have **no** shadow, only a 1 px
`border`); widths `max-w-app` 1000, `max-w-reading` 720 (P11, P14/P15), `max-w-form` 520 (auth, setup),
`max-w-login` 400, `max-w-setup` 1160 (P06); breakpoints `sm` 640, `lg` 1024 (R7: three widths).

**Typography**: self-hosted fonts (`wwwroot/fonts/*.woff2`, SIL OFL, latin + latin-ext, `font-display: swap`, 3 preloads
in `index.html`) — **Bricolage Grotesque** 600/700 for headings (`font-display`, `h1`/`h2` automatically), **Instrument
Sans** 400–700 for text/UI (`font-sans`). Never loaded from Google Fonts (RGPD: no visitor IP sent to a third party).
Utilities: `hf-hero` (P01, 38/52/56), `hf-h1` (app pages, 30/38/44), `hf-h1-form` (auth/setup, 28/32/34), `hf-h2` (22),
`hf-section-label` (13/700 uppercase; + `text-late`/`text-due`), `hf-meta`; page gutter `hf-gutter` (20/32/40 px).

**`hf-*` building blocks** (plain CSS in `@layer components`, never used behind a variant or `@apply`):
- buttons `hf-btn` + `-primary|-outline|-danger|-ghost|-danger-ghost|-muted` (« Passer »)`|-link|-hero`; sizes
  `hf-btn-sm`, `hf-btn-block` (≈ 50 px full width), `hf-btn-icon` — all ≥ 44 px;
- fields `hf-label` (+ `<span class="hf-optional">· facultatif</span>`), `hf-input` (50 px, 16 px text, focus = 2 px
  `primary` border, `aria-invalid="true"` for errors, chevron on `select.hf-input`), `hf-input-compact` (44 px: P06, M5),
  `hf-help`, `hf-field-error`, `hf-checkbox`, `hf-segmented` / `hf-segment` (`role="radio"` + `aria-checked`), `hf-link`;
- surfaces `hf-card`, `hf-box` + `hf-row` (framed lists, 14 × 16 padding, `divider`), `hf-alert-error`;
- status pill `<span class="hf-pill" data-status="late|due|ok|none"><span class="hf-dot"></span>…</span>`;
- `hf-skeleton` (`border` fill, 1 → 0.5 opacity pulse over 1.2 s, off with `prefers-reduced-motion`), `hf-tabbar-space`
  (room for the mobile tab bar).

**App icon** (`specs/ux/assets` → `wwwroot/icons/icon-{ok,due,late,none}.svg` for the header logo ≥ 32 px,
`favicon-*.svg` for `<link rel="icon" id="hf-favicon">`; C2PA metadata stripped): house-calendar tile whose calendar
cell takes the global status colour. `ok` is also the fixed icon (public pages, PWA: `icon-192.png`, `icon-512.png`,
`manifest.webmanifest` with `background_color` #f7f5f1 / `theme_color` #6366f1). See `AppIconService` below.

**Rules** (enforced in review): tokens only in `Features/`, `Layout/`, `Components/` — no raw hex, no `blue-*`/`gray-*`/
`amber-*`…; no gradients, no translucent surfaces or `/50` hovers (solid `bg-accent`); text contrast ≥ 4.5:1 in both
themes; touch targets ≥ 44 px; inputs ≥ 16 px under 640 px (no iOS zoom).

**Tailwind v4 pitfalls** (see Recent Changes « Tailwind CSS v3 → v4 »): classes composed in C# are scanned
(`@source` covers `Components/`, `Features/`, `Localization/**/*.cs`); `text-xs`…`text-4xl` line-heights are pinned to
the v3 absolute values; `hidden` now sorts before `inline-flex` — on a component that already sets a display, hide with
`max-sm:hidden`, not `hidden sm:inline-flex`. Icons: `BlazorBlueprint.Icons.Lucide`.

## Internationalization (i18n)

**Languages**: French (fr, default) and English (en). Locale = first URL segment (`/fr/dashboard`, `/en/dashboard`);
`<html lang>` follows it (`index.html` at boot, then `Components/LocaleBoundary.razor` → `hf.setLang`). A known route
typed without locale (`/dashboard`, `/login`, `/houses/…`, `/invitations/…`…) is redirected to `/fr/…` with its query
string (`AppRoutes.LocalelessRedirect`, from `NotFoundPage`); an unknown single segment (`/foo`) is a 404 (P13).

**Catalogs** (embedded): `src/HouseFlow.Web/Localization/Resources/{fr,en}.json` — nested namespaces resolved as dotted keys
by `Localization/Localizer.cs` (`{var}` substitution, ICU `{count, plural, one {…} other {…}}`, `{count}` allowed inside a
plural branch). Components inherit `Components/AppComponentBase` and call `T("ns.key", new { … })`; the base class
re-renders on locale change and offers `FormatDate`, `RelativeDate`, `FormatMoney`.
```razor
@inherits AppComponentBase
<h1>@T("dashboard.allUpToDate")</h1>
```

**Conventions**
- Every new string goes in **both** `fr.json` and `en.json` (same key set); no hard-coded UI text, including
  placeholders (`auth.*Placeholder`) and toast/aria labels.
- English copy: sentence case (« First name »), « Sign in », and « house » everywhere (never « home »).
- **Frozen texts** — never reworded without the legal procedure (`CLAUDE.md` RGPD section): `legal.*`, `consent.*`,
  `invitations.privacyNotice*`, `footer.*`, the `Features/Legal/*Content*` components, and the FR values selected by the
  frozen `gdpr-*.spec.ts` E2E specs.
- Namespaces: `common`, `auth`, `landing`, `dashboard`, `houses`, `devices`, `devicePage`, `catalog`, `maintenance`,
  `lastIntervention`, `recordModal`, `typeModal`, `confirmDelete`, `members`, `invitations`, `setup`, `stepper`, `settings`,
  `account`, `apiKeys`, `admin`, `header`, `nav`, `status`, `dates`, `score`, `toast`, `async`, `confirm`, `avatars`,
  `errors`, `legal`, `consent`, `footer`.

## Dark Mode

Managed by `ThemeService` (`src/HouseFlow.Web/ThemeService.cs`), which applies the `dark`/`light` class on `<html>` (via
`hf.applyTheme` in `wwwroot/js/app.js`) and persists the choice in `localStorage` (`houseflow_theme`). Since the redesign the
theme (light / dark / system, `Components/ThemeToggle.razor`) and the language (`Components/LocaleSwitcher.razor`) are chosen
in **P11 `/settings#preferences`**, no longer in the header. Options « Clair / Sombre / Système », **system by
default**. An inline script in `index.html` applies the stored theme (and the `theme-color` meta, #121117 / #f7f5f1)
before Blazor boots — no flash. Every token has a dark variant (`.dark` block of `app.input.css`, full dark mode per
`specs/ux`); `color-scheme` follows the theme.

## Loading UX

- **`Components/AsyncSection.razor` (C6)** is the standard way to load a page section: `Load` (Func<Task<T>>), `Loading`
  (skeleton), `Empty`/`IsEmpty`, `ChildContent` (Context = value), `Error(ex, retry)`, `HandleNotFound` (404/403
  `ApiException` → inline `ErrorPage` P13). `ReloadAsync()` keeps the previous value while reloading and surfaces a failed
  reload as a non-intrusive error with « Réessayer ». Pattern after a mutation:
  `await _section.ReloadAsync(); await NavCounter.RefreshAsync();`
- Skeletons: `Skeleton` (Width/Height/Circle), `SkeletonRows` (Count, Boxed, ShowTrailing, ShowTile), `SkeletonHeader` (ShowRing, RingSize), `SkeletonHouseCards` (Count),
  `ProgressRing` renders a skeleton while its counts are null — never « Loading… » text.
- `BusyLabel` for buttons during a submit; modals catch `HttpRequestException` / `TaskCanceledException` and show an error
  banner or toast (never the Blazor error screen).
- **Retry indicator**: `Components/RetryIndicator.razor` (backed by `Api/RetryState.cs`) shows a "reconnecting" banner while
  a transient request is being retried.

## Frontend Architecture (UX redesign 2026-09-27, final visual design 2026-09-29)

Spec: **`specs/ux/`** (see *Design System* for the priority order: `README.md` > `ecrans-houseflow.html` >
`popups-houseflow.html` > `spec-refonte-v2.html`) + `docs/design/01-refonte-ux.md` (functional summary of P01–P15,
M1–M7, C1–C8, R1–R7 and the implementation arbitrations). Out of scope: email reminders (separate issue).

### Routes (all `/{locale}/…`)
| Page | Route | Component | Layout |
|---|---|---|---|
| P01 Présentation | `/`, `/{locale}` (signed in → P07) | `Features/Shared/Landing.razor` | `ErrorLayout` (public for a guest) |
| P02 Connexion | `/login?returnUrl=&reason=restricted` | `Features/Auth/Login.razor` | `AuthLayout` |
| P03 Inscription | `/register?returnUrl=&invitation=` | `Features/Auth/Register.razor` | `AuthLayout` |
| P04 Invitation | `/invitations/{token}[?accept=1]` (works signed out) | `Features/Invitations/AcceptInvitation.razor` | `MainLayout` |
| P05 Setup · maison | `/setup/house` *(new)* | `Features/Setup/SetupHouse.razor` | `SetupLayout` |
| P06 Setup · équipements | `/setup/devices` *(new)* | `Features/Setup/SetupDevices.razor` | `SetupLayout` |
| P07 Accueil | `/dashboard` | `Features/Dashboard/Dashboard.razor` | `DashboardLayout` |
| P08 Maisons | `/houses` | `Features/Houses/HousesPage.razor` | `DashboardLayout` |
| P14 Collaborateurs | `/collaborators` | `Features/Houses/CollaboratorsPage.razor` | `DashboardLayout` |
| P09 Maison | `/houses/{id}` | `Features/Houses/HouseDetailPage.razor` | `DashboardLayout` |
| P10 Appareil | `/devices/{id}` | `Features/Devices/DeviceDetailPage.razor` | `DashboardLayout` |
| P11 Compte | `/settings` (`#profil #preferences #donnees #api #suppression`) | `Features/Settings/Settings.razor` + `ProfileSection`, `DataSection`, `ApiKeysSection`, `DeleteAccountSection` | `DashboardLayout` |
| P12 Administration | `/admin` (non-admin → P13 403) | `Features/Admin/AdminPage.razor` | `DashboardLayout` |
| P13 Erreurs 404/403 | any unknown route; 404/403 API answers | `Features/Shared/NotFoundPage.razor`, `Components/ErrorPage.razor` | `ErrorLayout` |
| P14 Confidentialité | `/privacy` | `Features/Legal/PrivacyPolicy.razor` (via `LegalPage`) | `MainLayout` |
| P15 CGU | `/terms` | `Features/Legal/TermsOfService.razor` (via `LegalPage`) | `MainLayout` |

**Removed routes**: `/houses/new` (house creation = modal M1 on P08, or P05 during onboarding) and
`/houses/{id}/devices/new` (device creation = modal M2 on P09, or P06). `NewHouse.razor`, `NewDevice.razor`,
`AddMaintenanceDialog`, `LogMaintenanceDialog`, `MembersSection`, `StatCard`, `ScoreRing`, `HouseRow`,
`HouseSelector`, `StatusDot` are gone (`Breadcrumb` was rewritten for `specs/ux`).

**Flows** — register → P05 → P06 → P07 (each « Passer » skips); register/login from an invitation →
`AuthResponse.joinedHouseId` → P09; P04 « J'ai déjà un compte » → `/login?returnUrl=/{loc}/invitations/{t}?accept=1`
(auto-accept after login); P03 reads the invitation token from such a returnUrl (`AppRoutes.InvitationTokenOf`) and locks the
email. Logout → P01. Account deletion (M7) → P02 (history replaced). Restricted account on refresh → P02
`?reason=restricted`. R6: an app page without session → `/login?returnUrl=<page>`; a signed-in user on `/login` goes to
the (safe) returnUrl or P07; a signed-in user on `/register?invitation=…` goes to P04.

**Modals**: M1 `Features/Houses/HouseModal.razor`, M2 `Features/Devices/DeviceModal.razor`, M3
`Components/MaintenanceRecordModal.razor`, M4 `Components/MaintenanceModal.razor`, M5
`Features/Houses/MembersModal.razor`, M6 `Components/ConfirmDialog.razor`, M7 in `DeleteAccountSection.razor`.

### Layouts (`src/HouseFlow.Web/Layout/`)
- `MainLayout` — public layout (C7 footer + toasts, no header/banner): P01, P04, P14, P15; parent of `AuthLayout` and
  `SetupLayout`.
- `AuthLayout` — guest-only pages P02/P03 (a signed-in user is redirected).
- `SetupLayout` (`ProtectedLayoutBase`) — session required, no app chrome, stepper « Compte · Maison · Équipements »: P05/P06.
- `DashboardLayout` (`ProtectedLayoutBase`) → `AppShell` — P07–P12.
- `AppShell` — signed-in chrome: C1 `Header` (≥ 640 px), C8 `ConsentBanner` under it, content, C7 `Footer`, C2 `TabBar`
  (< 640 px), C5 `ToastHost`.
- `ErrorLayout` — P13 (and P01): `AppShell` when a session is active, public otherwise.
- `ProtectedLayoutBase.cs` — R6 redirect to `/login?returnUrl=` (history replaced), re-checked on auth-state change.

### Shared components (`src/HouseFlow.Web/Components/`)
- `AppComponentBase` — `T()`, locale, date/money helpers, re-render on locale change.
- `AsyncSection<TItem>` (C6) — loading / empty / error / 404-403 states of a section (see *Loading UX*).
- `Header` (C1: 64 px, logo + Accueil/Maisons + avatar menu; public variant 68 px with « Se connecter » / « Créer un
  compte »; logo only at 56 px under 640), `TabBar` (C2, 64 px), `NavBadge` (count of tasks to handle, `data-variant`
  late|due = global status, `Small`), `Footer` (C7, `Compact` = P02 variant), `ConsentBanner` (C8, frozen texts),
  `ToastHost` (C5, above modals, `ToastMessage.Detail`/`Success`), `Logo` (`Size`, `Status` — app icon by status +
  « HouseFlow »), `AppIconScope` (claims the app icon for a layout: fixed `Status`, or none = follow the global status),
  `LocaleBoundary` (`<html lang>`), `RetryIndicator`.
- `MaintenanceRow` (C3: type tile 44 on P07 / status dot on P10, due date, « Ajouter une intervention » (short label « Intervention » under 640 px, bare plus 44 × 44 under 360 px), no ⋯ on P07), `MaintenanceRowItem.cs` (its view model, incl. `DeviceType`),
  `MaintenanceActions` (hosts M3/M4/M6 + the deletion undo for a list of rows), `MaintenanceRecordModal` (M3),
  `MaintenanceModal` (M4), `LastInterventionPicker` + `LastInterventionDate.cs` (champ date facultatif de P06, #478 ; avant :
  « Je ne sais pas » / « Date précise », #459).
- `HouseCard` (C4 card, P07 « Mes maisons » + P08 grid `grid gap-4 sm:grid-cols-2 lg:grid-cols-3`: 104 px banner in
  the house colour, one `DeviceTile` chip per device up to `MaxChips` = 5 then « +n », « Partagée » badge when
  `UserRole ≠ Owner`, name/city/device count, status pill, fraction; listed in the API order (no sort); testids
  `house-card`, `house-card-link`, `house-card-subtitle`, `house-card-fraction`, `house-shared`), `SkeletonHouseCards`,
  `DeviceRow` (C4 device row on P09: tile 46, brand · model, pill, fraction, chevron), `DeviceTile` (`Type`, `Size`
  34–72, `IconOverride` — tint + Lucide icon from `DeviceVisuals.cs`), `Breadcrumb` (`Items` = `Breadcrumb.Crumb(Label,
  Href)`, `Current`; « ‹ Parent » under 640; testids `breadcrumb` / `breadcrumb-back`), `DashboardHeader` (P07 greeting,
  title, « dont r en retard », score card; the P01 preview has its own miniature `Features/Shared/LandingPreview`).
- `StatusBadge` (status pill by default, `Plain` text variant; `data-status` late|due|ok|none), `ProgressRing` (default
  64 px, P09 56, preview 104; up-to-date / total; hidden when total = 0).
- `Modal` (legacy mode or form mode with `Title`: primary/cancel, `Busy`, `Destructive`, `FooterStart`, `InitialFocus`;
  bottom sheet < 640 px; closes on backdrop only when mousedown and click are both on it), `ConfirmDialog` (M6, focus on
  « Annuler »), `MenuButton` / `MenuItem` / `OverflowMenu` (⋯ menus; long-press on mobile, ⋯ kept reachable by keyboard).
- `Avatar` (pastel colour per name, `Pending` = dashed border), `AvatarStack` (34 px), `Stepper` (3 bars; labels sr-only
  under 640, where the page shows « Étape n sur 3 » next to the logo), `BusyLabel`, `Skeleton`, `SkeletonRows`
  (`ShowTile`), `SkeletonHeader` (`RingSize`), `ErrorPage` (P13 body with the tilted-house illustration, `Code`
  404|403), `ThemeToggle` / `LocaleSwitcher` (segmented radio groups).

### Services (`src/HouseFlow.Web/Services/`, scoped)
- `ToastService` — single toast (6 s, held on hover/focus): `Show(text, params ToastAction[])`, `ShowError`,
  `Show(ToastMessage)`, `Dismiss()`; `ToastAction(Label, Func<Task>, TestId?)` for « Annuler » / « Réessayer ».
- `NavCounterService` — `ToProcess` / `Overdue` / `Total` (null until loaded) from `GET /dashboard`; `Status`
  (`AppStatus` None/Ok/Due/Late: overdue > 0 → Late, else to-process > 0 → Due, else total > 0 → Ok, else None);
  `EnsureLoadedAsync`, `RefreshAsync` (call after every mutation that changes a status), `Set(toProcess, overdue,
  total)`, `SetFrom(dashboard)`, `Reset`, `OnChange`.
- `AppIconService` — which app icon is shown (header logo + favicon via `hf.setAppIcon`): the most recent
  `AppIconScope` wins — the public layouts (`MainLayout`, `AuthLayout`, `ErrorLayout` signed out) fix `Ok`, onboarding
  (`SetupLayout`) fixes `None`, the signed-in app (`AppShell`) follows `NavCounterService.Status`. `index.html` sets the boot favicon with the same rule.
- `SessionService` — the single logout path (header/P11 menu → P01, account deletion → P02, restricted refresh → P02
  `?reason=restricted`): revokes the session, clears tokens/counters/toasts, arms `RedirectGuard`.
- Routing helpers in `Auth/AppRoutes.cs`: `CurrentLocale`, `LoginUrl`, `SafeReturnUrl` (same-origin relative paths only),
  `AfterLogin`, `RestrictedLoginUrl`, `InvitationTokenOf`, `LocalelessRedirect`, `SectionOf` (active nav item).
- JS interop (`wwwroot/js/app.js`): `hf.modal` (focus trap / scroll lock), `hf.menu`, `hf.sections` (P11 anchors),
  `hf.legal`, `hf.setLang`, `hf.applyTheme`, `hf.setAppIcon`, `hf.downloadFile`.

### Rules (`src/HouseFlow.Web/Rules/`, plain C#, unit-tested in `tests/HouseFlow.UnitTests/Web/`)
The backend alone computes statuses (R1) and due dates (R2) (#479, ADR-004): nothing in `Rules/` calculates one; it only formats and reads.
- `ClientDate` — the user's own calendar day (`Today` = browser local date, `Format`, `WithToday(url)` adds `?today=yyyy-MM-dd`, `TodayOverride` for tests). #480: replaced `ParisClock`; no time-zone conversion anywhere.
- `StatusRules` (in `DueStatus.cs`) — `FromApi(status)` (`overdue` / `pending` / `up_to_date` / `none`), `ForMaintenance(intervalMonths, apiStatus)` (null without period, never derived from a date), `LabelKey`.
  #479: `Compute`, `WindowDays`, `DueSoonWindowRatio` and `MostUrgent` deleted.
- `DateFormatter` (in `DueStatus.cs`) — `Absolute`, `MonthYear`, `Relative` (R4: « en retard de N j » for any overdue item,
  relative up to 60 days in the future, « mars 2027 » beyond), `ParseDate`; `MoneyFormatter.Euros`.
- `IntervalRules` (#477, replaces `PeriodicityRules`) — presentation and input only, on a plain `int? intervalMonths`: `IsPreset` (1/3/6/12/24; any other = « Autre »), `ToAnchor(date)` (day, month, year — the year is always sent, the backend drops it when the grid does not need it) / `ToDate(day, month, year?, today)` (date picker ↔ anchor, #463), `MinAnchorDate` / `MaxAnchorDate`, `Words(months)` (i18n label « Tous les n mois / ans »), `FixedDateLabel` / `OrdinalDay`
  (« Le 1er de chaque mois », « Chaque année le 1er octobre »). #479: `NextDue`, `FirstOccurrenceOnOrAfter`, the grid and `UsesAnchorYear` deleted; `InitialDueRules` deleted.
- `Components/DuePreview` (#479) — the live « Prochaine échéance » of M4 and P06: `Update(items)` (called at every render, no-op while unchanged) → debounce 300 ms → `ApiService.PreviewMaintenancesAsync` (`POST /maintenances/preview`), cancels the call in flight, ignores a late answer, keeps the previous value while `Loading`, no value on error / offline. `First` (M4), `Find(item)` (P06).
- `Features/Shared/DeviceCatalog.cs` — the catalogue device types with their suggested maintenance type and interval in months (P06 creates it; P10 suggests it, #461);
  `Components/DeviceVisuals.cs` — `Device.Type` → tint key + Lucide icon.

## Running the Application

### Prerequisites
- .NET 11 SDK
- Node.js 20+
- PostgreSQL 16 (optional, Aspire can start it)

### Development Mode

**Via Aspire (Recommended)**:
```bash
dotnet run --project src/HouseFlow.AppHost
```
This starts:
- PostgreSQL (port 5432)
- HouseFlow.API (port 5203)
- HouseFlow.WebHost (Blazor WebAssembly frontend, port 3000)
- Aspire Dashboard (port 15000)

**Default Admin User** (Development only):
- Email: `admin@admin.com`
- Password: `admin`
- Auto-created on first API startup in Development environment
- Note: this seeded account is *not* a platform administrator (`IsAdmin`); see "Administration" below.

**Sessions (issue #164)** — `AuthService` / `AuthController`, constants on `AuthService`:
- Login with `rememberMe: true` → refresh token and cookie valid **365 days**, renewed on every refresh
  (sliding). Without it → **24 h** server-side and a **session cookie** (no `Expires`), gone when the browser closes.
  Registration always opens a plain (non-remembered) session.
- Each login opens a **family** (`FamilyId`); `/auth/refresh` rotates the token inside the family.
- **Reuse detection**: presenting an already-rotated token means two parties hold it. Within a **30 s grace
  period** (two tabs booting with the same cookie, or a refresh response lost to a reload) the caller gets the
  parent's single **grace sibling** — a new token of the same family, derived deterministically from the parent
  (HMAC-SHA512 under a key derived from `Jwt:Key`), so every replay within the window gets the same one while it is
  unused (the database only keeps hashes: the current token itself cannot be re-issued). The sibling starts with the
  replacement's expiry, but like any token its next rotation gets a full sliding lifetime. Beyond the window, or once
  the sibling has been used, the whole family is revoked (`ReasonRevoked = "Reuse detected"`) and the caller gets
  401 — other devices are untouched.
- **Concurrent rotation** (2026-09-30): `RefreshToken` has an optimistic concurrency token on PostgreSQL's `xmin`
  (shadow property, no column; migration `AddRefreshTokenConcurrencyToken`). Two requests presenting the same active
  token at the same instant cannot both rotate it: the loser gets `DbUpdateConcurrencyException`, re-reads the token
  and goes through the grace path. In the grace path only a lost race (Postgres `23505` on the token index, or the
  `xmin` conflict) is caught — any other database error surfaces as 5xx instead of logging the user out. Covered on
  real Postgres by `SessionHardeningTests`.
- **Logout / revoke end the session** (2026-09-30): `/auth/logout` revokes every active token of the
  cookie's **family** (set-based `ExecuteUpdate`, no per-token audit entry, like `--revoke-all-sessions`) — including
  a grace sibling and a replacement whose response was lost, even when the cookie itself was already rotated.
- **10 sessions max** per user: a new login evicts the least recently used family (an active token's
  `CreatedAt` is its last rotation). Revoked/expired tokens are pruned after 7 days (kept for detection).
- Frontend keeps the access token **in memory only**; the session survives reloads/new tabs/browser restarts
  through the cookie exchanged at boot. The boot refresh only runs when a **session hint** (`localStorage`
  `houseflow_session` = "1", set on login/register/refresh, removed on logout or when the server rejects the cookie)
  is present: a logged-out visitor gets the login page without any API round-trip (the API of an ephemeral
  environment scales to zero and cold-starts in ~30 s). While restoring, `App.razor` shows the same splash as
  `index.html` (never a blank page) and gives up after 45 s (hint kept, app starts logged out).
- Cookie attributes: `HttpOnly`, `Path=/api/v1/auth`, `Secure` always outside Development (and behind HTTPS or with
  `SameSite=None` in Development), `SameSite` from `Auth:CookieSameSite` (**Lax** by default:
  CSRF protection on `/auth/refresh` and `/auth/logout`). `None` (forces `Secure`) is set only where the frontend and the API
  are on different sites: the local/CI E2E API (`scripts/dev-api.sh`, `pr.yml`), whose suite drives the frontend from
  `http://127.0.0.1:3000` against `http://localhost:5203` to reproduce that cross-site case (`session-persistence.spec.ts`).
  Prod and the PR previews (`<n>.pr.houseflow.cloud` / `api-<n>.pr.houseflow.cloud`, homelab) are same-site and keep Lax.
- **Rate limits** (Production/Staging only, `HttpEdge`, per client IP — IPv6 per /64): login + register 5/min
  (`RateLimitPolicies.Credentials`), refresh + logout + revoke 60/min (`RateLimitPolicies.Session` — every page load
  refreshes, the 5/min limit logged users out on the 5th reload), 200/min overall. A 429 is ProblemDetails
  `rate_limited` with `Retry-After` (exposed to CORS) and CORS headers (`UseCors` runs before `UseRateLimiter`).
  Client contract: only a 401 on refresh ends the session; 429 / 5xx / network errors are transient.
- **Emails are canonical** (2026-09-30, `EmailNormalizer`: trimmed, lower-case) on register, login, profile update and
  invitations; comparisons are exact on the unique index. Migration `NormalizeEmailCase` lower-cased existing
  `Users.Email` / `Invitations.Email` and **fails on purpose** if two accounts differ only by case (settle them by hand;
  the error gives a count, never an address).
- Registration with `?invitationToken=` validates and accepts the invitation in the same Serializable transaction
  (execution strategy) as `POST /invitations/{token}/accept`: an invitation cannot be consumed twice.
- Not yet: revoking every session on password change (there is no password-change endpoint yet).

**Administration (platform admins)**:
- Users flagged `IsAdmin` get the `Admin` role claim in their JWT and can open `/{locale}/admin`
  (`Features/Admin/AdminPage.razor`) — global stats + user list with search/pagination + grant/revoke admin.
- Backend: `AdminController` (`/api/v1/admin/*`, `[Authorize(Roles = "Admin")]`) → `IAdminService`/`AdminService`.
  API keys never carry the role, so they can't reach admin endpoints. Role changes take effect at the target
  user's next login / JWT refresh (15 min max).
- First admin(s) come from configuration `Admin:BootstrapEmails` (`src/HouseFlow.API/appsettings.json`, currently
  `julienrousselle@outlook.be`; overridable with `Admin__BootstrapEmails__N` env vars). When `DEMO_MODE=true`
  (PR previews, local dev — never production) the seeded demo account `demo@demo.com` is an admin too. `AdminBootstrap`
  (`Application/Common`) reads it: existing accounts are promoted at API startup (`PromoteBootstrapAdminsAsync`),
  new ones at registration. `scripts/dev-api.sh` and the CI E2E job add `e2e-admin@houseflow.test` (index 1) for
  the Playwright admin suite.

**Manual Mode**:
```bash
# Terminal 1: Backend
cd src/HouseFlow.API
dotnet run

# Terminal 2: Frontend (Blazor WebAssembly dev server on :3000)
bash scripts/dev-web.sh
# (Tailwind CSS is compiled by `dotnet build src/HouseFlow.Web`; `npm run watch:css` for a live watch)
```

### Testing

**Backend Tests**:
```bash
dotnet test
```

**Frontend E2E Tests** (Playwright, suites at repo-root `e2e/`):
```bash
bash scripts/verify-e2e.sh   # (re)starts the API + Blazor frontend, then runs all scenarios
# Several worktrees side by side on one machine (no devcontainer): one port set + one DB each
POSTGRES_HOST=localhost API_PORT=5301 WEB_PORT=3301 DB_NAME=houseflow_a bash scripts/verify-e2e.sh
```
`verify-e2e.sh` exports `FRONTEND_URL` / `API_URL` to Playwright and passes `CORS__ORIGINS` for the
chosen `WEB_PORT`. It always restarts both servers: a dev server started before a `dotnet build`
serves a stale `_framework` manifest (404 on `dotnet.<hash>.js`) and the WASM app never boots.

**E2E fixtures & page objects** (`e2e/`):
- `fixtures/auth.ts` — `test` fixture with `authenticatedPage` (registers through P03, creates « Ma maison » on P05, skips
  P06 and lands on the empty P09 house page), `registerViaApi` (isolated `request` context; creates no house), `createHouseViaApi`, `createInvitationViaApi`, `generateTestEmail`,
  `refreshCookieFrom`, `addRefreshCookie`, `SESSION_HINT_KEY`.
- `fixtures/maintenance-seed.ts` — API seeding for maintenance scenarios: `registerUser`, `createHouse`, `createDevice`,
  `createType` (with `lastIntervention`, e.g. `monthsAgo(n)`), `logRecord`, `isoDaysAgo`, `openAs(page, session, path)`.
- `fixtures/db.ts` — direct SQL through `psql` for states no endpoint produces (`restrictAccount(userId)`, RGPD Art. 18);
  `E2E_DB_HOST` / `E2E_DB_NAME` overrides.
- Page objects: `pages/login-page.ts`, `register-page.ts`, `setup-page.ts` (P05/P06), `house-page.ts` (P09 + M2
  `addDevice` with catalogue id and « Dernière intervention »), `settings-page.ts`. Selectors use `data-testid` / roles, never
  Tailwind classes. The frozen `gdpr-*.spec.ts` must keep passing **without being edited** (only the post-registration URL
  expectation of `gdpr-consent-legal.spec.ts` was changed to `/fr/setup/house`).
- Specs added by the redesign: `landing.spec.ts` (P01), `dashboard.spec.ts` (P07), `restricted-account.spec.ts`.

**Devcontainer gotchas** (worktree container, see `.devcontainer/README.md`):
- Heavy commands (build, test, E2E, dev-server restart) from several agents/shells in the same container must be
  serialised: `flock -o /tmp/hf-heavy.lock <cmd>` — `-o` so that MSBuild/VBCSCompiler node servers do not inherit the lock
  fd (without it the lock is held until those servers exit). A stuck build: `dotnet build-server shutdown`.
- Playwright's Chromium is not in the image: `cd e2e && npx playwright install chromium` once per container.
- After `docker compose` restarts, root-owned `obj/**/*.Up2Date|*.cache` files can break MSBuild (MSB3374) — delete them.
  `dotnet tool restore` is needed again for NSwag in a fresh container.
- Never build the same projects from the Windows host and the container (`obj/project.assets.json` flips paths).
- Host-browser access works out of the box, at the same time as in-container E2E (2026-09-29):
  `feature-env.sh up|url` writes the published ports to `/tmp/hf-host-ports.env` in the container;
  `dev-web.sh` serves the frontend through `HouseFlow.WebHost`, whose `/appsettings.json` returns the host API port to
  requests that came through the published web port (`HOST_WEB_PORT`/`HOST_API_PORT`) and `:5203` to the others;
  `dev-api.sh` adds the host web origin to CORS. Open the « Frontend » URL of `feature-env.sh url <name>`.
  WebHost only serves fingerprinted `_framework` names (import map) — probe the `<script src>` targets, not `dotnet.js`.
  `feature-env.sh exec` now runs in `/workspace`, adds `-T` without a terminal and disables Git Bash path mangling.

**Current Test Status** (verified 2026-09-27, devcontainer):
- Backend: 464 tests passing (194 unit + 270 integration)
- E2E: 107 Playwright scenarios passing (chromium, 17 spec files, CI profile 2 workers: ~6 min)
- `dotnet build src/HouseFlow.Web`: 0 warnings, 0 errors

## RGPD / Data Protection (2026-09-11)

Compliance dossier: `docs/gdpr/` (register Art. 30, LIA, retention policy, subprocessors, rights-requests
log) + `docs/security/breach-notification-procedure.md` / `breach-register.md`. Issues GitHub #132 à #139 (une par obligation), fermées par la PR #163.
Legal reference used for the implementation: primary sources (GDPR text, CNIL, EDPB, APD).

**Legal basis** — account/houses/devices/maintenance = contract (Art. 6(1)(b)); security/audit/refresh
tokens/invitations = legitimate interest (Art. 6(1)(f), LIA documented). The registration checkbox is an
acceptance of the **Terms of Service** (contract) plus a *notice* of the Privacy Policy (Art. 13) — it is NOT
an Art. 7 consent (EDPB Guidelines 05/2020: no bundling, no fictitious consent). Technical names keep the
issues' wording (`consentAccepted`, `ConsentGivenAt`, `ConsentPolicyVersion`). No third-party trackers:
the three cookies (`refreshToken` HttpOnly `Path=/api/v1/auth`, `houseflow_session`, `houseflow_theme`) are strictly necessary → no cookie
banner (art. 82 LIL), documented in the policy.

**Endpoints** (`specs/openapi.yaml`, section *USER ACCOUNT & RGPD*, all `[Authorize]`):
| Endpoint | Article | Notes |
|---|---|---|
| `GET /api/v1/users/me` | 15 | profile + `consentRequired` |
| `PUT /api/v1/users/me` | 16 | rectification (firstName/lastName/email, 409 if email taken) |
| `DELETE /api/v1/users/me` | 17 | body `{password}`; immediate hard delete; owned houses transferred to the oldest collaborator (RW then RO) else deleted with content; memberships removed; refresh tokens + API keys deleted (cookie cleared); audit logs anonymised (`UserId` null, `Username` = `deleted-user`, IP/UA/values null) + `AccountDeleted` trace (account UUID replaced by `deleted`); 204 |
| `GET /api/v1/users/me/export?format=json\|csv` | 15 + 20 | JSON document or ZIP of CSVs + README; includes an `information` section (Art. 15(1)(a)-(h)); never secrets nor third-party identities; 1 export/hour (`429` + `Retry-After`), audit `DataExport` |
| `POST /api/v1/users/me/consent` | 7 / 5(2) | (re)acceptance of the current policy version; the status is read from `GET /users/me` (`consentRequired`, `consentGivenAt`, `consentPolicyVersion`) |
| `POST /api/v1/auth/register` | 6(1)(b), 13 | `consentAccepted` must be `true` (400 otherwise); `ConsentGivenAt` + version stored, IP in the audit trail |

**Retention** (`DataRetentionJob`, Hangfire daily 03:00 UTC, `DataRetention` section of `appsettings.json`,
batched `ExecuteUpdate/Delete`, idempotent, one log line per rule): IP truncation after 30 days
(`IpAddressAnonymizer`: IPv4 last octet / IPv6 last 80 bits) on audit logs, refresh tokens, API keys;
revoked/expired refresh tokens and revoked API keys purged after 30 days; audit logs anonymised after 1 year,
deleted after 3 years; soft-deleted entities after 30 days; expired invitations after 30 days (former
`CleanupExpiredInvitationsJob`, merged). Inactive accounts (3 years): manual procedure documented.

**Security (Art. 32)** — password policy 8 chars + lower/upper/digit/special (4 of 4; the CNIL 2022 recommendation allows 8 when an attempt-limiting mechanism protects the account — 5 req/min per client IP on login/register — per real client only since the ingress is trusted (2026-09-30) — see `SECURITY.md`); refresh tokens hashed; CSV export neutralises spreadsheet formulas (CSV injection); CI job `dependency-audit` (`dotnet list package --vulnerable` + `npm audit`, fails on High/Critical in direct packages of deployed projects) + Dependabot weekly;
`dotnet HouseFlow.API.dll --revoke-all-sessions` kill-switch (breach procedure); application logs contain no
email/IP/token; prod data leaving production is pseudonymised and verified by `dbtools/` (register entry TR-07).

**Frontend** — `Features/Legal/` (`/{locale}/privacy`, `/{locale}/terms`, FR + EN content components,
`LegalConstants.PolicyVersion` must equal `GdprPolicy.CurrentPolicyVersion`), `Components/Footer.razor`
(all layouts), `Components/ConsentBanner.razor` (non-blocking re-acceptance banner on the dashboard),
`Features/Settings/Settings.razor` sections *Profil* / *Mes données* (JSON/CSV download via
`hf.downloadFile`) / *Supprimer mon compte* (checkbox + password modal), i18n namespaces `account`, `legal`,
`consent`, `footer`. E2E: `e2e/tests/gdpr-account.spec.ts`, `e2e/tests/gdpr-consent-legal.spec.ts`.

**Maintenance rule** (see `CLAUDE.md`): any new personal data, purpose, recipient/subprocessor or retention
period must update the register, the privacy policy (+ bump both policy-version constants), the retention
policy/job and `docs/gdpr/subprocessors.md` in the same PR. Decided: controller = Rouss Consulting SRL (BE0805984579), contact `privacy@houseflow.cloud` (no postal
address while the service is free), lead supervisory authority = APD (Belgium), Belgian law with the Rome I
Art. 6 reservation. Human actions still open: Microsoft DPA version/acceptance date, annual DPF
certification check, legal review of the policy/terms texts, backup-restore test, breach simulation
exercise, and — before any sale — a geographic address plus CGV/withdrawal/payment processor/7-year
accounting retention (`docs/gdpr/README.md` § 7).

## Recent Changes (2026-12-21) — Dead code 4/4 : tests, E2E et relecture finale (#569, sous-issue de #521)

- Retirés (aucun appelant, recherche `grep -rnw` sur tout le repo) : membres de page objects E2E `expectLoginSuccess`, `registerLink`, `loginLink`, `deleteAccount`, `exportCsvButton`, `profileError` (les `data-testid` `export-csv` et `profile-error` restent dans le front) ; `IHouseMemberService.ShouldHideCostsAsync`, `ProjectHousesWithRole` et `HouseWithRoleRow` ; `ApiException.IsTooManyRequests` ; `AppRoutes.IsResourceId` (remplacé par `ParseResourceId`) ; `AppComponentBase.FormatMonthYear` ; paramètre `updateHash` de `hf.sections.scrollTo` ; tokens Tailwind `--color-chip` et `--shadow-panel` ; helper de test `TodayText` ; deux imports TypeScript inutilisés. Aucun changement de comportement ni de contrat.

## Recent Changes (2026-12-21) — Essai : référence de l'API publique affichée par Scalar (#557)

Front + outil de build, **essai en PR draft (ne pas merger sans feu vert de BarbeRouss)** : aucune API, migration, ressource Azure ni donnée personnelle (registre RGPD et politique inchangés).
- `/{locale}/developers/api` : les sections narratives restent (mêmes clés i18n et ancres `#create-key`, `#authentication`, `#base-url`, `#scopes`, `#errors`, `#limits`, `#mcp-server`, `#reference`) ; la section
  « Référence » est dessinée par **Scalar API Reference** (`@scalar/api-reference`, MIT, version **exacte** dans `package.json`, intégrité par `npm ci`) à partir de `developers/houseflow-api.openapi.json`
  (contrat public déjà filtré). Page hôte = `ApiDocsPage.razor` ; la référence est rendue **hors de la colonne de lecture** (`LegalPage.WideContent`, 1280 px) ; trois états : chargement, prêt, erreur
  (`apiDocs.reference.loadError`, les sections narratives et le lien de téléchargement restent).
- **Bundle auto-hébergé, aucun CDN** : `scripts/copy-scalar.mjs` (`npm run build:scalar`) copie `node_modules/@scalar/api-reference/dist/browser` (sans `.map`) vers `wwwroot/lib/scalar` (gitignoré) ;
  cible MSBuild `CopyScalarBundle` de `HouseFlow.Web.csproj` (même interrupteur `SkipTailwindCss` que Tailwind), étape `css` du `Dockerfile` WebHost. `staticwebapp.config.json` exclut `/lib/*` du repli.
  Le bundle (4,9 Mo, ≈ 1,4 Mo gzip) n'est chargé que par cette page.
- `wwwroot/js/api-reference.js` (`hf.apiReference.mount/unmount`, chargé par `index.html`) : charge le bundle, récupère le contrat, `Scalar.createApiReference(element, { content, … })`. Options : `withDefaultFonts: false`,
  `telemetry: false`, pas de `proxyUrl` (« Try it » masqué : `hideTestRequestButton`, `hideClientButton`, `showDeveloperTools/showToolbar: 'never'`, `agent`/`mcp` désactivés, `hideOpenInAiLinks`), thème = variables
  `--scalar-*` mappées sur les tokens HouseFlow (`customCss`), clair/sombre suivent la classe `dark` de `<html>` (MutationObserver, ne réagit qu'à un changement du drapeau : Scalar écrit aussi des classes sur `<html>`).
  Ancres natives Scalar (`#tag/houses/GET/houses`, hash, bouton retour OK) ; les anciennes ancres `op-…` ne sont plus servies par la page.
- `api-reference.json` conservé (serveur MCP de doc) ; seul son usage par la page a disparu. `hf.docs.scrollToHash` (app.js) et les clés i18n du rendu maison supprimés.
- E2E `api-docs-page.spec.ts` réécrit (FR/EN, sans connexion, `GET /houses` présent, `/admin/users` absent, ancre profonde, clic + retour, ancres narratives, aucune requête hors site, état d'erreur, 320/360 px).
- Liens d'ancrage des sections narratives (#556, fusionné depuis `main`) : `ApiDocsPage.Anchor(id)` (chemin de la page + `#id`), `scroll-mt-20`, focus par `hf.docs.watchAnchorFocus` ; la référence Scalar garde ses ancres natives `#tag/…`.

## Recent Changes (2026-12-21) — Dead code 3/4 : providers OVH / time de `environment` (#568, sous-issue de #521)

- `infrastructure/terraform/environment/main.tf` : entrées `ovh` et `time` de `required_providers` et bloc `provider "ovh"` retirés (aucune ressource `ovh_*` / `time_*` dans la racine depuis #238)
- `pipeline.yml` : `OVH_*` retirés de `plan-prod`, `preprod-infra` et `apply-prod` (ils ne lancent que `terraform` sur `environment`) ; gardés pour `certificate` (lego), `preprod-dns`, `apply-prod-dns` (racine `dns`), `preprod-destroy` et `reaper.yml` (`destroy-environment.sh`)

## Recent Changes (2026-12-21) — Alerte Discord « prod en échec » (#505, sous-issue de #502)

- Sonde `scripts/ops/hangfire_probe.py` (Python 3, bibliothèque standard) lancée toutes les 5 min par une tâche Hermes du profil `dev` (`houseflow-health-alert`, mode `--monitor-script`, aucun modèle appelé tant que la sortie `STATE=OK` ne change pas). Elle sonde `https://api.houseflow.cloud/health`, tient un journal (`~/.local/state/houseflow/health-probe.jsonl`) et un état (`health-probe.state`).
- Règle : `INCIDENT` quand, sur 60 min, au moins 6 échantillons connus et plus de la moitié en échec (pas « en continu » : #504 fait osciller `/health`) ; retour à `OK` après 30 min sans échec. VM hors ligne = échantillon `unknown`, ignoré. Une alerte par incident, un message « rétablie ». L'agent constate et prévient seulement (Discord #houseflow, mention de BarbeRouss).
- `scripts/ops/install-hangfire-alert.sh` (idempotent, `--test <url>`, `--uninstall`), `scripts/ops/hangfire-alert-prompt.md`, tests `scripts/ops/test_hangfire_probe.py` (`python3 -m unittest discover -s scripts/ops`, hors CI). Aucune couche applicative, aucun contrat, aucune migration, aucune ressource Azure, aucun traitement RGPD nouveau.
- Limites : plus d'alerte si la VM ou le gateway Hermes est arrêté ; le profil `dev` n'a pas l'outil MCP PostHog (message sans extrait de logs tant qu'il n'est pas ajouté). Voir `docs/operations/hangfire-alert.md`.

## Recent Changes (2026-12-21) — Liens d'ancrage de la documentation de l'API (#556)

- Cause : `index.html` déclare `<base href="/">`, donc `href="#limits"` se résolvait en `/#limits` (racine du site) et le routeur quittait la page. Les liens d'ancrage portent désormais le chemin de la page (`ApiDocsPage.PathFor(locale)` + `#id`), Blazor traite alors un changement de fragment sur la même page (entrée d'historique, défilement, Précédent cohérent).
- `ApiDocsPage` : table des matières, tags ; `ApiOperationView` : titre d'opération ; `scroll-mt-20` sur les `h2` à ancre ; focus déplacé sur la section (`hf.docs.focusHash`, déclenché par un écouteur de clic `hf.docs.watchAnchorFocus` : Blazor ne lève pas `LocationChanged` pour un fragment de la même page) ; défilement fluide limité à la page (`html:has(.hf-smooth-anchors)`, désactivé avec `prefers-reduced-motion`).
- Garde-fou : test unitaire `PageAnchorLinksTests` (aucun `href="#…"` dans les `.razor`) et E2E `api-docs-page.spec.ts` (clic, URL, viewport, focus, Précédent, 320 px). Frontend seul, contrat OpenAPI inchangé.

## Recent Changes (2026-12-21) — Périmètre maison du front sur le client généré, `Dtos.cs` supprimé (#554, 5/5 de #549)

- **Plus aucun DTO d'API écrit à la main** : `Api/Dtos.cs` est supprimé. Les pages et `ApiService` utilisent les types et clients générés (`HousesClient`, `DevicesClient`, `MaintenancesClient`, `InterventionsClient`, `MembersClient`, `InvitationsClient`, enregistrés dans `AddGeneratedApiClients`). `Api/ContractAliases.cs` est remplacé par `Api/ContractUsings.cs` (`global using HouseFlow.Web.Api.Generated;`). Ce qui n'est pas le contrat est dans `Api/ApiErrors.cs` (`ApiException`, `ApiErrorCodes`, `ApiErrorBody`) et `Api/UiTypes.cs` (`DataExportFile`, `StatusTotal()` du `Dashboard`).
- **Enums, identifiants, dates** : les pages travaillent sur les enums du contrat (`MaintenanceStatus`, `HouseColorKey`, `HouseRole`, `ScheduleMode`), des `Guid` (les paramètres de route restent des chaînes : `AppRoutes.ParseResourceId` répond 404 / P13 pour un identifiant mal formé, sans appeler l'API) et des `DateOnly` (`DateFormatter.ParseDate` et `LastInterventionDate.ToRequest` supprimés). Les sous-ensembles d'enum déclarés en ligne par le contrat (`MaintenanceWithStatusStatus`, `DueDateStatus`, `MaintenancePreviewResultStatus`, `InvitationInfoStatus`, `*ScheduleMode`) sont ramenés à l'enum commun par `ContractValues.ToStatus()` / `ToMode()` ; `Wire()` donne la valeur du fil (`data-status`, `data-house-color`, `data-role`, valeurs de `<select>`, clés de traduction) — un enum affiché tel quel donnerait `Up_to_date`. `ContractValues.HouseColors` est la palette explicite (ordre de rotation).
- **Contrat** : `colorKey` de `CreateHouseRequest` et `UpdateHouseRequest` devient `nullable: true` (`allOf` + `nullable`, comme `scheduleMode`) : sans cela le client généré envoyait toujours `indigo` (enum non nullable), ce qui cassait la rotation à la création et écrasait la couleur à chaque modification. Même valeur sur le fil, aucun changement du backend généré ; le job `api-contract` y voit une rupture (`request-property-all-of-added`), d'où `info.version` 0.12.0 → 0.13.0 (et `ApiVersionHeaderMiddleware.Version`).
- **Écarts à garder en tête** : une valeur d'enum inconnue du contrat fait échouer la désérialisation de la réponse (plus de « pas de badge » pour un statut inconnu) ; `Dashboard`, `DeviceDetail`… ne portent plus de valeurs par défaut (listes `null` si le champ manque : l'API les envoie toujours).
- Tests : `GeneratedHouseScopeTests` (maison, tableau de bord, invitation, intervention créée, requêtes : couleur nulle = rotation, mode et rôle par leur valeur du fil, `today`, jours calendaires ; `ContractValues` d'accord avec le fil pour chaque valeur d'enum).

## Recent Changes (2026-12-21) — Contrôleurs du périmètre compte sur les bases générées (#551, 2/5 de #549)

- **Héritage** : `AuthController`, `UsersController`, `AdminController`, `ApiKeysController` et `OAuthController` héritent de `AuthControllerBase`… (22 opérations en `override`), sans `[Route]` de classe ni verbe / route sur les actions. `[Authorize]` (JWT seul pour les actions RGPD, clés API et OAuth), limitation de débit et `[AllowAnonymous]` restent sur les classes concrètes ou les `override` : la matrice d'autorisation ne bouge pas. `OAuthConnectController` (`/connect/*`, hors contrat) n'est pas concerné.
- **Types** : les corps déjà aliasés (`RegisterRequestDto`, `LoginRequestDto`, `UpdateProfileRequestDto`, `DeleteAccountRequestDto`, `ConsentRequestDto`, `SetUserAdminRequestDto`) sont lus tels quels. Les corps dont le contrat type les valeurs en enum (`CreateApiKeyRequest`, `UserSettings`, `GrantOAuthAuthorizationRequest`) sont lus en type du contrat puis traduits vers les chaînes des services (`ToApplication()` / `ToWire()` dans `API/Mapping/ContractMapping.Account.cs`) ; `GrantOAuthAuthorizationRequestDto` est supprimé. Les réponses des services (`AuthResponseDto`, `UserProfileDto`, `AdminStatsDto`, `OAuthAuthorizationDto`…) restent des DTO Application (chaînes, `with`) : `ToContract()` les convertit. `AuthResponse.refreshToken` n'est jamais recopié (cookie HttpOnly), `refreshCookieExpiresAt` ne sort plus du tout.
- **Validation** : `Contracts/ContractValidation.cs` refuse les entiers hors enum que le lecteur JSON accepte (thème, langue, scope de clé d'API, scope OAuth) et un nom de clé vide ; `expiresInDays` hors 30 / 90 / 365 atteint le service, qui le refuse comme avant. Une valeur de thème, de langue ou de scope inconnue est refusée à la lecture du corps (400 `validation_failed`).
- **`today`** : `exportMyData` accepte le `DateOnly?` de la base (valeur illisible = 400 dès la liaison), `IBusinessDate` reste l'unique source (nom du fichier d'export).
- **Tests** : `GeneratedControllerBaseTests` couvre les 11 contrôleurs ; `AccountContractMappingTests` fige les valeurs sur le fil (thèmes, scopes, `refreshToken`).

## Recent Changes (2026-12-20) — Politique de repli authentifiée et hôtes acceptés (#542, F6 de #520, audit de sécurité)

- **Repli** : `AuthorizationSetup.AddHouseFlowAuthorization` (`Configuration/AuthorizationSetup.cs`) pose une `FallbackPolicy`
  « utilisateur authentifié » (schéma par défaut `MultiAuth`). Les routes publiques portent un `[AllowAnonymous]` explicite :
  `register`, `login`, `refresh`, `GET /invitations/{token}`, `/connect/authorize|token|register`, `/health`, `/alive`
  (`/mcp-docs` et `/.well-known/oauth-protected-resource*` l'avaient déjà ; la découverte OpenIddict est servie avant
  l'autorisation). Une route sans attribut ou inexistante répond 401 en anonyme. Tests : `FallbackPolicyTests` (hôte jetable),
  `PublicRoutesTests` (API réelle, une ligne par route).
- **Hôtes** : `HttpEdge:AllowedHosts` (`HttpEdgeOptions`, liste ou valeurs séparées par des virgules, sans schéma ni port,
  `*.domaine` accepté) ; `HostFilterMiddleware`, enregistré par `UseHouseFlowHttpEdge` seulement si la liste n'est pas vide,
  répond 400 à tout autre `Host`, sauf sur `/alive` et `/health` (sondes : l'IP du pod en Azure, `localhost:8080` sur les
  previews). Le `AllowedHosts` d'ASP.NET Core reste à `*` (inerte). Valeurs : `appsettings.Development.json`
  (`localhost`, `127.0.0.1`), `apps.tf` (`HttpEdge__AllowedHosts__0 = local.api_fqdn`, le FQDN `*.azurecontainerapps.io`
  n'est pas accepté), `deploy/preview/compose.yaml` (`api-<n>.pr.houseflow.cloud`). Test : `HostFilterTests`.

## Recent Changes (2026-12-20) — Expiration optionnelle des clés API (#540, F4 de #520, audit de sécurité)

Migration `AddApiKeyExpiresAt` (colonne `ApiKeys.ExpiresAt` nullable, clés existantes à `NULL` = sans expiration). Aucune nouvelle donnée personnelle ni ressource Azure. Contrat `info.version` 0.11.0 → **0.12.0** (ajout compatible, `ApiVersionHeaderMiddleware.Version` suit).
- **Contrat** : `POST /users/api-keys` accepte `expiresInDays` (30, 90 ou 365 ; absent ou `null` = jamais ; toute autre valeur → 400 ProblemDetails) ; `CreateApiKeyResponse` et `ApiKeyDto` renvoient `expiresAt` (UTC, nullable). La date est calculée par le serveur (création + durée), jamais fournie.
- **Backend** : `ApiKey.IsUsableAt(now)` remplace la propriété `IsActive`. `ApiKeyService` prend un `TimeProvider` (optionnel, `TimeProvider.System`) ; `ValidateKeyAsync` filtre `ExpiresAt > now` dans la requête (clé expirée = `null` = même 401 qu'une clé inconnue, `LastUsedAt` intact, pile à `ExpiresAt` = expirée) ; la limite de 5 ne compte que les clés non révoquées et non expirées ; `ListAsync` renvoie les expirées non révoquées ; `RevokeAsync` inchangé. L'export RGPD (`ExportApiKeyDto`) porte `ExpiresAt`.
- **Rétention** : `DataRetentionJob` supprime aussi les clés expirées depuis plus de `RevokedApiKeyRetentionDays` (30 j, option non renommée) ; `docs/gdpr/data-retention-policy.md` 1.4, registre 1.20 (pas de changement de politique de confidentialité).
- **Front (P11 « Clés API »)** : groupe radio « Expiration » (30 jours / 90 jours / 1 an présélectionné / Jamais, remis à « 1 an » à l'annulation et après création) ; ligne de clé « Expire le … » / « N'expire jamais » ; clé expirée = badge « Expirée le … » (`late`), toujours révocable ; `MaxKeys` compare le nombre de clés non expirées (affichage seulement, le serveur reste l'autorité) ; le bloc « clé créée » rappelle l'expiration. Dates en heure locale du navigateur.
- **Tests** : unitaires `ApiKeyExpiryTests` (horloge contrôlée), intégration `ApiKeyExpiryTests` (401 identique à une clé inconnue, liste, limite, purge dans `DataRetentionJobTests`), E2E (création « 1 an » et « Jamais »).

## Recent Changes (2026-12-20) — Conteneurs hors `root` (#541, F5 de #520, audit de sécurité)

- `src/HouseFlow.API/Dockerfile` et `src/HouseFlow.WebHost/Dockerfile` : `USER $APP_UID` (utilisateur `app`, UID 1654, de l'image `aspnet`) ; `dbtools/Dockerfile` : `USER postgres` (UID 70). L'API n'écrit rien sur disque (journaux console / OTLP, clés Data Protection en base) ; si un chemin inscriptible devient nécessaire : `chown $APP_UID` dans le Dockerfile, jamais de retour à `root`.
- Exception : le service `restore` de la preview homelab (`deploy/preview/compose.yaml`) garde `user: "0:0"`, car il lit puis supprime le dump 0600 de l'hôte. Les Container Apps Jobs (`dump` / `restore` Azure) tournent en `postgres` : à surveiller au prochain run Azure (non testable localement).
- CI : `pr.yml` (job `docker-images`, API + frontend) et `pipeline.yml` (api + dbtools) échouent si `docker run --entrypoint id <image> -u` renvoie `0`. Constat 6.5 de l'audit marqué corrigé.

## Recent Changes (2026-12-20) — Client et DTO du front générés, périmètre compte (#553, 4/5 de #549)

- **Génération** : `nswag-web-client.json` (`openApiToCSharpClient`, `HttpClient` injecté, System.Text.Json, `DateOnly`, types nullables, `Poco` + `List<>` pour que les formulaires lient les propriétés) → `src/HouseFlow.Web/Api/Generated/ApiClient.g.cs` (un client par tag : `AuthClient`, `UsersClient`, `AdminClient`, `ApiKeysClient`, `OAuthClient`, et ceux de la maison, pas encore branchés). Cible MSBuild `GenerateApiClient` dans `HouseFlow.Web.csproj`, même post-traitement des enums que le backend (la tâche `PostProcessGeneratedEnums` est maintenant dans `src/Directory.Build.targets`, une seule copie pour les trois projets). Le fichier est commité et couvert par `scripts/generate-api.sh` et le job `api-codegen-drift` ; les builds sans outil nswag (Dockerfile WebHost, publication du pipeline, jobs `Web Checks` et E2E) passent `-p:SkipNswagGeneration=true`.
- **Branchement** : `GeneratedApiClients.AddGeneratedApiClients` (HttpClient nommé `api-v1`, racine `…/api/v1/`, derrière le même `AuthMessageHandler` que `ApiService` : jeton, cookies, refresh sur 401, retry) ; `ApiService` garde ses signatures et délègue le périmètre compte, via `CallAsync`, aux clients. Exception de nommage : `GeneratedApiException` (le front a déjà son `ApiException`). `ApiErrorMapper` est le seul mapping erreur → `ApiException`, pour les clients générés et pour les appels écrits à la main (messages, `Code`, `Retry-After` identiques).
- **Types** : `Api/ContractAliases.cs` (`global using X = HouseFlow.Web.Api.Generated.X` par type, pas de `using` de namespace tant que `Dtos.cs` porte les mêmes noms pour la maison ; #554 le remplacera) ; `UserDto` → `User`, `ApiKey` → `ApiKeyDto` (noms du contrat). Les types du périmètre compte sont retirés de `Dtos.cs`. Écarts de forme absorbés dans les pages : identifiants `Guid`, instants `DateTime`, enums (`UserTheme`, `OAuthScope`, `ApiKeyDtoScope`…) à la place des chaînes — `ContractValues` convertit vers et depuis les valeurs du fil (thème, langue, scopes, durée d'une clé).
- **Exceptions au périmètre** : `GET /users/me/export` reste un appel écrit à la main (la réponse est un JSON ou un ZIP, le client généré ne lit que le JSON). `GeneratedClientSettings.cs` : `ReadResponseAsString = true` (sinon `GeneratedApiException.Response` est vide pour les erreurs déclarées) et convertisseur d'enum pour `List<OAuthScope>` (NSwag ne le pose que sur les propriétés).
- Tests : `GeneratedApiClientTests` (aller-retour enum / `DateOnly` / nullable, chemins et requêtes, mapping d'erreur identique à celui des appels écrits à la main : ProblemDetails, corps vide, non JSON, 429 avec `Retry-After`).

## Recent Changes (2026-12-20) — Contrôleurs du périmètre maison sur les bases générées (#552, 3/5 de #549)

- **Héritage** : `HousesController`, `DevicesController`, `MaintenancesController`, `InterventionsController`, `MembersController` et `InvitationsController` héritent de `HousesControllerBase`… (30 opérations en `override`). Plus de `[Route]` de classe ni de verbe / route sur les actions : la route n'existe que dans `specs/openapi.yaml`. `[ApiController]`, `[Authorize]` (pas de `[Authorize]` de classe sur `InvitationsController` : `getInvitationInfo` reste public), `ProducesResponseType` restent sur les classes concrètes.
- **Types** : les corps qui sont déjà des types du contrat (`ContractAliases.cs`) sont utilisés tels quels ; `UpdateMemberRoleRequestDto`, `UpdateMemberPermissionsRequestDto` et `CreateInvitationRequestDto` deviennent des alias (leurs DTO Application sont supprimés ; le constructeur du contrat de `CreateInvitationRequest` est `(email, role)`). Les services gardent leurs DTO Application (chaînes pour statuts / rôles) : `API/Mapping/ContractMapping.cs` les convertit vers les types du contrat (`ToContract()`) et convertit les corps `CreateMaintenanceRequest`, `UpdateMaintenanceRequest`, `UpdateInterventionRequest` vers leurs DTO Application (`ToApplication()`). Les enums du contrat sont lus par nom (`up_to_date` ↔ `Up_to_date`, sans casse).
- **`intervalMonths` absent ≠ `null`** : le type généré ne sait pas le distinguer ; `Contracts/UpdateMaintenanceRequest.Partial.cs` ajoute un convertisseur JSON et `IntervalMonthsSpecified`, que `ToApplication()` traduit en `Optional<int?>`.
- **`today`** : les `override` acceptent le paramètre `DateOnly?` de la base (une valeur illisible est un 400 dès la liaison) mais ne l'utilisent pas ; `IBusinessDate` (`RequestBusinessDate`) reste l'unique source.
- **`:guid`** : `GuidRouteConstraintConvention` (liste fermée : `cancelInvitation`, `resendInvitation`) remet la contrainte des routes d'invitation, absente des routes générées — un identifiant mal formé reste un 404.
- **Divergence signalée** : l'API envoie `maintenanceCount` dans `DeviceDetail` (lu par le Web, `DueDatesTests`) alors que le contrat nomme ce compteur `interventionCount`. Les deux sont envoyés (`AdditionalProperties` pour l'ancien) jusqu'à ce que le Web lise le nom du contrat (#554) ; `specs/openapi.yaml` n'est pas modifié.
- **Tests** : `GeneratedControllerBaseTests` (héritage, aucun verbe / route redéclaré, convention `:guid`), `UpdateMaintenanceRequestBodyTests`, `ContractMappingTests` ; `ApiKeySecurityContractTests` et `RestRouteCompletenessTests` lisent la route de l'opération héritée (`[Route]` de la base).

## Recent Changes (2026-12-20) — Outillage de génération et contrôle de dérive (#550, 1/5 de #549)

- **Enums générés** : `[EnumMember]` de NSwag remplacé par `[JsonStringEnumMemberName]` après génération (target MSBuild + `scripts/generate-api.sh`) : un enum multi-mots sérialise la valeur du contrat (`up_to_date`), plus `Up_to_date`. Test `GeneratedEnumSerializationTests`. Aucun type généré à enum multi-mots n'était exposé : pas de changement de comportement HTTP.
- **Dérive** : job `api-codegen-drift` dans `PR Checks` (régénération + `git diff --exit-code`), `Inputs` des targets étendus à `nswag-*.json`, `scripts/generate-api.sh` boucle sur toutes les configurations. Les `.g.cs` restent commités (le Dockerfile de l'API en dépend).
- **Contrôleurs** : un contrôleur concret par base générée (déplacement pur) — `MaintenanceController` / `DashboardController` éclatés en `MaintenancesController` et `InterventionsController`, `InvitationsController` sorti de `MembersController.cs`, `ConsentController` + `UserSettingsController` fusionnés dans `UsersController`, `OAuthAuthorizationsController` renommé `OAuthController`. `CreateMaintenance` (`POST /devices/{id}/maintenances`) et `GetDeviceInterventions` quittent `DevicesController` ; le `Location` de `CreateMaintenance` nomme explicitement `Devices`. Routes, verbes, schémas d'authentification inchangés.
- `ContractValidation.cs` déplacé vers `src/HouseFlow.Application/Contracts/` (namespace inchangé).

## Recent Changes (2026-12-20) — CSP et en-têtes de sécurité du front (#537, correctif F1 de l'audit #531, sous-issue de #520)

- **Source unique des valeurs** : `globalHeaders` de `src/HouseFlow.Web/wwwroot/staticwebapp.config.json`. Ajouts :
  `Content-Security-Policy-Report-Only` (la CSP cible du rapport sans `frame-ancestors` ni `upgrade-insecure-requests`, que
  Report-Only ignore), `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin`,
  `Permissions-Policy` minimale. `Content-Security-Policy: frame-ancestors 'none'` et `X-Frame-Options: DENY` restent imposés.
  Le passage en mode imposé est une décision suivante (il ajoutera `upgrade-insecure-requests`). Aucun `report-uri` : les
  violations se lisent dans la console et par l'E2E, donc pas de nouveau traitement RGPD.
- **Deux jetons** dans la politique : `{API_ORIGIN}` (`connect-src`, `scheme://hôte[:port]` de `ApiBaseUrl`) et
  `{IMPORTMAP_HASH}` (`script-src`, `'sha256-…'` des octets exacts de l'`importmap` inline de l'`index.html` publié).
  Azure SWA : `scripts/ci/write-runtime-config.sh` les remplace dans le wwwroot publié et échoue si l'`importmap`, le fichier
  ou un jeton est manquant (`test-write-runtime-config.sh`, comparé à `openssl`). `HouseFlow.WebHost` (`SecurityHeaders.cs`)
  lit le même fichier, hache l'`index.html` qu'il sert et résout `{API_ORIGIN}` **par requête** avec la même fonction que
  `/appsettings.json` (`ResolveApiBaseUrl`, cas devcontainer `HOST_WEB_PORT`/`HOST_API_PORT`). Middleware placé avant
  `UseStaticFiles` / `MapFallbackToFile` : les en-têtes sont aussi sur le repli `index.html` (`/fr/login`) ; `staticwebapp.config.json`
  n'est pas servi (404). En Development (`dev-web.sh`, job E2E), `Program.cs` sert les assets par `MapStaticAssets` (le nom
  fingerprinté de `blazor.webassembly.js` n'est qu'un endpoint du manifeste : `UseStaticFiles` répondait 404) au lieu de
  `UseBlazorFrameworkFiles` + `UseStaticFiles` ; `/appsettings.json` y est un middleware, pour que le fichier ne l'emporte pas.
- **`index.html`** : plus d'inline que l'`importmap`. Thème, favicon et `lang` → `wwwroot/js/boot.js` (synchrone dans `<head>`,
  avant `app.js`) ; libellé du splash → `wwwroot/js/boot-splash.js` (juste après `#app`). Code repris tel quel.
- **CI** : le job `e2e-tests` de `pr.yml` sert le front par WebHost (`scripts/dev-web.sh start|wait`), sans quoi aucun en-tête
  n'aurait été vu ; le smoke test de l'image frontend vérifie les en-têtes sur `/` et `/fr/login` (origine de l'API, empreinte
  recalculée avec `openssl`, pas de doublon). E2E `e2e/tests/csp.spec.ts` : échec sur tout `securitypolicyviolation` pendant
  connexion → maison → appareil, sans consentement et avec consentement PostHog (script, worker `blob:` et connexion factices).
- **Preview** : à vérifier à la main après le déploiement de la PR (`curl -sI https://<n>.pr.houseflow.cloud/fr/login`) : le
  Traefik du homelab n'est pas dans le dépôt, aucun en-tête ne doit être doublé ni contradictoire.
- Compromis conservés : `style-src 'unsafe-inline'` ; pas de SRI possible sur `array.js` de PostHog.

## Recent Changes (2026-12-20) — Limitation des échecs de connexion par compte (#539, correctif F3 de l'audit #531)

- **Règle** : clé = e-mail normalisé (qu'il ait un compte ou non). Les 4 premiers échecs consécutifs → 401 `invalid_credentials` ; le 5e (toujours 401) pose un blocage de 1 min, puis 2, 4, 8, 15 min (plafond) à chaque nouvel échec une fois le blocage levé (`LoginThrottlePolicy`). Pendant le blocage : 429 `login_throttled` (`Retry-After`, `retryAfter`), **sans lecture du compte ni BCrypt**, un mot de passe correct est refusé aussi ; une tentative refusée ne compte pas et ne prolonge pas. Succès (mot de passe correct, même pour un compte `account_restricted`) ou 24 h sans échec → remise à zéro.
- **Stockage** : table `LoginThrottles` (`KeyHash` bytea PK = HMAC-SHA256 de l'e-mail normalisé sous une sous-clé HKDF de `Jwt:Key`, info `houseflow/login-throttle` ; `FailureCount`, `LastFailureAt`, `LockedUntil`), migration `AddLoginThrottles`. Jamais suivie par le change tracker (donc jamais auditée) : un seul `INSERT … ON CONFLICT DO UPDATE … WHERE LockedUntil IS NULL OR LockedUntil <= now` atomique (`Infrastructure/Auth/LoginThrottle.cs`), valable avec plusieurs répliques. Purge : règle « delete stale login throttles » de `DataRetentionJob` (24 h). `dbtools/pseudonymize.sql` / `verify.sql` vident la table.
- **Code** : `ILoginThrottle` (Application) appelé par `AuthService.LoginAsync` ; `TooManyRequestsException(…, ErrorCodes.LoginThrottled)` traduite en 429 par `DomainExceptionFilter` (déjà). Contrat : `specs/openapi.yaml` (429 de `/auth/login`, `login_throttled` dans `ErrorResponse.code`, additif).
- **Frontend** : `Login.razor` — tout 429 (`login_throttled` ou `rate_limited`) affiche `auth.loginThrottled` (« Trop de tentatives. Réessayez dans N minute(s). », N = `Retry-After` arrondi à la minute supérieure, `LoginThrottleWait`), mot de passe conservé, bouton actif.
- **Docs** : `docs/architecture/login-throttle-and-replicas.md` (plafonds par IP en mémoire = multipliés par le nombre de répliques ; compteur par compte en base), registre RGPD TR-04 (v1.20), politique de conservation (ligne 12), SECURITY.md, audit (F3 corrigé). Politique de confidentialité et `CurrentPolicyVersion` inchangées (voir la PR).
- **Tests** : unitaires (`LoginThrottlePolicyTests`, `AuthServiceTests` avec `FakeLoginThrottle`, `LoginThrottleWaitTests`) ; intégration `LoginThrottleTests` (HTTP + `LoginThrottle` avec horloge pilotée) ; E2E `login-throttle.spec.ts`.

## Recent Changes (2026-12-20) — Limites de taille des requêtes (#538, F2 de #520, audit de sécurité)

Aucune migration, aucune donnée personnelle, aucune ressource Azure. Contrat `info.version` 0.10.0 → **0.11.0** (resserrement de validation sur des opérations `x-internal`, rupture assumée en `0.y.z`, ADR-003 § 2 bis ; `ApiContract.Version` suit).
- **Corps de requête** : 1 Mo au plus. `builder.WebHost.ConfigureKestrel` (`MaxRequestBodySize`, y compris les corps `chunked`) et `RequestBodyLimitMiddleware` (dans `UseHouseFlowHttpEdge`, après CORS, avant le limiteur de débit : `413` sur `Content-Length` déclaré trop grand, corps ProblemDetails de `UseStatusCodePages`). Le middleware existe parce que `TestServer` ignore les options Kestrel. `[RequestSizeLimit(16 * 1024)]` de `/connect/register` reste plus strict.
- **Constantes** : `RequestLimits` (Application/Common) — `MaxBodyBytes`, `MaxEmailLength` 255, `MaxNewPasswordBytes` / `MaxNewPasswordLength` 72, `MaxVerifiedPasswordLength` 1024. Le contrat reste la source des `maxLength` (NSwag les génère en `StringLength`) ; `RequestLimitsTests.Constants_MatchTheContract` détecte une dérive.
- **Contrat** : e-mail `maxLength: 255` (inscription, connexion), mot de passe d'inscription `maxLength: 72`, mot de passe de connexion et de confirmation de suppression `maxLength: 1024`. Les 72 **octets** UTF-8 (BCrypt ne lit que 72 octets, vérifié par test : pas d'exception, troncature) sont contrôlés dans `RegisterRequest.Validate` (`ContractValidation.cs`), par la validation de modèle, donc avant toute recherche de compte : `400 validation_failed`, jamais `email_taken`.
- **Front** : `Register.razor` — `maxlength="72"` sur le mot de passe, message de champ `auth.passwordTooLong` et focus avant tout appel si le mot de passe dépasse 72 caractères ou octets (`PasswordRules.FitsLimits`, mot de passe conservé), `auth.passwordHint` mentionne 72 ; `Login.razor` — `maxlength="255"` sur l'e-mail, aucune limite sur le mot de passe (un ancien compte doit pouvoir se connecter).
- **Tests** : intégration `RequestLimitsTests` (413 > 1 Mo, 16 Ko de `/connect/register`, e-mail 255/256, mot de passe 72 octets / 73 caractères / 72 caractères et > 72 octets, `validation_failed` et non `email_taken`, connexion avec 100 caractères, > 1024) et `HttpEdgeTests` ; unitaires `RequestLimitsTests` ; E2E `registration-flow.spec.ts`.
- **Docs** : audit (1.12, 3.1 « corrigé par #538 »), `SECURITY.md`, `docs/gdpr/processing-register.md` (limite connue retirée de C.7).

## Recent Changes (2026-12-20) — SECURITY.md et annexe C du registre RGPD alignés sur l'audit (#532, 2/4 de #520)

- **`SECURITY.md`** réécrit **en anglais** (convention d'une politique de sécurité publique) : 6 sections de mesures calquées sur `docs/security/audit-2026-12-20.md`, « Known limitations » (constats F1–F6 et points non lisibles, sans détail exploitable), signalement (`security@houseflow.cloud`, accusé de réception visé sous 5 jours ouvrés à titre indicatif, périmètre / hors périmètre), lien vers le rapport. Plus de phases, de cases à cocher ni d'historique de versions.
- **`docs/gdpr/processing-register.md`** v1.19 : annexe C vérifiée contre le code (limites de débit réelles à la place de « 100/minute sur l'API », OAuth 2.1, gardes de démarrage, cloisonnement des identités, audit des dépendances en CI) + nouvelle section C.7 des limites connues ; fiche TR-01 corrigée ; points ouverts n° 5 clos, n° 8 précisé.
- Information des utilisateurs **inchangée** : la politique de confidentialité reste exacte, `GdprPolicy.CurrentPolicyVersion` et `LegalConstants.PolicyVersion` non modifiés. Aucun code, aucune migration, contrat OpenAPI inchangé.

## Recent Changes (2026-12-20) — Matrice d'autorisation MCP (#530, 2/4 de #520, audit de sécurité)

Tests seuls (aucun changement de code, de contrat ni de migration) : `tests/HouseFlow.IntegrationTests/Authorization/`, à côté de la matrice REST (#529) dont elle réutilise `MatrixWorld` (jeu partagé) sans modifier `Actor` ni `Expect`.

- `McpAuthorizationMatrix.cs` : la table déclarative unique — les 14 outils (10 sur `/mcp`, 4 sur `/mcp-docs`) × `McpActor` (11 acteurs pour les 9 colonnes de l'issue : la colonne « clé API / JWT REST » en fait trois) : succès, erreur d'outil « introuvable ou sans accès », erreur de portée, 401 ou 403 au transport, sans objet (`NA`) ou lacune connue (`Gap`, qui garde la valeur de la RÈGLE). Les textes d'erreur sont des constantes de test (`McpMessages`), jamais lus dans le code de prod.
- `McpWorld` : de vrais jetons OAuth (enregistrement, consentement, PKCE, échange du code) pour le propriétaire (deux portées, `houses:read` seul, `houses:write` seul), les collaborateurs, le locataire et le non-membre ; clés API (envoyées en `X-API-Key` **et** en `Bearer hf_...`) et JWT REST du propriétaire. Les jetons sont renouvelés avant leur expiration (15 min).
- `McpAuthorizationMatrixTests` : chaque case via le vrai transport JSON-RPC. Lectures sur le jeu partagé ; chaque écriture a sa propre maison (`FreshHouseAsync`) et l'état est lu par le propriétaire avant/après (changé si la règle laisse passer, intact sinon). « Identifiant inexistant » et « ressource d'une autre maison » donnent le même texte pour les 8 outils à identifiant ; un outil ne répond jamais sur l'autre serveur. Cas ciblés : locataire sans `canLogInterventions` (refus, rien d'écrit), locataire avec droits étendus, coûts visibles seulement avec `canViewCosts` (`list_interventions`, `get_device`), outils de documentation = même réponse que l'anonyme pour tout justificatif (valide, sans portée, JWT REST, clé, jeton / cookie invalide) et aucune donnée utilisateur.
- `McpToolCompletenessTests` : `McpMatrixGuard` lit par réflexion les méthodes `[McpServerTool]` des classes `[McpServerToolType]` de l'assembly de l'API ; échec nommant l'outil s'il manque dans la table, s'il a disparu, s'il est sur le mauvais endpoint (`HouseFlowTools` → `/mcp`, `ApiDocsTools` → `/mcp-docs`, toute autre classe → « endpoint non déclaré »), ou si une case est vide ; le garde-fou lui-même est testé sur des tables fausses. `McpToolsListTests` compare le `tools/list` réel de chaque serveur à la table.
- Règles figées (même convention que #529, la règle REST fait foi) : le locataire par défaut peut enregistrer et corriger une intervention (`canLogInterventions` vrai à la création), pas ajouter ni modifier un appareil (`Editor`) ; un jeton `houses:read` joue le rôle de la clé `ReadOnly` (lecture ok, écriture → erreur de portée).
- Le non-membre de la maison partagée peut être membre d'une autre (la matrice REST lui fait accepter une invitation) : ses listes sont vérifiées par l'absence des identifiants de la maison partagée, pas par leur vide.

## Recent Changes (2026-12-20) — Audit de sécurité (#531, sous-issue de #520)

Rapport durable `docs/security/audit-2026-12-20.md` : surface auditée (commit `ab0195e`, contrat 0.10.0, 51 opérations REST, 14 outils MCP), puis 6 sections (authentification et sessions, autorisation, entrées, en-têtes et front, données et journaux, infra et CI), chacune avec constat, risque et décision. Aucun risque élevé constaté ; la CSP cible du front y est proposée (non appliquée). Les correctifs plus gros sont listés dans la description de la PR (F1 à F6) pour que l'architecte crée les sous-issues de #520.
- **`StartupGuards`** (`src/HouseFlow.API/Configuration/`, appelé par `Program.cs` après `builder.Build()`) : l'API refuse de démarrer en Production avec `DEMO_MODE` (compte administrateur au mot de passe connu) et avec `CORS__ORIGINS=*` hors Development (origine reflétée avec identifiants). Aucun environnement déployé n'utilisait l'un ou l'autre. Tests : `StartupGuardsTests`.
- **`appsettings.json`** : clé `Jwt:ExpiresInMinutes` supprimée (aucun code ne la lisait, la durée de 15 minutes est une constante). **`SECURITY.md`** : politique de mot de passe alignée sur le contrat (8 caractères, 4 catégories).
- Aucune migration, aucune donnée personnelle nouvelle, aucune ressource Azure, contrat OpenAPI inchangé.

## Recent Changes (2026-12-20) — Matrice d'autorisation REST (#529, 1/4 de #520, audit de sécurité)

Tests seuls (aucun changement de code, de contrat ni de migration) : `tests/HouseFlow.IntegrationTests/Authorization/`.

- `RestAuthorizationMatrix.cs` : la table déclarative unique — pour chaque opération de `specs/openapi.yaml` (51) et chacun des 9
  acteurs (propriétaire, collaborateur RO / RW, locataire, non-membre, anonyme, clé API `ReadOnly` / `ReadWrite`, administrateur de
  plateforme), le statut attendu (`Expect.Is`), « sans objet » avec sa raison (`Expect.NA`) ou lacune connue reliée à une issue
  (`Expect.Gap`, qui garde la valeur de la RÈGLE, jamais celle obtenue). Trois familles : maison / utilisateur connecté / public ou par jeton.
- `RestAuthorizationMatrixTests` : chaque case contre l'API réelle (JWT et clés réels). Jeu de données partagé (`MatrixWorld`, créé une
  fois) pour les lectures ; les cases qui détruisent ou modifient (DELETE, rôle, révocation, suppression de compte, export RGPD limité
  à 1/heure) créent leur propre ressource à la volée : le résultat ne dépend pas de l'ordre. Une lacune connue reste un refus (jamais
  un 2xx) et la case échoue dès que l'API suit la règle (« remplacer `Expect.Gap` par `Expect.Is` »). Un cas « identifiant inexistant »
  (404) par opération qui nomme une ressource. Cas ciblés : locataire sans droit d'enregistrer, coûts visibles seulement avec
  `canViewCosts`, RW qui ne gère que les invitations de locataire, clé API d'un administrateur → 403 sur `/admin/*`.
- `RestRouteCompletenessTests` : l'API tourne hors processus (Aspire), les routes REST sont lues par réflexion sur les contrôleurs
  (comme `ApiKeySecurityContractTests`) ; échec si une route n'est pas dans la table, si une ligne ne correspond à aucune route, si
  table et contrat divergent, si une case est vide, si une opération `x-internal` authentifiée répond 2xx à une clé, ou si un endpoint
  hors contrôleur (`Map*` dans `src/HouseFlow.API`) n'est pas une exclusion nommée. Exclusions (liste fermée) : `/health`, `/alive`,
  OpenAPI, `/mcp*` (matrice MCP, #530), `/connect/*` et `/.well-known/*` (testés dans `OAuth/`).
- Règles figées : clé API sur une opération réservée au JWT (`/users/*`, `/oauth/*`) → 401 ; sur `/admin/*` → 403 (une clé ne porte jamais
  le rôle admin) ; clé `ReadOnly` sur toute écriture → 403, opérations anonymes comprises (le filtre de portée s'applique à toute action MVC).
- Lacune trouvée : un non-membre d'une maison qui existe reçoit 403 (le contrat publié le dit : « 403 si elle existe mais que l'appelant
  n'y a pas accès »), la règle de l'audit est 404. Décision de contrat pour BarbeRouss ; 22 opérations × 2 acteurs (non-membre, administrateur).
- Le locataire par défaut peut enregistrer une intervention (`CanLogInterventions = true` à la création du membre) mais ne voit pas les coûts.

## Recent Changes (2026-12-20) — `GET /due-dates` fusionné dans `GET /dashboard` (#525, sous-issue de #519)

Rupture assumée du contrat en pré-lancement (ADR-003 amendé #465, contrôle #425) : `info.version` 0.8.0 → **0.9.0**. Aucune migration, aucun changement d'écran, aucune donnée personnelle.
- **Retiré** : `GET /due-dates` (`getDueDates`), schéma `DueDatesResponse`, `DueDatesController`, `DueDatesResponseDto`, `IMaintenanceService.GetDueDatesAsync`. Pourquoi inutile : `Dashboard.tasks` est la même liste (en retard puis à faire, même ordre) et les mêmes compteurs `overdueCount` / `pendingCount` ; une seule source pour les échéances (ADR-004). Qui l'appelait : aucun écran (le Web utilise `GET /dashboard`), seulement l'outil MCP `list_due_dates`.
- **MCP `list_due_dates`** : sortie inchangée (`dueDates`, `overdueCount`, `pendingCount`, `limit` 1-50 défaut 25, `today`), construite sur `GetDashboardAsync` (`tasks` tronqué à `limit`, compteurs du dashboard, donc indépendants de la limite).
- **Tests** : cas de `DueDatesTests`, `NoPeriodTests`, `FixedDateScheduleTests`, `MaintenanceNotesTests`, `DevicesTests` lus sur `GET /dashboard` (cas `limit` retiré, déplacé dans `McpServerTests.ListDueDates_TruncatesToLimit_…` qui compare aussi les compteurs au dashboard) ; `BusinessDateTests` : cas `/due-dates` retiré ; unitaires `MaintenanceToFillTests`, `MaintenanceNoPeriodTests` sur `GetDashboardAsync`.

## Recent Changes (2026-12-20) — Contrat d'API : listes en doublon et scores obsolètes retirés (#524, 1/4 de #519)

Aucune migration, aucune donnée personnelle, aucune ressource Azure, aucun changement visible. Contrat `info.version` 0.9.0 → **0.10.0** (rupture assumée, ADR-003, API en pré-lancement).
- **Routes retirées** : `GET /houses/{houseId}/devices` (même donnée et même ordre que `HouseDetail.devices`) et `GET /devices/{deviceId}/maintenances` (même donnée que `DeviceDetail.maintenances`). Les `POST` des mêmes chemins restent ; un `GET` y répond 405. `IDeviceService.GetHouseDevicesAsync` et `IMaintenanceService.GetDeviceMaintenancesAsync` supprimés ; `POST /devices/{id}/maintenances` renvoie `Location` vers `GET /devices/{id}`. Les descriptions de `HouseDetail.devices` / `DeviceDetail.maintenances` donnent l'ordre elles-mêmes.
- **Champs retirés** : `score` (`HouseSummary`, `HouseDetail`, `DeviceSummary`, `DeviceDetail`) et `globalScore` (`HousesListResponse`), ainsi que `MaintenanceStatusSummary.Score` et son calcul. `Total` reste (dénominateur « x/y à jour »).
- **MCP** : `list_devices` lit `GetHouseDetailAsync(...).Devices` (mêmes erreurs, même ordre, même pagination) ; `list_houses` n'a plus `GlobalScore`, `get_house` / `get_device` plus `score`.
- **Web** : `ApiService.GetDevicesAsync`, `GetMaintenancesAsync` et les propriétés `Score` / `GlobalScore` supprimés.
- **Tests** : `ScoresTests` devient `Counters/StatusCountersTests` (compteurs et états, plus de score) ; les tests d'intégration et E2E relisent les listes par `GET /houses/{id}` / `GET /devices/{id}` (`TestHelpers.GetDevicesAsync` / `GetMaintenancesAsync`) ; `RemovedListRoutes_…` vérifie que les deux `GET` ne sont plus servis.

## Recent Changes (2026-12-20) — Retrait de 3 opérations en doublon (#523, 1/4 de #519)

- Retirées de `specs/openapi.yaml`, des contrôleurs et du code généré : `POST /auth/revoke` (le Web appelle `/auth/logout`, qui
  révoque toute la famille de tokens), `GET /users/me/consent` et `GET /users/settings` (mêmes champs que `GET /users/me` et
  que le `User` de la réponse de login). `POST /users/me/consent` et `PUT /users/settings` restent.
- Code orphelin supprimé : `IConsentService.GetConsentStatusAsync`, `IUserSettingsService.GetSettingsAsync`,
  `ApiService.GetConsentStatusAsync` / `GetUserSettingsAsync`. `IAuthService.RevokeTokenAsync` reste (appelé par le logout).
- Contrat OpenAPI 0.8.0 (rupture assumée en pré-lancement, ADR-003). Nouveau `UserSettingsTests` (PUT : succès, 400, 401, relecture via `GET /users/me`).

## Recent Changes (2026-12-20) — Squelettes pour toute donnée issue de l'API (#517, 3/3 de #512)

Frontend seul : aucun changement d'API, aucune migration, aucune donnée personnelle, aucun coût. Règle écrite dans `specs/ux/README.md` (C6) : jamais de valeur par défaut avant la réponse.
- **`Skeleton Size`** (`SkeletonSize` : `Badge` 5 rem × 24 px pilule, `Days` 4 rem, `Fraction` 3 rem, `SectionTitle` 8 rem, hauteur de la vraie valeur ; `Width` / `Height` explicites restent prioritaires). `SkeletonRows` : `ShowStatus` (badge + fraction des lignes d'appareil, P09), valeur « jours » en taille nommée.
- **`SkeletonCountCache`** (scoped, mémoire de l'onglet, rien en stockage) : nombre de lignes du squelette = nombre du dernier chargement réussi de la même liste (clés dans `SkeletonCountCache.Keys` : tâches / maisons de P07, liste des maisons, appareils d'une maison, entretiens d'un appareil), 3 la première fois, 1 à 12 (liste vide = 1). Alimenté par `OnLoaded` de P07, P08, P09, P10.
- **`AsyncSection`** : un seul `div class="contents"` persistant (aucune boîte de plus) porte `aria-busy` (`true` pendant le premier chargement, `false` à l'arrivée et en erreur) ; une région `sr-only` `aria-live="polite"` dit « Chargement… » puis « Contenu chargé » (`async.loaded`) — la liste n'est jamais annoncée, un rechargement non plus. Écart assumé avec le plan : pas de paramètre `Live` (aucune petite zone n'a son propre `AsyncSection`), la phrase d'arrivée suffit.
- **P09** : les membres (deuxième appel) ont leur squelette dans le bloc résumé (`members-loading`) au lieu d'apparaître après coup.
- **Audit** P07, P08, P09, P10, M4, P06 : toutes les valeurs listées sont derrière `AsyncSection` ou le `Loading` de l'aperçu ; aucun rendu par défaut trouvé (`NavCounterService` garde `null` jusqu'à la réponse). `ReloadAsync` est bien appelé après l'enregistrement d'une intervention (P07, P10).
- **Tests** : E2E `skeletons.spec.ts` (réponse retenue par une route, relâchée par le test) — P07, P09, P10 à 375 et 1280 px, hauteur d'une ligne squelette / réelle, nombre de lignes (3 puis dernier connu, par `goBack`), 500 → erreur + « Réessayer », recalcul retardé après M3 sans second squelette. Test unitaire `SkeletonCountCacheTests` (fichier lié dans `HouseFlow.UnitTests`, pas de bUnit : défaut 3, dernier connu, plafond 12, liste vide = 1). Non couvert par l'E2E : 320 / 768 px et le thème sombre (contrôle manuel en preview).

## Recent Changes (2026-12-20) — Le Web n'affiche que les états, l'ordre et les jours de l'API (#514, 2/2 de #512)

Frontend seul : aucun changement d'API (contrat 0.7.0 de #513), aucune migration, aucune donnée personnelle, aucun coût.
- **Supprimés** : `MaintenanceRowItem.Sort` / `NeedsFirstIntervention` / `HasPeriod`, `IntervalRules.HasPeriod`, `Rules/MaintenanceOrder`, `DeviceRow.Sort`, `HouseCard.Sort`, le tri par échéance des tâches de P07, le tri de l'historique de P10 (l'API le renvoie par date décroissante), `StatusRules.ForMaintenance`, les alias de statuts, le choix d'étiquette par comptage (`ToFillCount` / `MaintenancesCount`, compteur de #510) et le calcul de jours par soustraction de dates (`DateFormatter.Relative(due, today, …)`).
- **États** : `DueStatus` couvre les six états de l'API (`Overdue`, `Due`, `Ok`, `ToFill`, `NoPeriod`, `None`) ; `StatusRules.FromApi` ne lit que les valeurs du contrat (inconnue → `null` → `StatusBadge` n'affiche rien) ; `StatusRules.LabelKey` = une étiquette par état (`status.*`, FR « À renseigner », « Sans période », « Aucun entretien » inchangés ; clés `maintenance.toFill`, `maintenance.noPeriod`, `devices.noPeriod`, `devices.noMaintenance`, `houses.noMaintenance` supprimées). `DeviceRow` et `HouseCard` lisent le `status` agrégé : badge + « x/y à jour » pour les trois états à échéance, étiquette neutre sinon.
- **Jours** : `DateFormatter.Relative(daysUntilDue, nextDueDate, …)` ; `AppComponentBase.RelativeDate` / `DueLabel(daysUntilDue, nextDueDate)`. L'aperçu « Prochaine échéance » (M4, P06) utilise le `daysUntilDue` de `POST /maintenances/preview` (son `OrderBy` reste : contrôle de saisie). `DemoData` écrit en dur états, `daysUntilDue`, compteurs et ordre (ADR-004 §4).
- **Tests** : unitaires Web des règles supprimées retirés (`NoPeriodRulesTests`, tris), `FrontendRulesTests` adapté (0, ±1, 60, 61 jours, statut inconnu, une étiquette par état) ; E2E `backend-states-display.spec.ts` (ordre et étiquettes de P07 / P08 / P09, jours 0 et négatif sur P07 et P10).

## Recent Changes (2026-12-20) — États, compteurs, jours restants et ordres calculés par le backend (#513, 1/2 de #512)

Application de l'amendement « Extension #512 » d'ADR-004 : aucune migration, aucune donnée personnelle, aucune ressource Azure. Contrat `info.version` 0.6.2 → **0.7.0** (rupture assumée, ADR-003 : `none` n'est plus l'état d'un entretien).
- **États** (`MaintenanceStatuses`, schéma `MaintenanceStatus`) : un entretien est `overdue`, `pending`, `up_to_date`, `to_fill` (« À renseigner ») ou `no_period` (« Sans période »). Un appareil, une maison, l'accueil (`Dashboard.status`, nouveau) : le pire de `overdue` > `pending` > `up_to_date`, sinon `to_fill`, sinon `no_period`, sinon `none`. `MaintenanceCalculatorService.Classify` (statut + échéance + `daysUntilDue`) et `Summarize` sont la seule source ; `MaintenanceStatusSummary.All` = tous les entretiens.
- **Compteurs** : `overdueCount`, `pendingCount`, `upToDateCount`, `toFillCount` (déjà livré par #510), `noPeriodCount` (nouveau) sur maison, appareil et `Dashboard`. `maintenancesCount` (maison **et** appareil) et `Dashboard.totalCount` comptent désormais **tous** les entretiens ; « x/y à jour » et le score restent calculés sur `upToDate + pending + overdue` (le Web fait la somme : `Dashboard.StatusTotal`, `HouseCard`, `HouseDetailPage`).
- **`daysUntilDue`** (entier, négatif en retard, 0 le jour même, null sans échéance) sur `MaintenanceWithStatus`, `DueDate` et le résultat de `POST /maintenances/preview` (dont le statut est `to_fill` sans échéance, plus `none`), calculé avec le `today` de la requête.
- **Ordres** (`MaintenanceOrdering`, pure, `OrdinalIgnoreCase` puis `Id`) : entretiens d'un appareil (avec échéance, puis `to_fill`, puis `no_period` par dernière intervention décroissante, jamais enregistré en dernier) ; appareils d'une maison et maisons par état agrégé `overdue`, `pending`, `to_fill`, `up_to_date`, `no_period`, `none` puis nom. Appliqué à `GET /houses`, `GET /houses/{id}` (appareils), `GET /houses/{id}/devices`, `GET /devices/{id}` et `/maintenances`, donc aussi aux outils MCP et à l'export (statut).
- **Web** : adaptation minimale (`MaintenanceStatus.ToFill/NoPeriod`, `NoPeriodCount`, `DaysUntilDue`, somme des trois états pour les anneaux et le compteur de navigation) ; les écrans et libellés ne changent pas, les tris du Web restent jusqu'à #514.
- **Tests** : unitaires `MaintenanceClassificationTests`, `MaintenanceOrderingTests` ; intégration `BackendStatesAndOrderTests` (CI).

## Recent Changes (2026-12-20) — « À renseigner » sur la ligne d'appareil et la carte de maison (#510)

- Bug : un appareil dont les entretiens n'ont aucune intervention affichait « Sans période » (P09, desktop) ou « Aucun entretien » (mobile, P08), faute de pouvoir distinguer « À renseigner » de « Sans période ».
- `MaintenanceStatusSummary.ToFill` (compteur à part, `Total`/`Score`/`Status` inchangés) → `toFillCount` (entier, optionnel, 0 par défaut, ajout rétrocompatible) sur `HouseSummary`, `HouseDetail`, `DeviceSummary`, `DeviceDetail` (`specs/openapi.yaml`, contrats régénérés). Il est hors de `maintenancesCount` pour la maison, compris dans celui de l'appareil. Aucune requête en plus, aucune migration.
- `DeviceRow` : sans statut, « À renseigner » si `ToFillCount > 0`, sinon « Sans période » si `MaintenancesCount > 0`, sinon « Aucun entretien » (desktop et mobile). `HouseCard` : « À renseigner » si `ToFillCount > 0`, sinon « Aucun entretien » (une maison qui n'a que du « Sans période » reste sur « Aucun entretien »). Tri inchangé.
- Tests : `MaintenanceCalculatorServiceTests` (`Summarize_*ToFill*`), `NoPeriodTests` (intégration), E2E `maintenance-to-fill.spec.ts`.

## Recent Changes (2026-12-19) — Hangfire : jeton Entra renouvelé et auto-réparation (#504)

- Cause de l'incident (#502) : le bloc Hangfire de `Program.cs` demandait un seul jeton Entra au démarrage et le figeait comme mot de passe de la chaîne de connexion ; à l'expiration, chaque nouvelle connexion de Hangfire échouait jusqu'au redémarrage (EF Core, lui, utilisait un `NpgsqlDataSource` avec `UsePeriodicPasswordProvider`).
- Le `NpgsqlDataSource` est maintenant un singleton partagé (rafraîchissement du jeton toutes les heures, au lieu de 24 h) ; Hangfire s'y branche via `DataSourceConnectionFactory` (`BackgroundJobs/`), plus aucun `GetToken`.
- `HangfireHealthCheck` (singleton, tag `live`, enregistré seulement si `Hangfire:Enabled`) : sain si un serveur Hangfire de cette machine a un heartbeat < 5 min ; ne passe Unhealthy qu'après 10 min sans succès. `/alive` n'évalue que les checks taggés `live` (inchangé hors prod), `/health` les évalue tous.

## Recent Changes (2026-12-19) — Clés Data Protection ASP.NET en base (#503)

- **Problème** : aucune configuration Data Protection, donc des clés dans le système de fichiers du conteneur, perdues à chaque redémarrage ou révision.
- **Code** : `DataProtectionSetup.AddHouseFlowDataProtection` (`src/HouseFlow.API/Extensions`) — `SetApplicationName("HouseFlow")` + `PersistKeysToDbContext<HouseFlowDbContext>()` ; `HouseFlowDbContext` implémente `IDataProtectionKeyContext` (`DataProtectionKeys`), migration additive `AddDataProtectionKeys`, paquet `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` 11.0.0. Ces clés sont exclues de l'audit trail.
- **Décision (ADR-005)** : clés en clair en base (pas de chiffrement Key Vault : coût et dépendance sans gain, rien de durable n'est protégé) ; l'avertissement « No XML encryptor configured » est filtré par un override Serilog à `Error` sur `XmlKeyManager`. La clé de signature OpenIddict n'est pas à traiter : les jetons sont signés avec des clés dérivées de `Jwt:Key` depuis #304.
- **Secrets** : `dbtools/pseudonymize.sql` vide `DataProtectionKeys` et `verify.sql` le contrôle (`PseudonymizationTests`) ; aucune clé de prod dans les dumps ni les previews. Test d'intégration `DataProtectionKeyPersistenceTests` : une valeur protégée par un premier hôte est relue par un second, une seule clé en base.

## Recent Changes (2026-12-19) — M4 : « Autre » = 1 mois en date fixe (#498)
- Web seul, aucun changement d'API, de contrat ni de calcul. Le champ d'ancrage de `MaintenanceModal` suit **l'intervalle en mois**, plus l'entrée de la liste :
  `IntervalRules.AsksDayOnly(months)` (1 → « Jour du mois » seul, sinon sélecteur de date) pilote `NeedsDate`, la bascule `SyncAnchorField()` (appelée après
  `SelectFrequency`, `OnOtherCountChanged`, `OnUnitChanged` ; date → jour garde le jour, jour → date vide) et la réouverture en édition. Avant : « Autre » = 1 mois
  envoyait `anchorMonth` et l'API répondait 400.
- `DuePreview.Invalid` : vrai après un 400 de l'aperçu (faux pour 5xx, hors ligne, nouvelle requête). M4 affiche alors `type-anchor-preview-error`
  (`typeModal.previewInvalid`, FR/EN, texte traduit, pas le message brut de l'API) sous le champ d'ancrage ; 5xx / hors ligne : ligne masquée comme avant.

## Recent Changes (2026-12-19) — Contrôle du contrat d'API en CI et en-tête `HouseFlow-Api-Version` (#425)

Application d'ADR-003 : aucune migration, aucune donnée personnelle, aucune ressource Azure. `info.version` 0.6.1 → **0.6.2** (précision de la description, ajout compatible).
- **Job `API Contract`** (`api-contract`, `.github/workflows/pr.yml`, `PR Checks`) : lit seulement deux fichiers YAML, pas de build. Il compare `specs/openapi.yaml` du premier parent du merge de la PR (la base) à celui de la PR avec `oasdiff` (binaire de release épinglé par version et sha256, variables `OASDIFF_VERSION` / `OASDIFF_SHA256` du job). Un contrat identique passe sans comparer (Dependabot, PR sans contrat).
  - Script `scripts/ci/check-api-contract.sh <base> <pr>`. Les opérations `x-internal: true` sont retirées des deux côtés avant le diff (`yq`, puis les chemins sans opération) : `--filter-extension` d'`oasdiff` laisse un chemin entièrement interne apparaître comme supprimé. Une route publique devenue interne sort donc en suppression (rupture, ADR-003 §4), une interne devenue publique en ajout (compatible).
  - Rupture = niveau `err` de `oasdiff breaking` + `scripts/ci/oasdiff-severity.txt` (code d'erreur retiré, valeur d'enum ajoutée en réponse). Base en `0.y.z` : rupture ⇒ MAJOR ou MINOR en hausse (pas de dépréciation). Base ≥ `1.0.0` : rupture ⇒ MAJOR en hausse. Une version qui baisse est refusée. Sans montée requise : échec, chaque rupture listée (opération, id du check, texte) et la version attendue. Avec : succès, ruptures acceptées dans `GITHUB_STEP_SUMMARY`. Changement compatible sans montée : succès, avec la note « contract change without version bump ».
  - Preuve : `scripts/ci/test-check-api-contract.sh` (première étape du job) sur les contrats minimaux de `scripts/ci/testdata/api-contract/`. Les valeurs du champ `code` de `ProblemDetails` ne sont qu'un texte de description : non détectables, à revoir au passage en `1.0.0`.
  - Lire un échec : ajouter la version indiquée dans le message à `info.version` (0.y.z : MINOR + 1, remis à 0 le PATCH ; ≥ 1.0.0 : MAJOR + 1) ; changer aussi `ApiContract.Version`.
- **En-tête** : `ApiVersionHeaderMiddleware` (`src/HouseFlow.API/Middleware/`), enregistré avant `UseHouseFlowHttpEdge`, pose `HouseFlow-Api-Version` via `Response.OnStarting` sur tout chemin sous `/api/v1` (erreurs, 429, réponses vidées par un gestionnaire d'exception). Source unique : `ApiContract.Version` ; `ApiVersionHeaderTests` échoue si elle diffère de `info.version`. `/connect`, `/.well-known`, `/mcp`, `/health` : pas d'en-tête.
- **Tests** : `ApiKeySecurityContractTests` — `x-internal: true` ⇔ pas de `ApiKeyAuth` ; `ApiVersionHeaderTests` (unitaires, hôte en processus) ; `ApiConsistencyTests` (intégration, CI) : en-tête sur un 200 et un 401. Comparaison du document généré au contrat : #494.

## Recent Changes (2026-12-19) — M4 : pas de « Prochaine échéance » après la dernière intervention (#492)
- Web seul, aucun changement d'API ni de calcul. `MaintenanceModal.ShowsFirstDue` = `!_none && Fixed && (!IsEdit || Item is { IntervalMonths: null, LastInterventionDate: null })` :
  en « Après la dernière intervention » (aucune intervention, donc aucune échéance) la ligne `type-next-due-region`, son squelette et l'appel `POST /maintenances/preview`
  disparaissent ; en « À date fixe » ils restent. `NextDueLabel()` ne renvoie plus « À renseigner » (clé `maintenance.toFill` conservée : badge de `MaintenanceRow`, P06).
- P06 (échéancier global, « À renseigner » pour un équipement sans date) hors périmètre, inchangé. E2E `maintenance.spec.ts` / `maintenance-no-period.spec.ts` réécrits ; `specs/ux/README.md` (M4, squelette) mis à jour.

## Recent Changes (2026-12-19) — « Ajouter une intervention » remplace « C'est fait » (#489)
- Web seul, aucun changement de contrat (seuls trois textes de `specs/openapi.yaml` changent). Le bouton de ligne C3 (`data-testid="add-intervention"`,
  anciennement `mark-done`) ouvre M3 (`MaintenanceActions.OpenRecordCreate`) ; plus d'enregistrement en un tap, plus de toast « Annuler » / « Ajouter des détails »
  (`MarkDoneAsync`, `UndoRecordAsync` supprimés), plus de menu ⋯ sur P07 ni d'item « Fait à une autre date… ». Libellé court « Intervention » sous 640 px.
- M3 en création : `_date = ClientDate.Today` (modifiable, obligatoire, jamais future). Après enregistrement : toast `toast.interventionRecorded` (« Prochain : … » conservé), sans action.
- i18n : `maintenance.addIntervention` / `addInterventionShort`, `toast.interventionRecorded` ; supprimées : `maintenance.done`, `doneOtherDate`, `toast.addDetails`, `retry`, `recordedName`.
- Le locataire (`canLogInterventions`) garde le bouton ; le lecteur n'en a pas.

## Recent Changes (2026-12-19) — Squelette sur « Prochaine échéance » pendant l'aperçu (#488)

- Frontend seul, aucun changement d'API ni de calcul. `DuePreview.Loading` (inchangé) pilote le rendu : le libellé reste, un `Skeleton Inline="true"` (`span` `inline-block`, 7 rem) remplace la valeur ; l'ancienne valeur grisée (`opacity-60`) disparaît.
- M4 (`MaintenanceModal`) : clé `typeModal.nextDueLabel` (FR/EN) ; `type-next-due` porte `data-loading`. P06 (`SetupDevices`) : `setup-preview-due` affiche le squelette de chaque ligne pendant l'appel groupé. En erreur ou hors ligne : aucune ligne. `specs/ux/README.md` (C6) décrit l'état.
- E2E : `maintenance.spec.ts` et `registration-flow.spec.ts` retardent la réponse avec `page.route` et vérifient squelette, `aria-busy`, absence de décalage de hauteur.

## Recent Changes (2026-12-18) — P07 : section « À renseigner (n) » (#481)

- `GET /dashboard` gagne `toFill` (`DashboardDto.ToFill`, dernier paramètre) : les entretiens `NeedsFirstIntervention` (période, `AfterLastTime`,
  aucune intervention), triés maison, appareil, nom (insensible à la casse). Même `DueDate` que `tasks`, avec `nextDueDate` nulle et
  `status` `none` (seulement dans ce tableau) ; droits R5 (`canLogInterventions`, `capabilities`) identiques aux autres lignes.
- Tous les compteurs (`toHandleCount`, `overdueCount`, `pendingCount`, `upToDateCount`, `totalCount`, `nextTask`), `tasks` et
  `GET /due-dates` sont inchangés : `MaintenanceService.GetAllTasksAsync` renvoie `(Tasks, ToFill)` à partir de la même requête SQL.
  « Sans période » et « À date fixe » sans intervention (qui a une échéance) n'y figurent pas.
- Web : `Dashboard.razor` rend la section (titre `<h2>` « À renseigner ({count}) », clé i18n `dashboard.groupToFill`) sous les groupes à
  traiter, masquée si vide ; lignes `MaintenanceRow` (contexte Dashboard), « Ajouter une intervention » et rechargement existants. Aucune règle de date côté Web.
- Tests : `MaintenanceToFillTests` (unitaires), `Dashboard_ToFill_FollowsRole_AndIsInvisibleToOtherUsers` (intégration), E2E `dashboard.spec.ts`.
- Aucune donnée personnelle nouvelle, pas de migration.

## Recent Changes (2026-12-18) — Plus de date devinée : « À renseigner » (#478)

Décision de BarbeRouss : « On ne doit pas essayer de deviner une date. » Le délai de grâce de 30 jours, « Je ne sais pas », « Plus ancien »,
« Mois précis » (et la note « Date approximative (mois) ») disparaissent. API en pré-lancement (ADR-003) : rupture assumée, contrat **0.6.0**.
- **Règles** : sans période, rien ne change. « Après la dernière fois » **sans intervention** : pas d'échéance (`nextDueDate` nul, statut `none`),
  état neutre **« À renseigner »** (hors compteurs, totaux, score, `/due-dates`, accueil). « À date fixe » **sans intervention** : première date de la grille
  à partir d'aujourd'hui (`MaintenanceSchedule.FirstOccurrenceOnOrAfter(today)`, aujourd'hui inclus) ; une date de référence passée ne fait que fixer la grille.
  Avec intervention : inchangé (la plus proche est couverte, pas de rattrapage).
- **Backend** : `Maintenance.BaselineDueDate`, `MaintenanceSnapshot.BaselineDueDate`, `NoHistoryBaseline`, `UnknownHistoryDelayDays`, `NoHistoryDue`,
  `ApplyLastIntervention`, schéma `LastIntervention` supprimés. `MaintenanceSnapshot.NeedsFirstIntervention` / `HasDueDate`; `CalculateNextDueDate` renvoie
  `DateOnly?`; `Summarize` / `MostUrgent` / `GetAllTasksAsync` ignorent les entretiens sans échéance. `CreateMaintenanceRequest` / corps `maintenance` d'un appareil /
  `MaintenancePreviewItem` : `lastInterventionDate` (date, facultatif; entre 1900 et `today`, 400 sinon, 400 sans période) à la place de `lastIntervention`;
  `UpdateMaintenanceRequest` perd `lastIntervention`; `MaintenancePreviewResult.nextDueDate` nullable (statut `none`). Migration `DropBaselineDueDate`
  (sans transformation : un entretien « après la dernière fois » sans intervention devient « À renseigner », les interventions existantes restent).
  `DemoDataSeeder` n'a plus besoin du calculateur; « Nettoyage des filtres » est « À renseigner ».
- **Web** : `MaintenanceRowItem.NeedsFirstIntervention` (période + pas d'échéance) → badge neutre « À renseigner » (`maintenance.toFill`, EN « To fill in »)
  à la place du statut et de l'échéance; M4 et P06 affichent « À renseigner » quand l'aperçu API renvoie null. P06 : `LastInterventionPicker` devient un champ date
  facultatif (`setup-last-{id}-date`), `LastInterventionChoice` → `LastInterventionDate` (bornes). Clés i18n `lastIntervention.unknown|precise|chooseDate` supprimées.
- **Docs** : `specs/requirements.md` (glossaire, Jamais réalisé, Statuts), `specs/ux/README.md`, registre RGPD 1.18 (colonne supprimée, aucune nouvelle donnée).
- **Tests** : unitaires (`MaintenanceCalculatorServiceTests`, `MaintenanceFixedDateScheduleTests`, `MaintenanceNoPeriodTests`, `MaintenancePreviewTests`, `DemoDataSeederTests`,
  `LastInterventionDateTests`), intégration (`DueDatesTests`, `MaintenancePreviewTests`, `NoPeriodTests`, `DevicesTests`, `ScoresTests`…), E2E (`maintenance-to-fill.spec.ts`).

## Recent Changes (2026-12-18) — Textes légaux : « intervention » pour ce qui a été réalisé (#468)

- **Décision de BarbeRouss** : faire maintenant, avec ré-acceptation forcée. Les Conditions et la politique de confidentialité (FR/EN)
  disent « historique des interventions », « enregistrer une intervention » (libellé du droit locataire `canLogInterventions`),
  « enregistrement d'intervention » ; « entretien » / « maintenance » ne désigne plus que la tâche récurrente. Aucune autre modification
  de sens.
- **Version 2026-12-18** : `GdprPolicy.CurrentPolicyVersion` (Application) et `LegalConstants.PolicyVersion` (Web) relevées ensemble ;
  chaque compte ré-accepte une fois (mécanisme `consentRequired` existant, rien à changer dans le code). Nouvelle ligne d'historique en
  bas des deux pages. Fiches RGPD de `UserAccountService` (export) alignées.
- **RGPD** : registre v1.17 (ligne d'historique), `data-retention-policy.md` et modèle d'avis de violation alignés ; aucune nouvelle
  donnée, finalité, destinataire ni durée (`subprocessors.md`, `DataRetentionJob` inchangés). Glossaire de `specs/requirements.md` : les
  pages légales n'en sont plus exclues.
- **E2E** : `gdpr-consent-legal.spec.ts` lit la version dans `GdprPolicy.cs` (plus de date codée en dur ; `POLICY_VERSION` l'emporte).

## Recent Changes (2026-12-18) — Seul le backend calcule les échéances (#479)

- **Décision de BarbeRouss** : « Seul le backend doit calculer les échéances, ça me paraît une évidence ». **Règle** : le backend seul calcule les dates d'échéance, les statuts, la grille « À date fixe », l'ancrage et la fenêtre « à faire » (`MaintenanceSchedule`, `MaintenanceCalculatorService`) ; le frontend les affiche et les met en forme. ADR : `docs/architecture/adr-004-backend-computes-due-dates.md`.
- **API** (contrat OpenAPI 0.5.0, ajouts compatibles) : `POST /api/v1/maintenances/preview?today=` (`MaintenancePreviewRequest` : 1 à 50 `items` `{ intervalMonths (obligatoire), scheduleMode?, anchorDay?, anchorMonth?, anchorYear?, lastIntervention? }` → `{ items: [{ nextDueDate, status }] }` dans le même ordre ; sans écriture ni lecture en base ; 400 comme la création, 401 sans authentification ; « Sans période » = pas d'aperçu). `POST /maintenances/{id}/interventions` répond `InterventionCreated` = `Intervention` + `maintenanceNextDueDate` (null sans période).
- **Application** : `MaintenanceFactory.Preview(item, calculator)` passe par `Create` (validation, `NormalizeAnchorYear`, `ApplyLastIntervention`) puis le calculateur : aperçu et création ne peuvent pas diverger. Correction : « Je ne sais pas » prend `calculator.Today` (jour de l'appelant), plus le jour UTC du serveur. `MaintenanceService.PreviewMaintenances` ; `CreateInterventionAsync` renvoie `InterventionCreatedDto` (échéance relue comme les lectures). `MaintenancePreviewResultDto` / `...ResponseDto` sont écrits à la main (l'enum généré se sérialiserait `Up_to_date`) ; la requête est l'alias du type généré (`ContractAliases.cs`).
- **Web** : supprimés `Rules/InitialDueRules`, `IntervalRules.NextDue` / `FirstOccurrenceOnOrAfter` / grille / `UsesAnchorYear`, `StatusRules.Compute` / `WindowDays` / `DueSoonWindowRatio` / `MostUrgent`, le repli de calcul de `ForMaintenance`, `MaintenanceRowItem.NextDueAfter`. `DuePreview` (debounce 300 ms, annulation, réponse périmée ignorée, valeur précédente atténuée + `aria-busy` pendant l'appel, aucun aperçu en erreur / hors ligne) alimente M4 (`type-next-due-region`, `aria-live="polite"`) et P06 (une requête pour toutes les cartes, ligne sans date tant qu'il n'y a pas de réponse ; couleur d'après le `status` reçu). Le toast C5 « Prochain : … » lit `maintenanceNextDueDate`. `ToAnchor` envoie toujours l'année (le backend l'ignore si la grille n'en a pas besoin). `ToDate` : année enregistrée, sinon année courante — **changement visible mineur** : pour 3 / 6 / 12 mois, le sélecteur montre l'ancre (« 1er janvier 2026 ») au lieu de la prochaine occurrence. `DemoData` écrit ses statuts en dur (aperçu public sans API).
- **Tests** : unitaires backend `MaintenancePreviewTests` (aperçu = création, validation, `today` de l'appelant, sérialisation), `DuePreviewTests` ; les cas de calcul du Web (`InitialDueRulesTests`, `NextDue` / grille / `Compute` de `FrontendRulesTests`) supprimés — déjà couverts par `MaintenanceCalculatorServiceTests`, `MaintenanceFixedDateScheduleTests`, `MaintenanceNoPeriodTests` ; intégration `MaintenancePreviewTests` (contrat aperçu / création, 400, 401, `maintenanceNextDueDate`) ; E2E : aperçu appelé, aria-live, route d'aperçu en échec → pas d'aperçu et enregistrement possible ; les matchers de réponse POST des E2E visent `/devices/{id}/maintenances`.
- RGPD : aucune donnée personnelle nouvelle, registre inchangé.

## Recent Changes (2026-12-18) — Dates sans fuseau, « aujourd'hui » vient du navigateur (#480)

- **Décision de BarbeRouss** : « On passe en UTC partout. On considère les dates comme un état sans fuseau ». Une date d'échéance,
  d'intervention ou d'installation est un **jour de calendrier** : `DateOnly` (`Intervention.Date`, `Maintenance.BaselineDueDate`,
  `Device.InstallDate`, `MaintenanceSnapshot`, `MaintenanceSchedule`, les DTO), colonne `date`, `format: date` (`yyyy-MM-dd`) dans
  l'API. Les instants (`CreatedAt`…) restent des `DateTime` UTC. `ParisClock` (Application et Web) et `NotInFutureAttribute` sont
  supprimés : aucune conversion de fuseau.
- **`today`** : paramètre de requête facultatif (`components/parameters/today` de `specs/openapi.yaml`, `format: date`) sur
  `getHouses`, `getHouse`, `getDevices`, `createDevice`, `getDevice`, `getMaintenances`, `createMaintenance`, `updateMaintenance`,
  `createIntervention`, `updateIntervention`, `getDashboard`, `getDueDates`, `exportMyData`. Le navigateur envoie sa date locale
  (`ClientDate.WithToday`, un seul helper dans `ApiService`) ; sans valeur (clé API, MCP, jobs, graine de la démo) l'API prend le jour UTC
  du `TimeProvider`. Illisible ou à plus de 2 jours du jour UTC (`BusinessDates.MaxSkewDays`) : 400 `validation_failed`. Une seule valeur par
  requête, lue à la demande : `IBusinessDate` ← `RequestBusinessDate` (scoped). Les outils MCP de statut et d'écriture (`list_houses`,
  `get_house`, `list_devices`, `get_device`, `list_due_dates`, `log_intervention`, `update_intervention`) ont un argument `today` (`Use`).
- **Rupture du contrat assumée** (ADR-003, pré-lancement) : `info.version` 0.3.0 → **0.4.0** ; `nswag-*.json` : `dateType = System.DateOnly` ;
  les requêtes refusent désormais `yyyy-MM-ddT00:00:00Z` (ISO date seule).
- **Migration `ConvertBusinessDatesToDate`** : `Interventions.Date`, `Maintenances.BaselineDueDate`, `Devices.InstallDate` passent de
  `timestamp with time zone` à `date`, en SQL explicite `USING (col AT TIME ZONE 'UTC')::date` : aucun jour ne change (valeurs à minuit
  UTC). `Down` redonne le minuit UTC. Test : `ConvertBusinessDatesToDateMigrationTests` (session en `Pacific/Auckland`).
- **Frontend** : `Rules/ClientDate.cs` (date locale du navigateur lue à chaque appel : une page ouverte à minuit suit le jour) remplace
  `ParisClock` ; `DateFormatter.ParseDate` lit la partie date, sans conversion.
- **Export** : le nom du fichier porte le `today` de l'appelant (sinon le jour UTC) ; un `today` refusé ne consomme pas le quota horaire.
- **Tests** : `BusinessDatesTests`, `InterventionDateTests` (unitaires, dont changement d'heure d'été / d'hiver et minuit de l'appelant),
  `BusinessDateTests` (intégration), `McpServerTests` (`today`).

## Recent Changes (2026-12-18) — Un seul intervalle : `IntervalMonths` (#477)

Avant l'ouverture publique de l'API : l'intervalle d'un entretien n'est plus réparti sur `Periodicity` (enum entier), `CustomMonths` et `CustomDays`, mais sur **une colonne** `Maintenances.IntervalMonths` (`int?`, 1–120, `Maintenance.MaxIntervalMonths`; `null` = « Sans période »).

- **Contrat** (`info.version` 0.2.0 → **0.3.0**, rupture assumée, ADR-003 phase de pré-lancement) : le schéma `Periodicity` et les champs `periodicity` / `customDays` / `customMonths` disparaissent, remplacés par `intervalMonths` (entier nullable) dans les requêtes et les réponses (`Maintenance`, `MaintenanceWithStatus`, `DueDate`, création / mise à jour, `CreateDeviceRequest.maintenance`, export RGPD JSON et colonne CSV). **Mise à jour partielle** : `intervalMonths` absent = inchangé, `null` explicite = « Sans période » (`Application/Common/Optional.cs`, `Optional<int?>` : un `int?` ne distingue pas les deux). Hors de 1–120 : 400.
- **Domaine** : `MaintenanceSchedule(int? IntervalMonths, ScheduleMode, AnchorDay, AnchorMonth, AnchorYear)` ne calcule qu'en mois (`AddMonths`), toute arithmétique en jours est supprimée. Date fixe : `anchorDay` requis, `anchorMonth` requis si l'intervalle > 1 (refusé à 1), `anchorYear` requis **ssi `12 % intervalle != 0`** ; une année inutile (12 est un multiple de l'intervalle) est ignorée et non enregistrée (`MaintenanceSchedule.NormalizeAnchorYear`, création et mise à jour) au lieu d'être refusée. Mode « Après la dernière fois » : toute ancre reste refusée.
- **Migration** `20261218161612_ReplacePeriodicityWithIntervalMonths` (écrite à la main : le scaffold supprime sans convertir) : `Monthly` 1, `Quarterly` 3, `Semestrial` 6, `Annual` 12, `Biennial` 24, `None` null, `Custom` + `CustomMonths` n → n, `Custom` + `CustomDays` d → `max(1, round(d / 30.44))` (plafonné à 120) ; `AnchorYear` mis à null quand 12 est un multiple de l'intervalle (mêmes échéances) et `AnchorMonth` à 1 mois ; le nombre de lignes `CustomDays` converties est émis en `RAISE WARNING` (nombre seulement). `Down` : au mieux, les jours ne sont pas restaurés. Test d'intégration : `Migrations/ReplacePeriodicityWithIntervalMonthsMigrationTests`.
- **Web** : `Rules/PeriodicityRules` → `Rules/IntervalRules` (présentation pure `int?` ↔ fréquence : `IsPreset`, `Words`, `FixedDateLabel`, grille de date fixe) ; `MaintenanceRowItem.IntervalMonths`, `MaintenanceModal` (la clé de l'ancre enregistrée est désormais l'intervalle en mois), `DeviceCatalog.Entry.MaintenanceRequest`, `DemoData`. Rendu inchangé pour l'utilisateur ; clé i18n `maintenance.everyDays` retirée.
- **MCP** : les outils exposent `intervalMonths` via les DTO. **Export** : colonne CSV `intervalMonths` à la place de `periodicity`, `customDays`, `customMonths`.
- **RGPD** : aucune nouvelle donnée ; `docs/gdpr/processing-register.md` en 1.16 (fiche TR-02), politique de confidentialité inchangée.

## Recent Changes (2026-12-18) — M4 variante B : une phrase à compléter, deux boutons (#471)

Variante B de la refonte du formulaire d'entretien (variante A : #470), à comparer sur les previews ; la PR reste en brouillon jusqu'au choix de BarbeRouss. Front seul : aucun changement d'API ni de modèle.

- `MaintenanceModal.razor` : Nom, puis une phrase faite de deux `<select>` natifs (`type-freq` : « Tous les 1 an », … « Autre… », « Sans période » ; `type-mode` : « après la dernière intervention » / « à date fixe », masqué pour « Sans période »), « Tous les [n] [mois|ans] » et l'ancrage sous la phrase, puis la phrase relue en date fixe (`type-fixed-summary`), « Prochaine échéance » sur une ligne et le lien « + Ajouter un mémo » (`type-memo-add`). Plus de phrases d'aide ni de cartes de planification ; le mémo et son avertissement n'existent que dépliés (d'emblée en modification si l'entretien a un mémo).
- Plus de « Dernière intervention » dans M4 (`LastInterventionPicker` reste dans P06) : `LastIntervention` n'est plus envoyé, l'API applique « Je ne sais pas » (création + 30 jours, ou première occurrence de la grille). En modification aussi (un entretien « Sans période » qui reçoit une période).
- Pied de M4 en création : `type-save` (« Ajouter l'entretien ») et `type-save-intervention` (« … et encoder une intervention »), via les paramètres `SecondaryLabel` / `SecondaryTestId` / `OnSecondary` / `SecondaryBusy` de `Modal.razor`. `OnSaved` devient `EventCallback<MaintenanceModal.TypeSaved>` (`Created`, `Maintenance`, `LogIntervention`) ; `MaintenanceActions.OnTypeSaved` ouvre M3 pour l'entretien créé (annuler M3 laisse l'entretien).
- i18n `typeModal.*` : `everyMonths`, `everyYears`, `fixedSummary`, `fixedSummaryDay`, `phraseLabel`, `memoAdd`, `addAndLog` ; retraits des clés d'aide et des libellés courts des segments.
- E2E : `type-freq-*` / `type-mode-*` (boutons radio) deviennent `type-freq` / `type-mode` (`selectOption`) ; tests ajoutés pour les deux boutons et le mémo.

## Recent Changes (2026-12-18) — Langage commun : Maintenance / Intervention / DueDate dans le code, la base et l'API (#465)

- Renommage mécanique (aucune logique modifiée), glossaire de référence dans `specs/requirements.md` (colonne « Code, base et API ») :
  - entités `MaintenanceType` → `Maintenance` (`DbSet Maintenances`), `MaintenanceInstance` → `Intervention` (`DbSet Interventions`), `Intervention.MaintenanceTypeId` → `MaintenanceId`, `Device.Maintenances`, `Maintenance.Interventions`, `HouseMember.CanLogMaintenance` → `CanLogInterventions` ;
  - services : `MaintenanceService` garde son nom ; `LogMaintenanceAsync` → `CreateInterventionAsync`, `UpdateMaintenanceInstanceAsync` → `UpdateInterventionAsync`, `GetUpcomingTasksAsync` → `GetDueDatesAsync`, `GetDeviceMaintenanceHistoryAsync` → `GetDeviceInterventionsAsync` ;
  - contrat (`info.version` **0.2.0**, l'état précédent valait 0.1.0) : `/devices/{deviceId}/maintenances`, `/maintenances/{maintenanceId}`, `/maintenances/{maintenanceId}/interventions`, `/interventions/{interventionId}`, `/devices/{deviceId}/interventions`, `/due-dates` ; schémas `Maintenance`, `MaintenanceWithStatus`, `Intervention`, `InterventionsResponse` (`interventions`), `DueDate`, `DueDatesResponse` (`dueDates`), `CreateInterventionRequest`, `UpdateInterventionRequest` ; champs `maintenanceId`, `maintenanceName`, `lastIntervention`, `lastInterventionDate`, `canLogInterventions`, `maintenancesCount`, `interventionCount` (fiche appareil), `CreateDeviceRequest.maintenance`. Les anciennes routes ont disparu, sans alias (phase de pré-lancement, ADR-003 § 2 bis) ;
  - MCP : `list_upcoming_tasks` → **`list_due_dates`** (réponse `dueDates`), argument `maintenanceTypeId` → `maintenanceId`. Après le déploiement : ouvrir une nouvelle conversation Claude (reconnecter le connecteur si `list_due_dates` n'apparaît pas) et refaire les réglages par outil de l'ancien `list_upcoming_tasks` ;
  - export RGPD : catégories `maintenances` et `interventions` (CSV `maintenances.csv`, `interventions.csv`, sections JSON du même nom).
- Migration `RenameMaintenanceVocabulary` écrite à la main : `RenameTable`, `RenameColumn`, `RenameIndex` et `RENAME CONSTRAINT` (le scaffolding EF aurait fait un drop + create). Aucune copie, mêmes ids. Test d'intégration `RenameMaintenanceVocabularyMigrationTests` (base au niveau `20261211142542_AddMaintenanceTypeAnchorYear` avec des données, migrée jusqu'au bout).
- `dbtools/pseudonymize.sql`, `verify.sql`, `dbtools/dbtools` et `docs/security/backup-restore-drill.md` suivent les nouveaux noms de tables. Registre RGPD (version 1.15) : renommage seul.
- Inchangés : clés i18n, `data-testid`, noms d'événements PostHog, `MaintenanceStatus`, `nextDueDate`.

## Recent Changes (2026-12-18) — Vocabulaire : entretien / intervention / échéance (#462)

- Glossaire en tête de `specs/requirements.md` : **entretien** (EN *maintenance*) = la tâche récurrente, **intervention** = une réalisation enregistrée, **échéance** (EN *due date*) = la date où l'entretien doit être refait. Plus de « dernier entretien » / « prochain entretien » dans l'interface.
- Textes seulement : routes, champs et schémas OpenAPI (`LastIntervention`, `lastIntervention`, `interventions`), clés i18n (`lastIntervention.*`…) et `data-testid` inchangés.
- `fr.json` / `en.json` : « Dernière intervention » (`lastIntervention.label` / `.date`), « Prochaine échéance : … » (`toast.nextDue`, `typeModal.nextDue`), « Intervention enregistrée : {name} » (`toast.recordedName`), historique vide « Aucune intervention enregistrée », rôles / invitations (« enregistrer des interventions »), configuration initiale (« Vos prochaines échéances »), page publique du connecteur Claude. EN : « Add maintenance », « Maintenance » (fiche appareil).
- API : descriptions de `specs/openapi.yaml` (+ `*.g.cs` régénérés), outils MCP (`HouseFlowTools`), en-tête du CSV d'export, messages d'erreur (« Last intervention … », « Intervention date cannot be in the future »).
- Hors périmètre : pages légales (`Features/Legal/`, ex. `TermsContentFr` « historique des entretiens réalisés » : à relever avec une nouvelle version de politique), fiches RGPD de `UserAccountService`.

## Recent Changes (2026-12-18) — Créer un appareil ne crée plus d'entretien : entretien suggéré sur P10 (#461)

- Frontend seul, aucun changement de contrat ni de migration : `CreateDeviceRequest.maintenance` reste accepté (P06, API, MCP), M2 ne l'envoie plus.
- `DeviceModal` (M2) : plus de « Dernière intervention » ni d'échéance prévisionnelle (clés i18n `devices.lastOf` / `devices.nextDue` retirées).
- `DeviceDetailPage` (P10), état vide `types-empty` : carte `maintenance-suggestion` (`suggestion-name`, `suggestion-frequency`, `suggestion-add`) calculée localement avec `DeviceCatalog.Find(device.Type)`, seulement si `capabilities.canEditDevices` ; « Autre », types legacy et lecteurs : état vide habituel. « Ajouter un entretien » (`add-maintenance-type`) reste, en bouton secondaire quand une suggestion est affichée.
- `MaintenanceActions.OpenTypeCreate(deviceId, deviceName, suggestion)` → `MaintenanceModal.Suggestion` (nom, fréquence préremplis, « Après la dernière fois » ; rien n'est créé avant « Ajouter »).
- E2E : `device-suggestion.spec.ts` ; `device-management.spec.ts` et `house-page.ts` n'utilisent plus « Dernière intervention » dans M2.

## Recent Changes (2026-12-18) — « À date fixe » : un sélecteur de date (#463)

- Frontend seul : aucun changement d'API, de domaine ni de migration. `specs/openapi.yaml` inchangé (`anchorDay`, `anchorMonth`, `anchorYear` existent déjà).
- `MaintenanceModal` : 1 mois → champ « Jour du mois » seul ; 3 mois, 6 mois, 1 an, 2 ans, Autre → un `<input type="date">` (`type-anchor-date`, vide au départ,
  `min` 2000-01-01, `max` aujourd'hui + 10 ans, erreur « Choisissez la date »). Les champs mois et année (`type-anchor-month`, `type-anchor-year`) et le défaut
  `NextOccurrenceYear` sont supprimés (clés i18n `typeModal.anchorMonth`, `anchorYear*`, `anchorDayMonth` retirées ; `anchorDate`, `anchorDateRequired`, `anchorDateRange` ajoutées).
- `IntervalRules.ToAnchor(date, months)` : 3/6/12 mois → (jour, mois) ; 2 ans / Autre (12 non multiple de l'intervalle) → (jour, mois, année). `ToDate(...)` : à l'édition, prochaine occurrence de la
  grille (3/6/12 mois) ou date de référence enregistrée (2 ans / Autre, 29/02 ramené au 28/02 en année non bissextile).
- Piège : à l'édition, la date affichée peut être ramenée (grille au 31 affichée au 30). Tant que le champ n'est pas modifié (et que la fréquence est la même), l'ancrage
  enregistré est renvoyé tel quel, jamais recalculé depuis la date affichée.
- Changement de fréquence en « À date fixe » : la date est gardée ; de 1 mois vers les autres elle est vide, vers 1 mois le jour de la date est repris.
- Tests : unitaires `FrontendRulesTests` (`ToAnchor` / `ToDate`, aller-retour, équivalence d'échéance), E2E `maintenance.spec.ts` (sélecteur, 2 ans, 1 an, édition qui rouvre la date, ancrage au 31 conservé).

## Recent Changes (2026-12-15) — « Dernier entretien » : « Je ne sais pas » ou « Date précise » (#459)

Aucune migration, ressource Azure ni donnée nouvelle (une date d'entretien, déjà collectée) : pas d'impact RGPD.
- **API** (`specs/openapi.yaml`, schéma `LastIntervention`) : `kind` accepte `Date` (+ champ `date`, `format: date`, `yyyy-MM-dd`). `MaintenanceFactory.ApplyLastIntervention` crée
  un `Intervention` à la date exacte, **sans note**, `BaselineDueDate = null` (`ExactDate` : obligatoire, ≥ 1900-01-01, ≤ `calculator.Today` (the caller's `today`), sinon `InvalidOperationException` → 400).
  `Month` et `Older` restent acceptés (clients existants, MCP) mais ne sont plus proposés par l'interface, non dépréciés (ajout en requête = rétrocompatible, ADR-003). `date` est ignoré pour
  les autres kinds ; `Date` en période « Aucune » → 400 (`EnsureNoLastInterventionChoice`). Le constructeur généré de `LastIntervention` devient `(date, kind, month, year)`.
- **Web** : `LastInterventionPicker` = `radiogroup` de 2 choix (`{TestId}-unknown`, `-date-choice`) + `<input type="date">` (`{TestId}-date`, `aria-label` « Date de la dernière intervention », 44 px, `min` 1900, `max` aujourd'hui Paris),
  vide à l'affichage, oublié au retour sur « Je ne sais pas ». Indice/erreur `{TestId}-hint` : `lastIntervention.chooseDate` / `dateFuture` / `dateTooOld`. Paramètre `SelectClass` renommé `InputClass`.
  `LastInterventionChoice(Kind, DateOnly? Date)` : `OnDate()`, `ErrorKey(today)`, `IsComplete(today)` (méthodes : le « aujourd'hui » vient de `ClientDate`). `InitialDueRules.FirstDue` / `FirstDueFixedDate` prennent
  `(kind, DateOnly? lastDate, …)` ; « Prochain : … » = date exacte + période (ou prochaine occurrence de la grille). Clés i18n `lastIntervention.older|month|year|chooseMonth|chooseYear` supprimées.
- Tests : unitaires (`LastInterventionChoiceTests`, `InitialDueRulesTests`, `FrontendRulesTests`, `MaintenanceNoPeriodTests`), intégration (`DueDatesTests`, `DevicesTests`, `NoPeriodTests`), E2E adaptés
  (`maintenance`, `device-management`, `registration-flow`, `house-page.ts`, `setup-page.ts`, `maintenance-seed.ts` : `isoDaysAhead`). Les graines d'API des E2E (`monthsAgo`) gardent `Month` : le contrat reste accepté.
- Docs : `specs/requirements.md` (« Jamais réalisé »), `specs/ux/README.md` (P06, M2, M4), `specs/ux/spec-refonte-v2.html`. Les maquettes bundlées `ecrans-houseflow.html` / `popups-houseflow.html` ne sont pas régénérées : le README fait foi.

## Recent Changes (2026-12-14) — Politique de versionnement de l'API (#424)

Docs et contrat seulement : aucun changement de comportement de l'API, aucune migration, aucune donnée personnelle nouvelle. `info.version` reste `1.0.0`.
- `docs/architecture/adr-003-api-versioning.md` : ce qui casse le contrat (liste `oasdiff breaking` + valeur d'enum ajoutée en réponse + code d'erreur changé ou retiré), SemVer sur `info.version`, cycle `deprecated: true` + `Sunset`, durées (12 mois par majeure, 6 mois par route/champ), critère public/interne, contrat avec Home Assistant (en-tête `HouseFlow-Api-Version`, réalisé par #425/#426), « les clients ignorent les champs inconnus ».
- `specs/openapi.yaml` : section « Versionnement » dans `info.description` ; `x-internal: true` au niveau de l'opération sur les 21 opérations sans `ApiKeyAuth` (anonymes ou JWT seul : `/auth/register|login|refresh`, `GET /invitations/{token}`, `/users/api-keys*`, `/oauth/*`, `/users/me*`, `/admin/*`). Les autres, y compris `/auth/logout|revoke` et les invitations authentifiées, sont publiques.
- Un test (#425) peut rapprocher ces marqueurs de `security` ; `tools/HouseFlow.ApiDocs` sélectionne déjà ses opérations par `ApiKeyAuth`, donc inchangé.

## Recent Changes (2026-12-12) — PostHog : paramètres de campagne `utm_*` conservés (#449)
- **Frontend seul** (`wwwroot/js/analytics.js`) : `cleanUrl()` garde uniquement `utm_source|medium|campaign|term|content` (liste blanche), valeurs
  tronquées à 100 caractères, supprimées si elles contiennent un `@` (`sanitizeUtm`). Fragment et autres paramètres toujours supprimés ; jeton
  `/invitations/{token}` toujours remplacé. `cleanProperties` applique le même filtre aux propriétés `utm_*`, `$initial_utm_*`,
  `$session_entry_utm_*` calculées par posthog-js, et supprime les identifiants de clic (`gclid`, `fbclid`, `msclkid`…).
- **RGPD** : registre v1.12 (TR-10), `subprocessors.md` v1.3 (DPA signé le 2026-12-12, « Discard client IP data » activé), précision de la
  politique FR/EN sans changement de version (`GdprPolicy.CurrentPolicyVersion` inchangé : pas de nouvelle finalité ni destinataire).
- **Tests** : E2E `analytics-consent.spec.ts` appelle `before_send` sur des événements construits à la main.

## Recent Changes (2026-12-12) — Mesure d'usage du serveur MCP, PostHog côté serveur (#451)

- **Un seul point d'interception** : `McpUsageAnalytics` (`HouseFlow.API/Mcp`) est un *call-tool filter* du SDK MCP, enregistré par
  `McpSetup.WithHouseFlowRequestFilters()` **avant** `WithArgumentValidation()` (le premier filtre enregistré est le plus externe : une erreur
  de validation est donc mesurée, test `McpUsageAnalyticsPipelineTests` avec un vrai serveur et client MCP en mémoire). Un nouvel outil est mesuré
  sans code. Les deux endpoints (`/mcp`, `/mcp-docs`) sont couverts, distingués par `$mcp_server_name` (`houseflow` / `houseflow-api-docs`).
- **Événements** (format MCP Analytics de PostHog, pas de SDK .NET dédié) : `$mcp_tool_call` (outil connu du serveur appelé), `$exception` en plus
  pour un échec (code fixe, ni message ni trace), `$mcp_unknown_tool` (outil absent du serveur appelé, nom tronqué à 100 caractères, jamais de
  `$mcp_tool_call` pour lui). Codes d'erreur : `validation`, `tool_error`, `cancelled`, `internal`. **Jamais** de valeur d'argument, de réponse,
  de message d'erreur, d'intention (`context`), d'identifiant de compte / `sub` / client OAuth, ni d'IP. Noms d'arguments : identifiants simples,
  20 au plus.
- **Anonyme par construction** : serveur sans état, donc `distinct_id` = `$session_id` = `ses_` + UUID tiré **à chaque appel**,
  `$process_person_profile = false`, `$geoip_disable = true`. On mesure des appels, pas des utilisateurs. Client MCP : nom / version lus dans
  `_meta["io.modelcontextprotocol/clientInfo"]` quand le client l'envoie (sinon absents, le `initialize` étant une autre requête HTTP),
  toujours `User-Agent` et `X-Anthropic-Client` (tronqués à 256 caractères).
- **Envoi** : `IProductEventSink.Enqueue` (non bloquant, ne lève jamais) ; `PostHogProductEventSink` sur le SDK NuGet officiel `PostHog` (file bornée,
  lot asynchrone, flush à l'arrêt, hôte `https://eu.i.posthog.com`, exceptions non gérées jamais capturées) ou `NullProductEventSink`.
  `ProductAnalyticsSetup.AddProductAnalytics` choisit : jeton `PostHog:ProjectToken` valide (`phc_…`) = PostHog, sinon Null (un log Information au
  démarrage). Réutilisable par #450 (logs) : la première livrée crée les options.
- **Prod uniquement, par construction** : Terraform `posthog_project_token` (défaut vide) → `PostHog__ProjectToken` sur la Container App `api`
  seulement si non vide ; `pipeline.yml` ne passe `TF_VAR_posthog_project_token: ${{ vars.POSTHOG_KEY }}` qu'au plan de prod (`apply-prod` applique ce
  plan ; ni preprod, ni previews, ni E2E, ni dev local, ni tests). Même variable de dépôt `POSTHOG_KEY` que le frontend (#439). Coût nul.
- **RGPD** (même PR) : registre v1.12 (fiche TR-11, TR-10 corrigée), LIA § 4, `subprocessors.md` v1.3 (§ 3 bis : usage étendu, sans consentement),
  politique de conservation (ligne 14, 1 an), politique de confidentialité FR/EN + CGU (version **2026-12-12** : tous les utilisateurs ré-acceptent
  à leur prochaine connexion), ADR-001 (section « Événements côté serveur »).
- **Tests** : `McpUsageAnalyticsTests`, `McpUsageAnalyticsPipelineTests`, `ProductAnalyticsSetupTests` (corps HTTP réellement produit par le SDK,
  sans réseau). Pas d'E2E : rien à l'écran. Vérification en prod par Julien après livraison (requête SQL de la doc PostHog « MCP Analytics »).

## Recent Changes (2026-12-12) — Journaux de l'API vers PostHog Logs, en prod seulement (#450)

- **Backend (`HouseFlow.API/Logging/`) + Terraform, pas d'OpenAPI ni de migration.** Le logging Serilog est sorti de
  `Program.cs` : `LoggingSetup` (niveaux et overrides déplacés tels quels, console asynchrone inchangée) ajoute, si
  `PostHogLogsOptions` est valide, un sink OTLP/HTTP (`Serilog.Sinks.OpenTelemetry`) vers `https://eu.i.posthog.com/i/v1/logs`
  (`service.name = houseflow-api`, `deployment.environment.name`), derrière `SensitivePropertyScrubber`. Le logger de
  démarrage reste console seule ; l'hôte appelle `UseSerilog((context, _, logger) => ...)`. Décision et alternatives :
  `docs/architecture/adr-002-server-logs-posthog.md`.
- **Prod seulement, par construction** : variables `PostHog__LogsEndpoint` / `PostHog__Environment`
  posées par `apps.tf` si `posthog_logs_enabled` (`prod.tfvars`) et `posthog_project_token` (`TF_VAR_posthog_project_token` ← variable de dépôt
  `POSTHOG_KEY`, étape `Plan` de `plan-prod` seulement), avec la clé `PostHog__ProjectToken` déjà posée pour les événements MCP (#451). Clé publique `phc_...` : pas un secret. Configuration absente ou
  invalide : l'API démarre sans export (avertissement console sans la clé). Les échecs d'envoi arrivent sur la console par
  `SelfLog`. Couper : vider `PostHog__LogsEndpoint` sur la Container App (les événements MCP continuent), ou `posthog_logs_enabled = false`.
- **Filtre d'export** : retire les propriétés nommées `email`, `password`, `token`, `authorization`, `cookie`, `secret`, `phone`,
  `address`, `ip`, `key` (sauf `...Id` / `...Count` / `...Prefix` / `...Length`), masque e-mails et IPv4 dans les valeurs et
  modèles, remplace l'exception par son type et sa pile d'appels. Tests : `tests/HouseFlow.UnitTests/Logging/` (dont un
  serveur HTTP local qui reçoit le vrai export OTLP). Audit des appels `Log*` existants : identifiants techniques seulement.
- **RGPD** : TR-04 étendue (PostHog sous-traitant des journaux, intérêt légitime, 14 jours), TR-10 précisée,
  `subprocessors.md` § 3 bis (v1.3), `data-retention-policy.md` § 7 (v1.3), LIA § 1.6, politique de confidentialité FR/EN +
  CGU en version **2026-12-12** (`GdprPolicy.CurrentPolicyVersion` / `LegalConstants.PolicyVersion` : tous les utilisateurs
  doivent ré-accepter).

## Recent Changes (2026-12-11) — Mesure d'audience PostHog, sur consentement (#439)

- **Frontend seul** : pas d'API, pas d'OpenAPI, pas de migration. PostHog Cloud EU (Francfort), offre gratuite, replay avec tous
  les textes masqués, sessions anonymes (jamais d'`identify`). Décision et alternatives : `docs/architecture/adr-001-product-analytics-posthog.md`.
- **Production seulement, par construction** : la clé publique `phc_…` est la clé `PostHogKey` de `wwwroot/appsettings.json`
  (`AppConfig.PostHogKey`, `AnalyticsEnabled` = clé valide). `scripts/ci/write-runtime-config.sh` prend un 4e argument optionnel
  (vide = rien d'écrit, invalide = échec, testé par `scripts/ci/test-write-runtime-config.sh` dans `pr.yml`) ; seul le step
  « Deploy the frontend » d'`apply-prod` (`pipeline.yml`) le passe, depuis la variable de dépôt GitHub `POSTHOG_KEY`.
  Preview, staging, preprod, dev local et E2E : aucune clé → ni script, ni requête, ni bandeau, ni lien « Gérer mes cookies ».
- **Consentement** : `Services/AnalyticsService.cs` (scoped) + `Rules/AnalyticsConsentRules.cs` (pur, lié aux tests unitaires). Choix dans
  `localStorage["hf-analytics-consent"]` = `{choice, at}`, expire à 183 jours, valeur illisible/future/expirée = pas de choix.
  `Features/Legal/CookieBanner.razor` est rendu une fois à la racine d'`App.razor` (tous les layouts), `sticky bottom-0` en fin
  de flux (ne cache rien ; au-dessus de la tab bar mobile, `.hf-cookie-banner` dans `app.input.css`) ; Accepter et Refuser identiques.
  Lien « Gérer mes cookies » dans `Footer.razor` (rouvre le bandeau). Textes : clés `analytics.*` et `footer.cookies`.
- **Chargement** : rien dans `index.html`. `wwwroot/js/analytics.js` (module importé par interop) n'est importé qu'après acceptation ;
  il injecte le snippet officiel PostHog (assets `eu-assets.i.posthog.com`, API `eu.i.posthog.com`), `before_send` retire requête et
  fragment de **chaque** URL et le jeton de `/invitations/{token}`, replay suspendu sur `/oauth/*` et `/invitations/*`. Refus ou retrait :
  `opt_out_capturing`, arrêt du replay, `reset`, effacement des clés `ph_*`.
- **RGPD** (même PR) : registre v1.11 (fiche TR-10), `subprocessors.md` v1.2 (§ 3 bis PostHog), politique de conservation (lignes 12-13),
  README du dossier, politique de confidentialité FR/EN et version portée à **2026-12-11** (`GdprPolicy` + `LegalConstants` : tous les
  utilisateurs ré-acceptent à la prochaine connexion). Le DPA PostHog (signature en ligne) et « Discard client IP data » : faits par Julien le 2026-12-12 (#449).
- **Activation** (après merge, Julien) : projet PostHog EU sans carte, DPA signé, « Discard client IP data », replay activé, variable
  `POSTHOG_KEY` ; au déploiement de prod suivant, bandeau et mesure s'allument. Sans cela, seule la politique change.
- **Tests** : unitaires `AnalyticsConsentRulesTests`, `AnalyticsServiceTests` (faux `IJSRuntime`) ; E2E `analytics-consent.spec.ts` (clé injectée
  par interception de `appsettings.json`, PostHog jamais contacté : réponses locales).

## Recent Changes (2026-12-11) — Sélecteur « Dernier entretien » en deux temps (#429)

Présentation seule (Web) : aucune API, migration ni règle de calcul modifiée (`specs/openapi.yaml` inchangé), pas d'impact RGPD.
- `Components/LastInterventionPicker.razor` : un `radiogroup` de trois choix (`{TestId}-unknown` par défaut, `-older`, `-month-choice`) ; les listes
  Mois puis Année (`-month`, `-year`, vides, années uniquement : année en cours + 10) n'existent que pour « Mois précis ». Boutons `role="radio"`
  (même motif que le contrôle segmenté de M4), flèches du clavier avec focus tournant, `flex-wrap` sans troncature (P06 compact).
- `LastInterventionChoice.InMonth(int? year = null, int? month = null)` : `InMonth()` = « Mois précis » vide (incomplet) ; revenir à un autre choix
  oublie mois et année. Indice sous les listes : « Choisissez le mois » puis « Choisissez l'année » (clé i18n `lastIntervention.chooseYear`, `precise`).
- Tests : `LastInterventionChoiceTests` (modèle lié avec `Api/Dtos.cs`), E2E adaptés (`maintenance`, `device-management`, `registration-flow`, `house-page.ts`,
  `setup-page.ts`) + scénario des deux temps dans `maintenance.spec.ts`. Specs : `specs/requirements.md`, `specs/ux/README.md`, `spec-refonte-v2.html` (P06).
  Les maquettes bundlées `ecrans-houseflow.html` / `popups-houseflow.html` (M2, M4) ne sont pas régénérées : le README fait foi.

### Ajout (même issue, même PR #447) : Fréquence sur une ligne, « À date fixe » pour 2 ans et Autre

Retour de BarbeRouss sur la preview : la planification manquait pour 2 ans / Autre, et la Fréquence devait tenir sur une ligne. Changement d'API rétrocompatible.
- Données : `Maintenance.AnchorYear` (`int?`, 2000-2100), migration additive `AddMaintenanceAnchorYear` (colonne nullable, sans backfill). Renseignée
  seulement en `FixedDate` + `Biennial` / `Custom`, null partout ailleurs. `specs/openapi.yaml` : `anchorYear` (création, mise à jour, `Maintenance`, `DueDate`).
- Calcul (`Common/MaintenanceSchedule.cs`, seule source de vérité ; miroir Web `Rules/PeriodicityRules.cs`, mêmes cas dans les deux suites) : `GridMonths(periodicity,
  customMonths)` (Biennial 24, Custom = `customMonths`, `customDays` hérité : pas de grille) ; phase de la grille `(AnchorYear*12 + AnchorMonth − 1) mod pas` quand l'année
  est présente, règle précédente sinon (exacte pour un pas qui divise 12). `Validate(..., anchorYear)` : année obligatoire en Biennial / Custom (+ `customMonths` ≥ 1 en
  Custom, `customDays` refusé), refusée sinon (400). PUT : passer à une périodicité sans année efface `anchorYear` (envoyée explicitement : 400).
- Effets de bord : export CSV (`anchorYear` après `anchorMonth`), export RGPD (`ExportMaintenanceDto.AnchorYear`, paramètre de planning : pas de nouvelle donnée
  personnelle), démo (« Contrôle du circuit » en 2 ans à date fixe).
- Web : `MaintenanceModal` — Fréquence en contrôle segmenté sur une seule ligne (`flex-auto`, 13 px, `px-0.5`, `h-11`, libellés courts `typeModal.short*` : « 1 mo » /
  « 2 yrs » en EN), mesurée sans troncature de 320 à 1280 px en FR et EN ; Planification pour toutes les fréquences sauf « Aucune » (« Autre » dès que l'intervalle est en mois) ;
  champ Année de départ pour 2 ans / Autre (remplacé par un sélecteur de date en #463) ;
  clé i18n `maintenance.fixedEveryFrom`.
- Tests : unitaires (`MaintenanceFixedDateScheduleTests`, `FrontendRulesTests`), intégration (`FixedDateScheduleTests`), E2E (`maintenance.spec.ts` : 2 ans, Autre, « Aucune »,
  réouverture, une ligne à 320 / 360 / 375 / 768 / 1280 px FR et EN).

## Recent Changes (2026-12-11) — Formulaire d'entretien : Fréquence puis Planification (#428)

- `MaintenanceModal` : ordre Nom → Fréquence → Planification → saisie « Tous les n » / ancrage → « Dernière intervention » → Mémo. Fréquence en grille de 2 colonnes (1 mois, 3 mois, 6 mois, 1 an, 2 ans, Autre, Sans période), une seule liste quel que soit le mode ; plus de carte « Sans période ».
- Planification visible seulement pour 1 mois / 3 mois / 6 mois / 1 an (`HasGrid`). Passer à 2 ans / Autre / Sans période remet « Après la dernière fois » et efface l'ancrage.
- Édition : toute durée de 1, 3, 6, 12 ou 24 mois rouvre le préréglage (un ancien type `Custom` de 12 mois redevient `Annual` à l'enregistrement : même échéance). Frontend seul, aucun changement d'API ni de modèle.

## Recent Changes (2026-12-11) — Jeu de données statique du compte démo (#435)

- Le seed du compte `demo@demo.com` (`DEMO_MODE=true` : previews, staging, preprod, dev local) sort de `Program.cs` vers
  `HouseFlow.Infrastructure/Seeding/DemoDataSeeder.cs` (scoped, appelé au démarrage si `AdminBootstrap.IsDemoMode`).
  Il crée deux maisons (« Maison de Namur », « Chalet de Spa »), 9 équipements, 9 types d'entretien et 12 relevés ;
  le compte (email, mot de passe, admin) est inchangé. Pas de migration, pas de changement d'API.
- **Dates relatives** : tout part de `D` = le jour UTC du `TimeProvider` (`BusinessDates.UtcDay`, #480), lu une fois. Les relevés sont calculés depuis
  l'échéance visée (`(D + écart) − période`) : un autre jour de seed donne les mêmes statuts (2 en retard, 3 à faire,
  3 à jour ; « Sans période » nulle part) et les mêmes écarts (+12, +26, +30, −8, −60 j). Aucun statut n'est stocké ;
  seul `BaselineDueDate` de « Nettoyage des filtres » (« Je ne sais pas », R2) l'est, via `NoHistoryBaseline`.
  Limite : les mois calendaires ne sont pas réversibles en fin de mois (un écart peut varier d'un jour, jamais un statut).
- **Déterministe** : identifiants GUID constants, aucun `Guid.NewGuid()` / `Random` / `Bogus` ; seul le sel BCrypt du
  hash du mot de passe varie. **Idempotent** : rien n'est créé ni modifié si le compte démo existe (un environnement
  déjà seedé n'est enrichi qu'à sa prochaine restauration).
- Tests : `tests/HouseFlow.UnitTests/Seeding/DemoDataSeederTests.cs` (contenu, statuts via le calculateur, quatre jours de
  seed, idempotence, déterminisme, hors `DEMO_MODE`).

## Recent Changes (2026-12-11) — Sélecteur de langue FR / EN sur les pages publiques (#430)

- `LocaleSwitcher` reçoit un paramètre `Compact` (segments « FR » / « EN », sans icône ni libellé visible, `aria-label` « Langue ») et est monté sur P01 (en-tête public), P02 et P03 (ligne de logo). P11 garde le rendu complet.
- Pour un visiteur, la langue est l'URL : `LocaleUrl.Switch` (`Localization/LocaleUrl.cs`, fonction pure testée par `LocaleUrlTests`) remplace ou ajoute le préfixe `/fr` / `/en` (y compris depuis `/`) et conserve query string (`?invitation=`, `?returnUrl=`) et fragment. Aucun appel API, aucun cookie ni localStorage : RGPD inchangé.
- P03 : « Étape 1 sur 3 » passe sur sa propre ligne au-dessus du stepper sous 640 px.
- E2E : `e2e/tests/public-locale.spec.ts`.

## Recent Changes (2026-12-08) — Entretien « Sans période » (#420)

Une intervention ponctuelle (piles, ampoule) se suit sans rythme : `Periodicity.None` (valeur d'enum appendue, int 6 — **aucune migration**,
colonne et lignes existantes inchangées). Pas de `Periodicity?` : en mise à jour partielle `periodicity: null` veut déjà dire « inchangé ».
- Règle : pas d'échéance ni de statut. `MaintenanceSchedule.HasPeriod` ; `NextDue` / `PeriodDaysAfter` / `NoHistoryDue` **lèvent** pour `None`
  (`None` a son propre bras explicite devant le `_ => AddYears(1)` des valeurs inconnues : un `None` ne devient jamais « annuel »). `MaintenanceSnapshot.HasPeriod`.
  `CalculateNextDueDate(snapshot)` ne s'appelle que si `HasPeriod`.
- Calcul : `CalculateMaintenanceWithStatus` → statut `none`, `NextDueDate` **null** (seul cas ; `MaintenanceWithStatusDto.NextDueDate` est `DateTime?`).
  `Summarize` et `MostUrgent` ignorent les `None` (ni total, ni score) → appareil / maison n'ayant que des `None` = statut `none`.
  `MaintenanceService.GetAllTasksAsync` (accueil, tâches à venir) les exclut en SQL.
- Validation (400) : `None` + `customDays` / `customMonths` / `anchorDay` / `anchorMonth` / `FixedDate` / `lastIntervention` (hors `Unknown`).
  Mise à jour : passer à `None` remet `AfterLastTime`, efface ancrage / intervalle / `BaselineDueDate`, garde l'historique. `None` → période :
  `AfterLastTime` ; sans enregistrement, `lastIntervention` (nouveau champ de `UpdateMaintenanceRequest`, refusé s'il y a des enregistrements) ou,
  par défaut, « Je ne sais pas » **à partir du jour du passage** (`BaselineDueDate` = aujourd'hui + 30 j, pas création + 30 j : sinon en retard tout de suite).
  La logique « Dernière intervention » est partagée avec la création : `MaintenanceFactory.ApplyLastIntervention`.
- Contrat : `specs/openapi.yaml` (`Periodicity` + `None`, `nextDueDate` nullable, statut `none` sur `MaintenanceWithStatus`, exemple de création),
  `Contracts.g.cs` régénéré. `maintenancesCount` d'un **appareil** compte tous ses types ; la fraction « x/y à jour » du front se calcule sur
  `upToDate + pending + overdue` (les `None` n'ont pas de statut). Celui d'une **maison** ne compte que les types avec période.
- Export : JSON `periodicity: "None"`, `status: "none"` ; CSV `periodicity` = `None` (identifiant technique, comme `Annual`), intervalle et ancrage vides.
- Web : `PeriodicityRules.None` / `HasPeriod` (`NextDue` lève), `MaintenanceRowItem.HasPeriod` / `Sort` (avec échéance d'abord, puis `None` : dernier réalisé desc, jamais
  enregistrés, nom) — `DueStatus` est `null` pour un `None` ; `MaintenanceRow` : pastille « Sans période » + « Dernier : <date> » / « Jamais enregistré » ;
  `MaintenanceModal` : choix « Sans période » (masque planification, ancrage, « Dernière intervention »), réouverture sur « Sans période », « Dernière intervention » demandé
  au passage `None` → période d'un entretien sans enregistrement ; `DeviceRow` : « Sans période » quand l'appareil n'a que des `None` ; pas de toast « Prochain : … ».
  `DemoData` inchangé (l'accueil de démo ne liste que les entretiens à traiter).
- RGPD : aucune nouvelle donnée personnelle. Tests : `MaintenanceNoPeriodTests` + `NoPeriodRulesTests` (unitaires), `NoPeriodTests` (intégration),
  `e2e/tests/maintenance-no-period.spec.ts`. Intégration et E2E non lancés sur la VM de dev (consigne) : ils tournent dans la CI.

## Recent Changes (2026-12-05) — Mémo d'un entretien (#416)

Un entretien (`Maintenance`) porte un **mémo** facultatif pour la prochaine échéance (« acheter un nouveau filtre »).
Il n'est **pas** la note d'une intervention (`Intervention.Notes`, le passé) : libellé UI « Mémo » / « Memo ».
- Données : `Maintenance.Notes` (varchar 2000, nullable), migration `AddMaintenanceNotes` (ADD COLUMN, anciennes lignes à NULL).
  Le mémo n'est jamais effacé quand un entretien est enregistré ; il disparaît avec l'entretien (cascade existante).
- API : `notes` sur `CreateMaintenanceRequest` / `UpdateMaintenanceRequest` (`specs/openapi.yaml`, 2000 max → 400) et en lecture sur
  `Maintenance`, `MaintenanceWithStatus`, `DueDate` (donc détail appareil, tâches à venir, dashboard `Tasks` et `NextTask`).
  Écriture : rogné ; **création** vide/blanc = aucun ; **mise à jour** : absent ou `null` = inchangé (JSON ne distingue pas), `""`/blanc = effacé —
  le front envoie `""` pour vider. Droits : ceux de l'entretien (`Editors` pour écrire, `Viewers` pour lire). Pas d'audit pour `MaintenanceService`.
  Le mémo est aussi dans l'export des données (JSON `maintenances[].notes`, CSV `maintenances.csv` colonne `notes`) et dans
  `POST /houses/{id}/devices` (type embarqué). `MaintenanceSnapshot.Notes` (dernier paramètre, défaut `null`) porte le mémo jusqu'aux DTO.
- Web : `MaintenanceModal` (champ « Mémo », rappel RGPD, erreur au-delà de 2000), `MaintenanceRow` (icône + 2 lignes, « Voir plus » = bouton
  `aria-expanded`, texte brut `white-space: pre-line`, jamais de HTML), `MaintenanceRecordModal` (bloc lecture seule en création), `DemoData`.
- RGPD : fiche TR-02 du registre (v1.10), politique inchangée (« notes libres » couvre déjà le champ). **Pseudonymisation** : `Maintenances.Notes`
  ajouté à `dbtools/pseudonymize.sql`, `verify.sql` et `PseudonymizationTests` (toutes maisons, préservées comprises : le mémo peut nommer un tiers).
- Tests : `MaintenanceNotesTests` (unitaires, InMemory), `MaintenanceNotesTests` + `RbacPermissionTests` (intégration), `e2e/tests/maintenance-memo.spec.ts`.
  Intégration et E2E non lancés sur la VM de dev (consigne mémoire) : ils tournent dans la CI.
- Contrat NSwag : `CreateMaintenanceRequest` (contrat) a un paramètre `notes` de plus dans son constructeur (types embarqués dans `CreateDeviceRequest`).

## Recent Changes (2026-12-05) — Deux cookies `refreshToken` : session perdue au rechargement (#381)

Cause (trouvée par Julien avec le débogage distant d'Opera Android : `POST /auth/refresh` en 401, deux `refreshToken` dans
les cookies ; effacés, la session tient) : avant `b4d34f8` (11/09/2026) le cookie avait le chemin `/`, depuis il a
`/api/v1/auth`, et aucune suppression ne visait l'ancien chemin. Un navigateur qui l'a gardé envoie les deux ; l'un est
périmé et le refresh répondait 401 (`Request.Cookies` n'en exposait qu'un).
- `RefreshTokenCookie.ReadAll` lit tous les `refreshToken` de l'en-tête `Cookie` ; `AuthController.RefreshToken` essaie
  chacun dans l'ordre, le premier accepté gagne ; `Logout` les révoque tous.
- `RefreshTokenCookie.ClearLegacyIfPresent` (appelé par `Append`, `Clear` et par un refresh refusé) supprime le cookie de chemin `/`
  seulement si la requête portait plus d'un `refreshToken` : aucun en-tête de plus dans le cas normal.
- Log `Warning` « Refresh with N refreshToken cookies » (sans donnée personnelle) : mesure des navigateurs touchés.
- Nature de l'ancien cookie (chemin `/`) déduite du code et de l'historique git, pas observée sur l'appareil.
- À surveiller : si le cookie legacy arrive en premier et que son jeton a déjà été tourné dans la même famille que le cookie valide, la détection de réutilisation (`RevokeFamilyAsync`) révoque la famille, donc aussi le cookie valide essayé ensuite. En pratique les navigateurs envoient le chemin le plus long d'abord (RFC 6265 §5.4) ; suivre le log « Refresh with N refreshToken cookies ».

## Recent Changes (2026-12-05) — Workflows GitHub et scripts CI en anglais (#413)

- Tout le texte technique de `.github/workflows/*.yml`, `scripts/ci/*.sh` (et fixtures `testdata/self-hosted-guard`), `scripts/preview/*.sh`, `deploy/preview/compose.yaml` et `dbtools/dbtools` est en anglais : commentaires, `name:` de jobs et d'étapes, messages de log et d'erreur, résumés de run, commentaire de preview posté sur la PR. Aucun changement de comportement (déclencheurs, `needs`, `if`, `environment`, `concurrency`, noms d'artefacts inchangés ; checks requis de `main` inchangés).
- Motifs traduits des deux côtés : `dbtools` émet `Imported: …` / `[dbtools] ERROR:` / `Done` / `already been restored` / `WARNING: no …`, et `run-dbtools-job.sh` (`LOG_END`, `grep`, KQL `[system]`) les cherche. `preview.yml` relit la date du dump dans son propre commentaire (`Restored dump:`) et accepte encore l'ancien libellé français des commentaires déjà postés.
- Restent en français volontairement : milestone `Revue RGPD <année>` (clé d'idempotence), sa description, les titres/corps des issues RGPD et `.github/gdpr-controls/*`, documentation, templates d'issue/PR. Le workflow `Revue RGPD annuelle` devient `GDPR annual review` (`docs/gdpr/README.md` mis à jour).

## Recent Changes (2026-12-04) — Kit de soumission à l'annuaire Claude et contrôle de la prod (#402, 3/… de #397)

Docs seules (`docs/connectors/claude-directory.md`), aucun code, aucune ressource Azure.
- Textes de la fiche (nom, accroche, description, catégories proposées, slug `houseflow`, cas d'usage, réponses « data handling », URLs, icône `wwwroot/icon-512.png` réutilisée), longueurs mesurées par une commande.
- Mesures de la prod, lecture seule (5 passes, médiane / pire) : `/.well-known/oauth-protected-resource`, `/.well-known/oauth-authorization-server`, `POST /connect/register` (corps invalide → 400, aucun client créé), `POST /connect/token` (grant invalide → 400) : tous < 100 ms, limite de l'annuaire 10 s. `min_replicas` prod = 1 (valeur Terraform ; valeur déployée non lue, pas d'accès Azure) : pas de mesure « après inactivité ».
- Constat : la prod ne sert pas encore `/en/developers/claude` (le SPA répond 200 sur tout chemin, le rendu dit « page introuvable ») tant que l'approbation de prod de `main` n'est pas donnée.
- Liste de vérification (10 outils, scope refusé, révocation) laissée **vide** : à remplir par BarbeRouss avec un compte Claude et un compte de test.

## Recent Changes (2026-12-04) — Page publique de documentation de l'API, générée depuis le contrat (#399, 2/2 de #395)

Front + outil de build : aucune API, migration, ressource Azure ni donnée personnelle nouvelle (registre des traitements et politique inchangés).
- `tools/HouseFlow.ApiDocs/` (console, `Microsoft.OpenApi.Readers` 1.6.x, dans `HouseFlow.sln`) : `Select` (opérations avec `ApiKeyAuth` dans leur `security` effective et sans
  `x-houseflow-public: false`; échec si aucune ou si une n'a pas `x-summary-en`), `Prune` (contrat téléchargeable : opérations retenues, composants atteints par `$ref`, serveur de
  production seul — le premier `https://` non local —, `ApiKeyAuth` seul) et `Digest` (modèle de la page, profondeur 3 puis `{ "ref": "Nom" }`, cycles coupés) — fonctions pures.
  Format de `api-reference.json` et règle des ancres `op-{méthode}-{chemin}` (contrat public, deep links, serveur MCP de doc #396) : `tools/HouseFlow.ApiDocs/README.md`.
  Le contrat déclare `/invitations/{token}` et `/invitations/{invitationId}` (gabarits équivalents) : la règle « chemin unique » du lecteur est retirée, le test anti-dérive reste le garde-fou.
- `HouseFlow.Web.csproj` : cible `GenerateApiDocs` (avant `BeforeBuild`, incrémentale sur la spec + sources de l'outil) écrit `wwwroot/developers/houseflow-api.openapi.json` et
  `api-reference.json` (gitignorés). `ProjectReference` `ReferenceOutputAssembly=false` vers l'outil (restauration + build partagé avec la solution, rien n'entre dans l'app WASM) ;
  `ValidateExecutableReferencesMatchSelfContained=false` (NETSDK1150). `src/HouseFlow.WebHost/Dockerfile` copie l'outil et `specs/openapi.yaml` à `/tools` et `/specs`
  (`.dockerignore` : `specs/*` sauf `openapi.yaml`). `staticwebapp.config.json` exclut `/developers/*` du repli de navigation.
- `Features/Developers/ApiDocsPage.razor` (`@page "/{Locale}/developers/api"`, **URL permanente**) : publique, `LegalPage` comme mise en page, sections narratives (clé, authentification avec un `curl` par en-tête,
  adresse lue dans le contrat, niveaux d'accès + 403, erreurs ProblemDetails, limites : 5 clés, 200 requêtes/min par client puis 429 `rate_limited` — `HttpEdge.cs`) rendues d'emblée.
  **Depuis #557 (essai, PR en draft)** la référence des opérations est dessinée par **Scalar API Reference** (voir « Recent Changes » 2026-12-21) ; `ApiOperationView`, `ApiSchemaView` et
  `ApiReferenceModel` (rendu maison, ancres `op-…`) ont été supprimés. Liens : pied de page public (`footer.api`) et `ApiKeysSection` (`apiKeys.docLink`).
- i18n `apiDocs.*`. Tests : `ApiDocsGeneratorTests`, E2E `api-docs-page.spec.ts` (`ApiReferenceModelTests` supprimé avec le rendu maison, #557).

## Recent Changes (2026-12-04) — Page publique du connecteur Claude, FR/EN (#401)

Front seul : aucune API, migration, ressource Azure ni donnée nouvelle. Politique de confidentialité relue contre les flux réels du connecteur
(données renvoyées au client MCP / fournisseur IA, lignes d'audit MCP, jetons et autorisations OAuth) : déjà couverts par la version 2026-11-11 (#307),
**rien à changer** (version `2026-11-13` inchangée, registre des traitements inchangé).
- `Features/Developers/ClaudeConnectorPage.razor`, `@page "/{Locale}/developers/claude"` : publique, statique (aucun appel API), `LegalPage` comme mise en page
  (paramètre `ShowVersion="false"`) + boîte de contact `LegalConstants.PrivacyContactEmail`. **URL permanente** (citée dans la fiche de l'annuaire Claude) :
  `https://www.houseflow.cloud/{fr|en}/developers/claude`, ne jamais la renommer.
- `Features/Developers/ClaudeConnectorTools.cs` : liste unique des 10 outils (`DocumentedTool(Name, ReadOnly)`) + noms des scopes. Descriptions : `claudeDoc.tool.<nom>`.
  `ClaudeConnectorToolsTests` (fichier lié dans le projet de tests) compare cette liste à `HouseFlowTools` par réflexion (noms dans les deux sens, 10 outils, drapeau `ReadOnly`, scopes = `OAuthScopes`).
  Ajouter / renommer un outil MCP impose de mettre à jour cette liste ET `claudeDoc.tool.*` (fr/en).
- L'adresse du serveur vient de `McpServerUrl.From(AppConfig.ApiBaseUrl)` comme le bloc des réglages, qui renvoie vers la page (`connect-claude-doc-link`).
- i18n : `claudeDoc.*` et `connectedApps.connectClaude.docLink`. E2E : `claude-connector-page.spec.ts`.

## Recent Changes (2026-12-04) — Contrat OpenAPI des clés API + test anti-dérive (#398, 1/2 de #395)

- `specs/openapi.yaml` : chaque opération qui accepte une clé API porte `security: [bearerAuth, ApiKeyAuth]` ; `ApiKeyAuth.description` décrit `X-API-Key` / `Authorization: Bearer hf_…`, les portées `ReadOnly` / `ReadWrite` et le 403 ; `servers` prod = `https://api.houseflow.cloud/api/v1` ; extensions `x-summary-en` (titre anglais) et `x-houseflow-public: false` (logout, revoke : sans intérêt pour un intégrateur). La gestion des clés (`/users/api-keys*`) est JWT seul (#406) : `ApiKeysController` nomme le schéma `Bearer`, une clé API (ReadOnly ou ReadWrite) reçoit 401, l'opération ne liste donc plus `ApiKeyAuth` ni `x-houseflow-public`.
- Définition de « accepte une clé » (code qui fait foi) : action autorisée, non anonyme, chaque `[Authorize]` sans rôle et sans schéma ou avec `ApiKey`. Exclus : les actions JWT seul de `UsersController` (profil, export, consentement) et `OAuthController`, `AdminController` (rôle), `GET /invitations/{token}` (anonyme).
- `tests/HouseFlow.UnitTests/Contract/ApiKeySecurityContractTests.cs` : réflexion sur les contrôleurs de `HouseFlow.API` (l'hôte d'intégration Aspire est hors process) rapprochés des opérations du spec ; échoue sur toute dérive (action sans opération, opération sans action, `ApiKeyAuth` en trop ou manquant, `x-summary-en` absent).
- `ApiKeyScopeEnforcementFilter` : le 403 d'une clé `ReadOnly` sur une écriture est désormais un ProblemDetails (`application/problem+json`, `code` = `forbidden`) au lieu de `{ error }`, comme tous les autres 403. Tests d'intégration dans `Contract/ApiConsistencyTests.cs`.

## Recent Changes (2026-12-04) — Serveur MCP public de documentation de l'API (#396)

- **Deux serveurs MCP dans le même processus** (`McpSetup`) : `/mcp` (données de l'utilisateur, OAuth, inchangé) et **`/mcp-docs`** (documentation
  publique de l'API, anonyme, lecture seule). Un seul `AddMcpServer()` ; `ConfigureSessionOptions` (stateless : à chaque requête) fixe le nom
  (`houseflow` / `houseflow-api-docs`), le titre, la description, les instructions et ne garde que les tools du serveur appelé (`ApiDocsTools.ToolNames`).
  `/mcp-docs` est un **chemin frère** (pas `/mcp/docs`) : `StartsWithSegments("/mcp")` (défi 401, ressource OAuth) ne l'attrape pas, Terraform inchangé.
- **Tools** (`Mcp/ApiDocsTools.cs`, en anglais, lecture seule) : `list_operations(tag?, page, pageSize)`, `get_operation(operationId)`,
  `search_documentation(query, page, pageSize)` (tous les mots, sans casse ni accents), `get_authentication_guide()`. Pagination : défaut 20, max 50 (clampé),
  `total` / `nextPage`. Erreurs : id inconnu → erreur d'outil explicite ; recherche vide → liste vide + `message`.
- **Même source que la page** : `tools/HouseFlow.ApiDocs` écrit désormais aussi `authentication` (en-tête, description `ApiKeyAuth`, scopes) et `requiredScope`
  par opération (`ReadOnly` pour un GET, `ReadWrite` sinon) dans `api-reference.json` (ajout compatible). `HouseFlow.API.csproj` (cible `GenerateApiDocs`, sortie
  `obj/apidocs/`) l'embarque (`EmbeddedResource`), `ApiDocsCatalog` le charge une fois. Le Dockerfile de l'API copie `tools/HouseFlow.ApiDocs` et `specs/openapi.yaml`
  et publie avec `-p:SkipNswagGeneration=true` (les `Generated/*.g.cs` sont committés, l'image n'a pas l'outil nswag ; les cibles nswag respectent cette propriété).
- **Aucun identifiant utilisé** : `UseHouseFlowMcpDocsAnonymous` retire `Authorization`, `X-API-Key`, `Cookie` avant `UseAuthentication` ; pas d'`AuditLogs` (pas de `McpCaller`) ;
  limite `RateLimitPolicies.PublicDocs` 60/min par client (fenêtre en mémoire, aucune nouvelle donnée personnelle : registre RGPD inchangé).
- **Front** : bloc « Serveur MCP de documentation » sur `/{locale}/developers/api` (URL `McpServerUrl.DocsFrom(AppConfig.ApiBaseUrl)` + extrait JSON de configuration,
  composant `CopyableBlock`, défilement interne, FR/EN, i18n `apiDocs.mcp.*`) ; une ligne dans `ConnectClaudeBlock` (`connectedApps.connectClaude.docsServer`) dit où est
  l'autre serveur et qu'il ne donne pas accès aux données.
- Tests : `ApiDocsCatalogTests`, `McpServerIdentityTests`, `McpServerUrlTests` (unitaires) ; `McpDocsServerTests` (Aspire : contenu = contrat, filtre clé d'API, `/mcp` toujours 401 et sans tools de doc,
  clé valide jamais utilisée), `McpDocsRateLimitTests` (hôte en processus, limite active) ; E2E `api-docs-page.spec.ts`, `connect-claude.spec.ts`.

## Recent Changes (2026-12-04) — Outils MCP : titres et erreurs actionnables pour l'annuaire Claude (#400, 2/… de #397)

- `HouseFlowTools` : les 10 `[McpServerTool]` portent un `Title` (noms `Name` inchangés). `Guarded(Target, …)` : « introuvable »
  par type (house / device / maintenance type / intervention), toujours la même phrase pour « n'existe pas » et « pas à vous »
  (pas de sondage d'ids) ; elle nomme le tool qui donne un id valide.
- `McpCaller` : le message de scope manquant dit de reconnecter HouseFlow et d'accorder l'accès en écriture / lecture.
- `McpArgumentValidation` (filtre `tools/call` de `McpSetup`) : valide avant le binding du SDK les paramètres lus par réflexion
  sur `HouseFlowTools` (id non-GUID ou absent, paramètre requis absent, type JSON erroné) et répond `isError` en nommant le
  paramètre (`'houseId' must be a valid id. Call list_houses to get valid ids.`). Un nouveau paramètre `Guid` doit avoir une
  entrée dans `McpArgumentValidation.IdHints` (test unitaire). Les schémas d'entrée des tools ne changent pas.
- Tests : `McpArgumentValidationTests` (unitaires), `McpServerTests` (messages exacts par tool, même message pour l'id d'un tiers
  et un id inconnu, `tools/list` : 10 tools avec `title` et hints).

## Recent Changes (2026-11-25) — P11 : bloc « Connecter Claude » (#386)

Front seul : aucune API, migration ni donnée nouvelle (RGPD : texte statique, politique inchangée).
- `Features/Settings/ConnectClaudeBlock.razor`, inséré par `ConnectedAppsSection` au-dessus de la liste : URL du serveur MCP en
  lecture seule (monospace, sélection au clic) + « Copier » + 4 étapes côté Claude + droits de Claude (lecture, écriture si
  accordée, jamais de suppression). Toujours affiché, indépendant du chargement / de l'erreur de la liste. État vide de la liste : renvoi vers le bloc.
- **URL = `McpServerUrl.From(AppConfig.ApiBaseUrl)`** (`ApiBaseUrl` + `/mcp`, comme `OAuthResources.McpPath`), sans appel réseau
  ni valeur en dur : prod `https://api.houseflow.cloud/mcp`, preview `https://api-<n>.pr.houseflow.cloud/mcp`. Hypothèse « ressource
  MCP = hôte de l'API + /mcp » gardée par l'E2E `connect-claude.spec.ts` (URL affichée == `resource` de `/.well-known/oauth-protected-resource`).
- **`hf.tryCopyToClipboard(text)`** (`wwwroot/js/app.js`) : `Promise<bool>`, `false` si presse-papiers indisponible ou refusé
  (`hf.copyToClipboard`, inchangée, avale l'échec). « Copié » ~2 s via `Task.Delay` annulable, annoncé en `aria-live="polite"`.
- i18n : `connectedApps.connectClaude.*` et `connectedApps.emptyHint` (FR/EN). Tests : `McpServerUrlTests` (unitaires), `connect-claude.spec.ts` (E2E).

## Recent Changes (2026-11-25) — Consentement OAuth avec l'identité publiée de Claude : `client_id` en paramètre de requête (#389)

- Bug en production : avec « Use Claude's published identity », le `client_id` est une URL https ; encodée dans le chemin de `GET /api/v1/oauth/clients/{clientId}`, l'ingress Azure Container Apps décode `%2F` avant Kestrel, la route est perdue et l'API répond 404 (« application non enregistrée »). Le test d'intégration (TestServer, sans ingress) ne pouvait pas le voir.
- Contrat : `getOAuthClient` devient `GET /api/v1/oauth/clients?clientId=<id>&redirectUri=<uri>` (`specs/openapi.yaml`, `Generated/Controllers.g.cs` régénéré, ancienne route retirée). `clientId` absent ou vide → 400 `validation_failed` (garde explicite dans `OAuthController.GetClient`). Le contournement `%2F` → `/` du contrôleur est supprimé.
- Front : `ApiService.GetOAuthClientAsync` encode les deux valeurs en requête. `OAuthConsent.razor` inchangé. Autres routes : aucune ne porte de `client_id` en chemin (`DELETE /oauth/authorizations/{id}` prend le GUID du consentement).
- Tests : intégration (CIMD en requête → 200, inconnu → 404, absent/vide → 400, DCR → 200) ; E2E `oauth-consent.spec.ts` (requête simulée CIMD sur la nouvelle forme). Preuve réelle : validation manuelle de BarbeRouss après déploiement.

## Recent Changes (2026-12-04) — Staging permanent sur le homelab : `main` déployé à chaque push (#411)

Environnement de validation de la version exacte de `main`, **sans Azure** : `https://staging.houseflow.cloud` et
`https://api-staging.houseflow.cloud` (un seul niveau sous la zone, comme `preprod` ; DNS et certificat Traefik à poser
par BarbeRouss, voir `docs/design/02-previews-homelab.md` ; aucun coût). À côté de PREVIEW (PR), PREPROD (Azure, à la demande) et PROD : staging est la quatrième colonne, la preprod
Azure n'est pas renommée. Détail : `docs/design/02-previews-homelab.md`, `deploy/preview/README.md`.

- **`.github/workflows/staging.yml`** (`push` sur `main` + `workflow_dispatch`, `concurrency: staging` avec annulation du
  plus ancien) : `build` arm64 hébergé → `houseflow-preview-*:staging` (label OCI `revision` = commit), `deploy` sur le
  runner LXC (environnement `preview-homelab`, même OIDC, dump téléchargé **à chaque fois**), `report` (environnement
  GitHub `staging` + résumé : adresse, commit, PR fusionnée, date du dump ; échoue si le déploiement a échoué). Aucun lien
  avec `pipeline.yml` : ni `needs`, ni approbation ; chaque job exige `github.repository` + `refs/heads/main`.
- **`scripts/preview/preview.sh`** : l'identifiant peut être `staging` (projet compose `staging`, état
  `$PREVIEW_ROOT/staging/`, tag d'image `staging`) — hors `pr-*`, donc invisible pour `reap`, le reaper et la
  fermeture d'une PR ; `ls` le signale « (permanent) » ; `up --reset <id> <dump>` exige un dump non vide **avant** tout
  pull/arrêt et recrée tout (`--force-recreate`, `FORCE=true` pour `restore`).
- **`dbtools restore`** : avec `FORCE=true`, un `DUMP_FILE` absent ou vide est une erreur (plus d'avertissement ni de repli
  sur les données de démo). La restauration reste une seule transaction : un dump illisible laisse l'ancienne base.
- **`scripts/preview/verify.sh <id>`** (extrait de `preview.yml`, partagé) : front `/` et API `/health` à 200, `appsettings.json`
  sur la bonne API, et **CORS** (OPTIONS depuis l'origine du front : `Access-Control-Allow-Origin` = origine,
  `Access-Control-Allow-Credentials: true`).
- **Renommage (2026-12-05)** : cet environnement s'appelait « recette » (PR #412). Hôtes `staging.houseflow.cloud` et
  `api-staging.houseflow.cloud` : `preview.sh` choisit la zone par identifiant (`zone_of` : `staging` → `STAGING_DOMAIN`,
  défaut `houseflow.cloud` ; numéro de PR → `PREVIEW_DOMAIN`), `verify.sh` de même. Prérequis hors dépôt (BarbeRouss) : CNAME
  `staging` / `api-staging` vers `traefik.internal.` et certificat Traefik à deux noms. Le nettoyage de l'ancienne pile
  (étape `LEGACY(#411)`, `LEGACY_RECETTE_ID`, purge du tag GHCR `recette`) a été retiré dans #434. `staging` (homelab) ≠ `preprod` (Azure).
- RGPD : même dump pseudonymisé, même machine, même finalité ; base remplacée à chaque push (pas de TTL). Registre TR-07
  (v1.8) mis à jour ; ni politique de confidentialité ni `CurrentPolicyVersion` ni sous-traitant.
- À vérifier après le merge (non éprouvable avant) : le premier run de `staging.yml`, le smoke test sur
  `https://staging.houseflow.cloud` (connexion démo, liste des maisons, détail d'une maison), la page Environnements.

## Recent Changes (2026-12-04) — Preprod Azure à la demande depuis `main`, dans le même run que la prod (#350, 3/4 de #348)

Décisions de BarbeRouss : 2026-11-25 (option C, commentaire sur la PR #387) — plus de preprod par PR, c'est la version de
`main` qui part réellement en prod qui est éprouvée sur Azure ; **2026-12-04 — la preprod ne tourne que sur demande** (plan
de prod toujours, choix prod directe / preprod d'abord, enchaînement dans le même run, prod jamais bloquée, rien créé sans
sa demande). Reconstruite depuis `git show ebd2f6f^:<chemin>` (commit de #353). Raison, contrepartie et cas limites :
`docs/design/02-previews-homelab.md`, section « Preprod Azure ».

- **Choix : deux approbations en parallèle après `plan-prod`** — `approve-prod` (environnement `prod-approval`, existant) et
  `approve-preprod` (nouvel environnement GitHub `preprod-approval`, reviewer BarbeRouss, branche `main`, aucun secret : l'OIDC
  reste sur `preview`). Prod directe : approuver `prod-approval`, rejeter `preprod-approval`. Preprod d'abord : approuver
  `preprod-approval` seul, puis `prod-approval` dans le même run. Groupes de concurrence distincts (`approve`, `approve-preprod`) ;
  un push sur `main` périme les deux. Le résumé de `plan-prod` rappelle le choix. **`approve-prod` / `apply-prod` ne dépendent
  d'aucun job preprod** ; `skip_preprod` supprimé.
- **`pipeline.yml`** — `preprod-infra` → `preprod-dns` (verrou `ovh-dns-zone`) → `preprod-deploy`, après `approve-preprod` ;
  `preprod-destroy` (verrou `ovh-dns-zone`, seulement si `preprod-infra` a tourné) puis `preprod-verify-cleanup` une fois le
  run terminé côté prod (`apply-prod` réussi ou non, `prod-approval` rejetée, annulée ou périmée). Sautés (aucune connexion
  Azure) quand `build` est sauté : cron du certificat, push de documentation seule. **À créer à la main une fois** :
  l'environnement `preprod-approval` (sans lui, GitHub le crée sans reviewer et la preprod partirait sans approbation).
- **Un seul environnement, nom stable** `preprod` : `rg-houseflow-preprod`, hôtes `preprod` / `api-preprod` (un niveau
  sous la zone : wildcard), images `needs.build.outputs.version` (jamais `latest`), frontend = l'artefact `wwwroot` du
  job `build`. Topologie de prod sans repli (`instances/preprod.tfvars` : ni région ni SKU, `bastion_enabled = false`,
  `demo_mode = true`) ; un refus de capacité donne « capacité Azure indisponible pour la preprod, relancer plus tard » (sans
  effet sur la prod).
- **Plafond** `MAX_PREPROD_ENVS: 2` (Container Apps Environments de la région, ceux en `Deleting` comptent) avant
  tout `apply` sur un resource group absent ; un RG en `Deleting` est attendu (`az group wait --deleted`) ; un state
  périmé est effacé avant la création. Une étape informative écrit le quota régional (`az containerapp list-usages`) et
  la disponibilité du B1ms dans le résumé.
- **Propriété (`owner-run`)** — variable Terraform `owner_run` (défaut vide, tag `owner-run` posé seulement sur une
  instance à échéance : la prod est inchangée) et `scripts/ci/preprod-owner.sh` (`claim` à la reprise, `state`,
  `require` avant le DNS et le déploiement). Sans ce tag, la destruction d'un run périmé détruirait la preprod d'un run
  plus récent qui l'a demandée aussi.
- **Fumée** (`/alive` et `appsettings.json` pointant sur l'API), résumé avec URLs, compte de démo et échéance.
- **Filet** : `reaper.yml` (toutes les heures, souscription jetable, tag `ttl` expiré, 4 h glissantes) ;
  `scripts/ci/destroy-environment.sh` et `scripts/ci/sweep-managed-rg.sh` (resource group `ME_cae-…`).
- Supprimés par rapport aux versions précédentes de la PR : `preprod.yml` (déclenché par `pull_request`), `preprod-comment.sh`,
  détection de chemins d'infra, label `preprod`, `skip_preprod`, preprod obligatoire avant `approve-prod`.
- Preuves (CI de la PR : `actionlint`, `terraform fmt/validate`, `shellcheck`) puis, au premier run sur `main` : chemin
  « preprod d'abord » (preprod créée ou erreur de capacité explicite, puis `apply-prod` dans le même run, puis RG et
  enregistrements OVH absents), chemin « prod directe » (aucun job preprod), push de documentation seule (aucune approbation).
  Hors périmètre : `preview.yml` (homelab) inchangé.

## Recent Changes (2026-11-25) — Bastion SSH arrêté par défaut, démarré à la demande, arrêt auto ≤ 1 h (#384)

- Le bastion de production (`ca-bastion-prod`) est maintenu à l'état d'exécution `Stopped` natif des Container Apps : aucun réplica, aucun coût, et une connexion sur le port 2222 ne le réveille pas (le scale-to-zero seul le faisait). L'état n'est pas un attribut du `azurerm_container_app` : aucune dérive Terraform, `apps.tf` ne change que son commentaire.
- `.github/workflows/bastion.yml` (+ `scripts/ci/bastion.sh`) : `workflow_dispatch` `start|stop|status`, réservé à `BarbeRouss` et à `main` (étape « Guard »), environnement `prod` (OIDC existant). `start` démarre, publie la commande `ssh` dans le résumé, tient 55 min (`timeout-minutes: 60`), se reconnecte à Azure (le jeton OIDC ne survit pas à l'attente) puis arrête ; annuler le run arrête immédiatement. Cron toutes les 30 min : bastion en marche sans run `Bastion start` → arrêt + run en échec.
- `pipeline.yml` : job `bastion-stopped` (après `apply-prod`, non bloquant pour le DNS) remet le bastion à `Stopped` sauf session en cours ; sans effet si l'app n'existe pas (preprod #350, `bastion_enabled = false`).
- Documentation : `docs/azure-setup-guide.md` § 10 (procédure démarrer / se connecter / arrêter / vérifier), `specs/infrastructure.md`, `dbtools/README.md`, `e2e/fixtures/db.ts`, procédures RGPD et sécurité (gel de compte, restauration, violation). Aucune donnée, finalité ni sous-traitant ne change : registre et politique de confidentialité inchangés.
- Non vérifié localement (pas d'accès Azure) : comportement d'un `terraform apply` sur une app `Stopped`, droits `start`/`stop` de l'identité OIDC (Contributor attendu). À constater en production après merge.

## Recent Changes (2026-11-23) — .NET 11 étape 2 : EF Core 11, Npgsql 11 (#378, suite de #377)

- `Microsoft.EntityFrameworkCore` (+ `.Relational`, `.Design`, `.InMemory`, `.Tools`) et `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore` en 11.0.0 ; `Npgsql.EntityFrameworkCore.PostgreSQL` 11.0.0 ; `OpenIddict.EntityFrameworkCore` 7.8.0 → 7.9.0 (aligné sur `OpenIddict.AspNetCore`). Aucun paquet rc/preview.
- `Microsoft.EntityFrameworkCore.Design` ajouté au projet API (`PrivateAssets=all`) : `Microsoft.EntityFrameworkCore.Tools` 11 ne le tire plus en transitif et `dotnet ef -s src/HouseFlow.API` refuse sinon de démarrer.
- **Composant client `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` retiré** (sa 17 n'existe qu'en preview, la 13.6.5 est compilée contre EF 10). `Program.cs` enregistre le DbContext une seule fois, pour tous les environnements : `NpgsqlDataSourceBuilder` sur `ConnectionStrings:houseflow` (jeton Entra si la chaîne n'a pas de mot de passe), `AddDbContext` avec `SplitQuery` et `EnableRetryOnFailure()`. Le health check `AddDbContextCheck<HouseFlowDbContext>()` est ajouté partout (plus de condition `IsDevelopment()`).
- Aspire hébergement reste en 13.6.5 ; `Aspire.AppHost.Sdk` 13.5.4 → 13.6.5 (famille alignée). Aspire 17 : PR à part.
- `dependabot.yml` : bloc `ignore` de l'étape 1 retiré.
- Migrations : `dotnet ef migrations has-pending-model-changes` → aucun changement ; le snapshot n'est pas régénéré (seul l'en-tête `ProductVersion` reste en 10.0.14, sans effet). Les 20 migrations s'appliquent sur une base vide et depuis `AddOpenIddict` jusqu'à la dernière.
- Breaking changes Npgsql 11 relevés : PostgreSQL 16 ciblé par défaut (Azure, preview et CI sont en 16+) ; un échec `40001`/`40P01` pendant `SaveChanges` lève maintenant `DbUpdateConcurrencyException` avec la `PostgresException` en cause (le retry d'`EnableRetryOnFailure()` n'a pas été réexaminé à la main : c'est la suite d'intégration, dont l'acceptation d'invitation concurrente, qui le couvre ; `AuthService` ne rattrape `DbUpdateConcurrencyException` que pour une course de rotation perdue).

## Recent Changes (2026-11-19) — Socle .NET 11, étape 1 (#377, suite de #376)

- `net11.0` pour les 9 projets ; SDK `11.0.x` dans `pr.yml` / `pipeline.yml` ; images `sdk:11.0` / `aspnet:11.0` épinglées par digest (API, WebHost, devcontainer).
- Paquets en 11.0.0 : `Microsoft.AspNetCore.*` (JwtBearer, Components.*, DevServer, WebAssembly.Server), `Microsoft.Extensions.Http`, `Serilog.AspNetCore`. Les références explicites `Microsoft.Extensions.Configuration.Abstractions` et `Logging.Abstractions` d'`Application` sont retirées : en `net11.0` elles sont élaguées (NU1510), le framework les fournit.
- **EF Core reste en 10.0.15** (`Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.3 impose EF Core `< 11.0.0` ; la 11 n'existe qu'en rc). Étape 2 : #378. Aspire reste en 13.6.5 / SDK 13.5.4.
- **`OpenIddict.EntityFrameworkCore` repassé de 7.9.0 à 7.8.0** : la 7.9.0 expose un groupe de dépendances `net11.0` qui exige `Microsoft.EntityFrameworkCore.Relational >= 11.0.0` et casse la restauration avec Npgsql 10 ; la 7.8.0 n'a que le groupe `net10.0`, utilisé par les projets `net11.0`. À remonter en 7.9.x avec EF Core 11 (#378). Les autres paquets `OpenIddict.*` restent en 7.9.0.
- **NSwag** : `nswag.consolecore` 14.6.3 → 14.8.0 (seule version qui fournit un outil `net11.0` ; la 14.6.3 ne tourne pas sans runtime 10) et `"runtime": "Net110"` dans `nswag-dtos.json` / `nswag-controllers.json`. Le code généré ne change que par l'en-tête de version et des lignes vides.
- `dependabot.yml` : label `type:tech-debt` ; majeures ignorées pour `Microsoft.EntityFrameworkCore*`, `HealthChecks.EntityFrameworkCore`, `Npgsql*`, `Aspire*` jusqu'à #378.

## Recent Changes (2026-12-11) — Bascule de l'apex `houseflow.cloud` en HTTPS (#440)

- `instances/prod.tfvars` : `apex_redirect = true` (la bascule de #217 n'avait jamais été faite). Aucun code applicatif, aucune migration.
- Ordre de bascule corrigé dans `specs/architecture.md` : PR fusionnée, `plan-prod` relu (ajouts seulement), Julien supprime la redirection web OVH **juste avant** `approve-prod`, puis `approve-prod`.
- Credentials OVH : la spec décrit les 5 règles d'accès réelles du token restreint (ANO-101), sans accès à `/redirection`.

## Recent Changes (2026-11-13) — Apex `houseflow.cloud` servi en HTTPS et redirigé vers `www` (#217)

Le symptôme : `https://houseflow.cloud` coupait la connexion (la redirection web OVH ne sert que du HTTP).
Le mécanisme retenu (architect) est décrit dans `specs/architecture.md` § « Redirection apex → www » :

- **API** — `ApexRedirectOptions` (section `ApexRedirect`: `Host`, `Target`, validée au démarrage :
  hôte nu, cible `https://…` sans chemin, pas de boucle) et `ApexRedirectMiddleware` (308 vers
  `Target` + chemin + query, quelle que soit la méthode ; `Host` comparé sans casse ni port). Enregistré
  dans `Program.cs` avant `UseHouseFlowHttpEdge`, et seulement si `ApexRedirect:Host` est renseigné
  (dev, tests, previews : rien). Tests : `tests/HouseFlow.UnitTests/Http/ApexRedirectTests.cs`.
- **Terraform** — variable `apex_redirect` (`false` par défaut) : `environment` ajoute `A @` (IP statique
  du CAE) et `TXT asuid` à `dns_records`, la sortie `apex_custom_domain` et les variables
  `ApexRedirect__*` de la Container App ; `custom-domains` lie l'apex (`azurerm_container_app_custom_domain.apex`,
  `try()` pour un state antérieur) ; `ovh-dns-zone` accepte `subdomain = ""` pour un `A` seulement.
  `terraform fmt` et `validate` passent sur les trois racines (Terraform 1.9, `init -backend=false`).
- **Activation en trois temps** (voir la spec) : cette PR ne change rien en prod ; Julien supprime la
  redirection web OVH de l'apex à la main ; puis `apex_redirect = true` dans `prod.tfvars`.

## Recent Changes (2026-11-13) — Restes des previews Azure par PR (#361)

Documentation et commentaires seulement, aucun changement de comportement. La ligne « cookies » de la section
authentification cite les noms homelab des previews (`<n>.pr.houseflow.cloud` / `api-<n>.pr.houseflow.cloud`, même
site, `SameSite=Lax`). Le commentaire d'en-tête de `scripts/hooks/stop-ship-check.sh` ne liste plus les jobs de
`pipeline.yml` (liste périmée) ; celui de `pr.yml` ne compare plus l'E2E inter-sites aux previews. Les sections
historiques datées (#203, #223, #238…) restent telles quelles : c'est un journal.

## Recent Changes (2026-11-13) — Preview homelab : plafond supprimé

Décision de Julien (2026-11-13 09:00) : plus de notion de plafond de previews. `preview.yml` n'a plus `MAX_PREVIEWS`,
l'entrée `max_previews`, l'étape « Plafond de previews » ni la sortie `status` du job `deploy` ; `report` ne traite plus
que le déploiement réussi. Chaque PR obtient sa preview sur ses événements ; le garde-fou est l'alerte
`PreviewHostMemoryHigh` (mémoire de la LXC > 85 %). Docs alignées : `deploy/preview/README.md`,
`docs/design/02-previews-homelab.md`, `docs/azure-setup-guide.md`. La PR #362 (file d'attente du plafond) devient sans objet.

## Recent Changes (2026-11-13) — E2E `quick-check` : sonde Hot Reload ignorée

`e2e/tests/quick-check.spec.ts` échouait sur plusieurs PR (#343, #344, #345) à cause de l'erreur console
`404 /_framework/dotnet-browser-tools/hot-reload-settings.json` : le serveur de dev (`dotnet run`, Debug) laisse le client
.NET Hot Reload chercher ce fichier, qui n'existe pas. Le filtre d'erreurs console ignore désormais ce seul 404 (URL +
statut), comme le 401 du rafraîchissement de session au démarrage ; toute autre erreur reste bloquante.

Même PR, décision de Julien (2026-11-13 07:10) : plafond des previews homelab `MAX_PREVIEWS` relevé de 5 à 20 dans
`preview.yml` (mesuré : 5 previews = 1,2 Gio sur les 6 Gio de la LXC, soit ≈ 4,8 Gio pour 20 ; alerte
`PreviewHostMemoryHigh` à 85 %). Docs alignées : `deploy/preview/README.md`, `docs/design/02-previews-homelab.md`,
`specs/architecture.md`.

## Recent Changes (2026-11-13) — Pinning des actions : commentaire de version d'`actions/checkout` (#158)

`actions/checkout@3d3c42e5…` est le SHA du tag `v7.0.1` ; ses 22 occurrences dans `.github/workflows/` étaient
commentées `# v4` à tort. Seul le commentaire change (`# v7.0.1`), aucun SHA ni version. Vérifié via
`gh api repos/<action>/git/ref/tags/<tag>` (tags annotés déréférencés) : les 13 couples action/SHA/tag des
workflows concordent. Contrôle : `grep -rnE "uses: .*@v[0-9]" .github/` ne renvoie rien.

## Recent Changes (2026-11-13) — Retrait de la preview Azure par PR (#353, 4/4 de #348)

Décision de Julien (2026-11-12 23:55) : MCP d'abord, la preprod Azure (#350) est **reportée**. Plutôt que de
réserver le code des anciennes previews à la preprod, il est supprimé ; #350 le reconstruira depuis l'historique git.

- **Supprimés** : `.github/workflows/pr-preview.yml` (build, `terraform apply`, job DNS OVH par PR, commentaire,
  label `preview` côté Azure, cleanup), `.github/workflows/reaper.yml`, `scripts/ci/destroy-environment.sh`,
  `infrastructure/terraform/environment/instances/pr.tfvars`.
- **Avant la suppression** : le reaper a été lancé une fois (`rg-houseflow-pr-339/-341/-342/-344/-345/-346`), puis les
  restes ont été détruits à la main par CI (`rg-houseflow-pr-354`, `-356`, state `environment-pr-225/-354/-356.tfstate`) ;
  aucun enregistrement OVH `pr-*` n'existait ; les versions GHCR `pr-<n>` des paquets `houseflow-api` et
  `houseflow-dbtools` (115) ont été purgées. Les previews du homelab (`houseflow-preview-*`) ne sont pas touchées.
- **Conservé volontairement** : toute la logique `is_permanent` / `expires_at` de la racine `environment` (tag `ttl`,
  job `restore`, scale-to-zero…) et les racines `dns` / `custom-domains`, partagées avec la production : les retirer
  ne peut pas être prouvé sans diff de `terraform plan` prod, qui n'est exécuté que par `pipeline.yml` au merge, et
  la preprod (#350) en a besoin. Seuls les commentaires ont été réalignés.
- Docs : `specs/architecture.md`, `specs/infrastructure.md`, `docs/azure-setup-guide.md`, `CLAUDE.md`,
  `infrastructure/rbac/README.md`, `dbtools/README.md` décrivent « previews homelab, prod Azure, preprod à venir (#350) ».

## Recent Changes (2026-11-12) — Entretien à date fixe (#294)

- Nouveau mode de planification par type d'entretien. `Maintenance` gagne `ScheduleMode` (`AfterLastTime` = 0 par défaut, `FixedDate` = 1, entier),
  `AnchorDay` (1–31) et `AnchorMonth` (1–12), nullables. Migration additive `AddMaintenanceFixedDateSchedule` : les lignes existantes passent
  en `AfterLastTime`, rien ne change pour elles.
- **Règle de calcul** (`Application/Common/MaintenanceSchedule.cs`, objet valeur pur, seule source de « dernière intervention → échéance » et de la
  longueur de période pour la fenêtre R1) : en `FixedDate`, les occurrences sont le `anchorDay` de chaque mois (mensuel) ou de chaque 3 / 6 / 12 mois à
  partir de `anchorMonth`. Un entretien couvre l'occurrence la plus proche de sa date (la prochaine à égalité), l'échéance est l'occurrence suivante.
  Le jour est recalculé par occurrence (`min(anchorDay, jours du mois)`), jamais par `AddMonths` enchaînés, donc pas de dérive en fin de mois.
  Sans historique : « Plus ancien » = date de création (en retard), sinon première occurrence à partir de la base stockée (création + 30 j).
  Fenêtre « à faire » = 10 % de l'écart échéance → occurrence suivante. Texte de référence : `specs/requirements.md` § Mode de planification.
- `MaintenanceSnapshot` porte `ScheduleMode` / `AnchorDay` / `AnchorMonth` (paramètres positionnels **obligatoires**, pour que le compilateur
  signale une projection SQL oubliée) et expose `Schedule`. Projections mises à jour : `DeviceService` (×2), `MaintenanceService` (×2, dont
  `GetAllTasksAsync`), `HouseService` (×2, `(ScheduleMode?)` côté jointure externe), `MaintenanceSnapshot.From`, export de compte.
  `IMaintenanceCalculatorService.CalculateStatus(due, today, MaintenanceSchedule)` est la surcharge de référence.
- API (additif) : `scheduleMode`, `anchorDay`, `anchorMonth` sur `CreateMaintenanceRequest`, `UpdateMaintenanceRequest`, `Maintenance`,
  `MaintenanceWithStatus` et `DueDate` ; `specs/openapi.yaml` (schéma `ScheduleMode`) et `Generated/Contracts.g.cs` à jour. Validation 400
  (`MaintenanceSchedule.Validate`, pour la mise à jour sur l'état **fusionné** avec l'existant) : `FixedDate` seulement en Monthly / Quarterly /
  Semestrial / Annual, pas de `customDays` / `customMonths`, `anchorDay` obligatoire, `anchorMonth` obligatoire sauf en Monthly (où il est refusé),
  30 février refusé ; `AfterLastTime` n'accepte aucun ancrage. Une mise à jour qui repasse en `AfterLastTime` efface l'ancrage ; passer de
  Quarterly/Annual à Monthly en `FixedDate` abandonne le mois stocké. Export CSV (`maintenances.csv`) : colonnes `scheduleMode`, `anchorDay`,
  `anchorMonth` ; l'export de compte les contient aussi. Aucune donnée personnelle nouvelle.
- Front : `MaintenanceModal` (choix des deux modes avec phrase d'aide, jour + mois, fréquences limitées à 1 mois / 3 mois / 6 mois / 1 an, erreurs
  sous le champ à l'enregistrement), `MaintenanceRow` (rythme « Le 1er de chaque mois » + pastille « À date fixe » sur P10), `PeriodicityRules` /
  `InitialDueRules` (mirroir du calcul serveur), clés i18n `maintenance.fixed*`, `typeModal.mode*` / `anchor*`.
- Tests : `MaintenanceFixedDateScheduleTests` (calculateur + validation) et `FrontendRulesTests` (mêmes cas côté client) ; intégration
  `FixedDateScheduleTests` (création, 400, mise à jour, même échéance sur détail appareil / liste / maison / dashboard / tâches à venir) ; E2E
  `maintenance.spec.ts` (« M4 « À date fixe » »). Intégration et E2E ne sont exécutés qu'en CI (règle de la VM).
- À vérifier par une PR ultérieure : si les outils MCP en lecture (#310) exposent la périodicité, ils doivent exposer le mode.

## Recent Changes (2026-11-12) — Previews du homelab : workflow `preview.yml` (#352, 2/4 de #348)

Livré dans la même PR que #351 (une seule PR, `deploy/preview/` + `preview.sh` + workflow : sinon elle ne pourrait pas passer sa propre CI). `pr-preview.yml` (Azure) ne tourne plus à chaque PR : label `preprod` ou `workflow_dispatch` (`pr_number`) seulement, jusqu'à #350/#353.

- **`.github/workflows/preview.yml`** (`pull_request` opened/synchronize/reopened/closed + `workflow_dispatch`) :
  `resolve` (hébergé : numéro, commit, éligibilité) → `build` (`ubuntu-24.04-arm`, 3 images `linux/arm64` natives →
  `ghcr.io/barberouss/houseflow-preview-{api,web,dbtools}:pr-<n>`, cache `type=gha`, `provenance`/`sbom` désactivés)
  → `deploy` (`runs-on: houseflow-preview`, environnement `preview-homelab`) → `report` (label `preview`, commentaire
  unique). `deploy` : login GHCR par `GITHUB_TOKEN`, dump en OIDC
  (`id-houseflow-dumps-reader`) seulement si la preview n'a jamais été déployée, `preview.sh up`, puis **vérification
  que le front, `appsettings.json` et `/health` répondent à travers le Traefik local** (échec sinon). `concurrency`
  par PR (`preview-<n>`, annulation). À la fermeture : `cleanup-preview` (`preview.sh down`, script de la branche par
  défaut) et `cleanup-registry` (label, versions GHCR `pr-<n>` via `scripts/ci/purge-preview-images.sh`).
- **`.github/workflows/preview-reaper.yml`** (horaire) : `preview.sh reap` (TTL `PREVIEW_TTL_HOURS`, 168 h), `down` des
  PR fermées, purge GHCR des PR fermées et des versions sans tag > 1 jour.
- **Sécurité du runner** (dépôt public, runner persistant, label unique `houseflow-preview`) : condition
  `head.repo.full_name == github.repository` sur chaque job du runner et sur le build ; jamais `pull_request_target` /
  `issue_comment` / `workflow_run` ; `scripts/ci/check-self-hosted-guard.sh` (yq + jq) appelé par le job
  `Self-hosted Runner Guard` de `pr.yml`, testé sur `scripts/ci/testdata/self-hosted-guard/` ; `.github/actionlint.yaml`
  déclare le label. Aucun secret du dépôt : variables `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`,
  `DUMPS_READER_CLIENT_ID` de l'environnement `preview-homelab` (`docs/azure-setup-guide.md` §5b).
- Docs : `docs/design/02-previews-homelab.md` (ADR), `specs/architecture.md`, `deploy/preview/README.md` (réglages
  GitHub à relever par Julien/Vision), `CLAUDE.md` (label `preview` posé par `preview.yml`).

## Recent Changes (2026-11-12) — Previews de PR sur le homelab : pile docker compose (#351, 1/4 de #348)

Décision de Julien du 2026-11-12 : les previews de PR quittent Azure (capacité épuisée) pour la LXC
`houseflow-preview` (arm64, homelab) ; Azure ne garde que la preprod et la prod. Cette PR livre la pile
et un script utilisable à la main ; le workflow est #352 (livré dans la même PR).

- **`deploy/preview/compose.yaml`** : un projet `pr-<n>` (`PR_NUMBER`) — `postgres` (`postgres:16-alpine`, digest
  de dbtools), `restore` (dbtools, one-shot), `migrate` (l'image API en `--migrate`, rejoué à chaque `up` :
  les migrations de la branche s'appliquent sur les données restaurées), `api`, `web`. Aucun `build:` ni
  `ports:` ; images `ghcr.io/barberouss/houseflow-preview-{api,web,dbtools}:${IMAGE_TAG:-pr-<n>}`. `api` et
  `web` rejoignent le réseau Docker externe `previews` (`PREVIEW_NETWORK`) et portent les labels Traefik
  (forme **liste** : les clés d'une table `labels:` ne sont pas interpolées). `postgres` n'est pas sur ce réseau.
- **`scripts/preview/preview.sh`** `up | down | ls | reap` : état dans `$PREVIEW_ROOT/pr-<n>/` (`.env` 0600 des
  secrets générés au premier `up`, `dump/`, `last-deploy`). `up` tire les images (jamais de build),
  copie le dump, `compose up --wait`. `PREVIEW_HOMELAB_PROXY` (adresse du Traefik du homelab) est obligatoire.
- **`dbtools restore`** : `DUMP_FILE` (fichier local, supprimé en sortie, aucun appel Storage) et `PG_PASSWORD`
  (mot de passe, `PGSSLMODE=disable`). Sans eux : comportement Entra inchangé.
- **`HttpEdge`** : `HttpEdgeOptions` (`HttpEdge:TrustedProxyNetworks`, `HttpEdge:ForwardLimit`) ; défauts =
  `100.64.0.0/10` et 1 (Azure inchangé). La preview pose le sous-réseau du réseau Docker + le Traefik du
  homelab et `ForwardLimit=2` : l'IP cliente et le schéma https viennent de `X-Forwarded-*` à travers deux proxys.
- Piège : un Traefik < 3.6 ne parle pas à Docker 29 (« client version 1.24 is too old »).
- RGPD : fiche TR-07 du registre mise à jour (dump restauré sur une machine de l'éditeur, TTL 7 jours).

## Recent Changes (2026-11-11) — Deux connexions simultanées du même compte (#215)

`POST /auth/login` (et `/auth/register`) renvoyait parfois 500 : `AuthService.StartSessionAsync` supprimait les refresh tokens obsolètes / évincés par `RemoveRange` + `SaveChangesAsync`, et deux requêtes concurrentes ciblaient les mêmes lignes — la seconde levait `DbUpdateConcurrencyException` (jeton `xmin`). La purge est désormais un `DELETE` ensembliste (`ExecuteDeleteAsync`, idempotent) sur PostgreSQL ; le `RemoveRange` suivi n'est conservé que pour le provider in-memory des tests unitaires (même motif que `LastLoginAt`). Comportement d'éviction inchangé. Test d'intégration : `SessionHardeningTests.Login_ConcurrentLoginsOfAFullAccount_AllSucceedWithAUsableSession`.

## Recent Changes (2026-11-12) — Previews en Belgique Centre (`belgiumcentral`), PostgreSQL en `B_Standard_B1ms`

- westeurope refuse la création du serveur PostgreSQL des previews (`SkuNotAvailable`, B1ms comme B2s : capacité épuisée, alors que
  l'API de capacités ne montre aucune restriction). France Sud (premier choix de Julien) est une région à accès réservé :
  `LocationNotAvailableForResourceGroup` sur notre abonnement. Décision de Julien (2026-11-12) : essayer Belgique Centre avec B1ms
  (pas de surcoût de SKU ; B2s/B2ats_v2 écartés, ce dernier est de toute façon rejeté par le provider `azurerm` ~> 4.0).
- `infrastructure/terraform/environment/instances/pr.tfvars` : `location = "belgiumcentral"`. La prod garde le défaut `westeurope`
  (`variables.tf`), `prod.tfvars` et `pipeline.yml` ne bougent pas.
- Nouvelle variable `swa_location` (défaut `westeurope`) pour la Static Web App : le service n'existe que dans westus2, centralus,
  eastus2, westeurope et eastasia ; le reste du resource group suit `location`.
- Non vérifié : disponibilité de B1ms et de Container Apps en Belgique Centre. Les ressources partagées (Key Vault, identités,
  storage des dumps, zone DNS) restent en westeurope. À valider par la preview de la PR #347 : création du serveur B1ms et accès
  inter-régions au Key Vault / aux dumps.

## Recent Changes (2026-11-13) — Page « Collaborateurs » P14 (#157)

`GET /api/v1/collaborators` (livré par #73) était orphelin : la page `/{locale}/collaborators` (`Features/Houses/CollaboratorsPage.razor`)
l'appelle via `ApiService.GetAllCollaboratorsAsync` (modèles `AllCollaboratorsResponse` / `HouseCollaborators` dans `Api/Dtos.cs`).
- **Lecture seule** : un bloc par maison possédée (titre → P09), une ligne par membre (nom, e-mail, `HouseRoleLabels`, date d'ajout)
  et par invitation en attente (e-mail + « Invitation en attente ») ; le jeton de l'invitation n'est jamais affiché. Toute action
  reste dans M5, depuis la maison. Aucune API modifiée.
- **Accès** : l'API répond 200 + `houses: []` à qui ne possède aucune maison (y compris un simple membre) ; la page affiche alors
  `ErrorPage Code=403` (`data-testid="collaborators-forbidden"`, comme `/admin`). Un non-connecté est renvoyé vers la connexion par
  `DashboardLayout`. Propriétaire sans membre ni invitation → état vide (`collaborators-empty`) qui renvoie vers P08.
- **Point d'entrée** : lien secondaire « Voir les collaborateurs » (`collaborators-link`) sur P08, visible si au moins une maison du
  caller a `userRole == Owner` ; la navigation principale reste à deux entrées (C1).
- Tests : intégration `MemberTests` (non-propriétaire → liste vide, isolation entre propriétaires, invitation en attente) ; E2E
  `e2e/tests/collaborators.spec.ts`.

## Recent Changes (2026-11-11) — OpenAPI : `DELETE /oauth/authorizations/{id}` idempotent (#337)

`specs/openapi.yaml` documente désormais que `revokeOAuthAuthorization` renvoie `204` aussi pour un consentement déjà révoqué (écran « Applications connectées » ouvert dans deux onglets) ; `404` reste réservé à un id inconnu ou à un consentement d'un autre utilisateur. Aucun changement de comportement ; couvert par `OAuthRevocationTests.RevokingTwice_IsIdempotent_…`.

## Recent Changes (2026-11-11) — Revue RGPD annuelle ouverte automatiquement (#274)

- `.github/workflows/gdpr-annual-review.yml` : `schedule:` annuel (`23 7 3 9 *`, minute non nulle) + `workflow_dispatch:` (`year`,
  `control`, `dry_run` — vrai par défaut en manuel, jamais en cron). `permissions: issues: write, contents: read`, aucun accès
  Azure. Le cron annuel ne se teste pas : **l'exécuter à la main chaque année** (`docs/gdpr/README.md` § 6.3).
- La logique est dans `scripts/ci/gdpr-annual-review.sh` (`--dry-run`, `--year`, `--control`), lançable en local — un workflow absent
  de `main` ne peut pas être déclenché. Elle crée la milestone `Revue RGPD <année>` puis **une issue par fichier** de
  `.github/gdpr-controls/*.md` (7 gabarits = les 7 contrôles du § 6.3), labels `type:tech-debt` + `security` + `priority:medium` (pas de
  nouveau label, `CLAUDE.md` inchangé : la milestone distingue ces issues).
- **Idempotence** : la milestone de l'année est la clé (existante → rien créé). `--control` ouvre un seul contrôle, seulement si
  son titre n'existe pas déjà dans la milestone (reprise après un cycle interrompu). Les gabarits sont validés avant toute création.
- Gabarit : 1re ligne `# Titre`, jetons `{{year}}` et `{{blob}}` ; chaque issue porte en critère d'acceptation **la ligne de preuve
  exacte** (tableau d'historique de la procédure + tableau du § 6.3), car une clôture sans date dans le dossier ne prouve rien.
  Exercice de violation : prérequis bloquant en tête (compte du guichet APD). Validité des DPA : liste DPF consultée à la main.
  Test de restauration : reste manuel (il duplique la production).
- Après la fusion, aucun cycle réel n'est lancé sans demande de Julien (le cycle 2026 se déclenche à sa demande).

## Recent Changes (2026-11-13) — Outils MCP d'écriture : interventions et appareils (#306)

En plus de `log_intervention`, `HouseFlowTools` expose `update_intervention`, `create_device` et `update_device`
(scope `houses:write`, `ReadOnly = false`, `Destructive = false`; **aucune suppression via MCP**). Ils appellent
`IMaintenanceService.UpdateInterventionAsync` / `IDeviceService.CreateDeviceAsync` / `UpdateDeviceAsync` : mêmes
règles et même contrôle d'accès que l'API REST (un foyer inaccessible = « introuvable »). Les services REST *remplacent*
les champs optionnels : en modification, le tool relit la valeur courante (`GetDeviceInterventionsAsync`,
`GetDeviceDetailAsync`, déjà soumis au contrôle d'accès) pour qu'un argument omis signifie « inchangé » ; chaîne vide =
effacer notes / fournisseur / marque / modèle. Validation stricte côté tool (helpers `ParseDay`, `CheckCost`,
`CheckLength`) ; le plafond du coût passe à 1 000 000 € pour `log_intervention` aussi (règle REST de la modification).
`create_device` ne crée pas de type d'entretien (ajouté depuis l'application). Audit : ligne `McpTool`/`McpCall` + audit
habituel de l'entité (`Intervention`, `Device`). RGPD : fiche TR-09 (registre v1.7) et politique de
confidentialité en version 2026-11-13 (`GdprPolicy.CurrentPolicyVersion`, `LegalConstants.PolicyVersion`), pas de
nouvelle donnée ni de nouveau destinataire. Tests : `McpServerTests` (scope lecture seul refusé, isolation entre foyers,
validation, champs inchangés, audit) — exécutés par la CI.

## Recent Changes (2026-11-11) — Conformité RGPD de l'accès MCP (#307)

- **Documentation** : fiche `TR-09` du registre (finalité, données lues/écrites, base Art. 6(1)(b) — le consentement OAuth est une autorisation technique —, fournisseur du client IA = destinataire de choix, non sous-traitant, transfert éventuel hors EEE à l'initiative de l'utilisateur), lignes 10-11 de la politique de conservation, `subprocessors.md` 1.1. Politique de confidentialité FR/EN en version `2026-11-11` (`GdprPolicy.CurrentPolicyVersion` + `LegalConstants.PolicyVersion` ; **chaque utilisateur doit ré-accepter**). Texte légal : validation de Julien avant fusion.
- **`DataRetentionJob`** : trois règles OAuth, `ExecuteDelete` par lots comme les autres (sans passer par `PruneAsync`, qui passerait hors du pattern du job) — jetons expirés ou révoqués/consommés depuis plus de 30 jours (`RevokedRefreshTokenRetentionDays`), autorisations révoquées sans jeton restant, clients enregistrés anonymement sans autorisation valide depuis plus de `UnusedOAuthClientRetentionDays` (30, date lue dans `client_id_issued_at`). Jamais un client ni un consentement valide. `DeleteInBatchesAsync` est générique sur le type de clé (les ids OpenIddict sont des `string`).
- **Port `IOAuthAccountData`** (Application) implémenté par `Infrastructure/OAuth/OAuthAccountData` : `DeleteAllAsync` (appelé dans la transaction de `DeleteAccountAsync` ; le jeton d'accès non expiré est refusé aussitôt par la validation des entrées de jeton) et `ListConnectedApplicationsAsync` (export : `connectedApplications` + `connected_applications.csv`, jamais de jeton). Noms des propriétés JSON OpenIddict partagés dans `Application/OAuth/OAuthProperties`.
- Les lignes d'audit `McpTool` suivent déjà l'anonymisation (1 an) et la purge (3 ans) : les règles ne filtrent pas sur `EntityType` — prouvé par `OAuthRetentionTests`.

## Recent Changes (2026-09-30) — Entretien mensuel « pending » juste après réalisation (#292)

`MaintenanceCalculatorService` : la fenêtre « à venir » (statut `pending`) était fixe à 30 jours, or l'échéance d'un mensuel est à +1 mois — un entretien tout juste fait restait donc `pending`. La fenêtre « à faire » (R1) vaut désormais 10 % de la période (`IMaintenanceCalculatorService.DueSoonWindowRatio` ; côté web `StatusRules.DueSoonWindowRatio`, min. 1 jour) : ≈ 3-4 j mensuel, 9 j trimestriel, 18 j semestriel, 37 j annuel. Logique unique `CalculateStatus` partagée par le statut, les scores et le DTO.

## Recent Changes (2026-11-06) — Dependabot : mises à jour groupées

`.github/dependabot.yml` : un groupe `<écosystème>-minor-patch` (`patterns: ["*"]`, `update-types: minor, patch`) par
écosystème (nuget, npm `/src/HouseFlow.Web`, npm `/e2e`, github-actions) → une seule PR hebdomadaire par écosystème.
Les mises à jour **majeures** ne sont pas groupées : une PR individuelle chacune (dépendance majeure = décision de Julien).
Planning (lundi) et labels inchangés.

## Recent Changes (2026-11-06) — `claude-issue.yml` removed (decision of 2026-11-05)

Decision of Julien (2026-11-05): the `claude`-label routine is replaced by the team of agents (product, architect,
dev, review) driven by `hf-dispatch`. No issue; the decision is referenced in the PR.

- `.github/workflows/claude-issue.yml` deleted: the `claude` label no longer fires anything. The routine
  « Correction issue HouseFlow » is hosted outside the repo and the `CLAUDE_ROUTINE_TOKEN` repository secret is now unused
  — disabling the routine and deleting the secret is up to Julien (outside the repo).
- `CLAUDE.md` updated: `claude` label abandoned, the `<!-- claude-routine:auto -->` marker (anti-loop guard of that
  workflow) and `set_session_title` convention dropped, Phase 2 now describes the automated agent (questions via issue
  comment + `needs:*` label), branches `feature/<n>-<subject>`.
- `docs/gdpr/subprocessors.md` and `rights-requests-log.md`: references to the workflow reworded; conclusion unchanged
  (the repo holds no user personal data, so an agent reading it is not a processor). No user-facing change, no policy
  version bump.
- The older entries below (2026-09-12, 09-14, 09-16, 09-24) describing the routine are kept as history.

## Recent Changes (2026-11-11) — Émetteur OAuth et ressource MCP fixés en production (#333)

- `infrastructure/terraform/environment/apps.tf` : le local `oauth_env` ajoute `OAuth__Issuer=https://<api_fqdn>` et `OAuth__Resources__0=https://<api_fqdn>/mcp` au conteneur de l'API **uniquement si l'instance est permanente** (`local.is_permanent`, comme `api_min_replicas`). Un environnement de PR ne les porte pas : l'émetteur et la ressource sont déduits de son hôte `api-<n>.pr.houseflow.cloud` (previews du homelab, #354).
- Valeurs publiques, aucun secret, aucun Key Vault, 0 $. Vérifié : `terraform validate` et `fmt` OK, évaluation de l'expression avec et sans `expires_at`. Après déploiement de la prod : `curl` des deux `/.well-known/*` et d'un `POST /mcp` sans token (critères de l'issue).

## Recent Changes (2026-10-09) — MCP write tool `log_intervention` (#306)

First write tool of the MCP server (`HouseFlowTools.LogIntervention`): records an intervention on a maintenance type
through `IMaintenanceService.CreateInterventionAsync`, so the REST rules apply (household access, `canLogInterventions`,
costs hidden for tenants without `canViewCosts`, date not in the future). It checks the `houses:write` scope
(`McpCaller.BeginAsync`) and is annotated `ReadOnly = false, Destructive = false`. Inputs are validated strictly in the
tool (date `yyyy-MM-dd`, cost 0..10M, provider ≤ 200, notes ≤ 2000) because the REST validation attributes do not run on a
direct service call. No deletion through MCP. Audit: the `McpTool`/`McpCall` row (tool name) plus the usual
`Intervention` audit entry written under the token's user. `/mcp` still requires `houses:read` in addition (a
write-only token gets 403, consistent with the consent screen). Tests: `McpServerTests` (17).

## Recent Changes (2026-10-09) — MCP server over Streamable HTTP (#305)

`HouseFlow.API` serves an MCP server on **`/mcp`** (`ModelContextProtocol.AspNetCore` 1.4.1, stateless Streamable HTTP;
code in `src/HouseFlow.API/Mcp/`). Connect Claude with the custom connector URL `https://<api>/mcp` — OAuth is discovered
via `/.well-known/oauth-protected-resource` (RFC 9728; also `…/mcp` suffix), which names the AS of #304.
- **Auth**: policy `McpRead` on the OpenIddict Validation scheme only (REST JWT / API keys → 401; OAuth tokens → 401 on the REST API);
  requires audience = `OAuthResources.Allowed` and scope `houses:read` (403 otherwise). A 401 carries
  `WWW-Authenticate: Bearer resource_metadata="…"` (added in `McpSetup`, response `OnStarting`).
- **Tools** (`HouseFlowTools`, read-only annotated, paginated `limit` 1-50 / `offset`): `list_houses`, `get_house`,
  `list_devices`, `get_device`, `list_interventions`, `list_due_dates`. They call the Application services with the token's
  subject, so household access control is the REST API's; denied = not found. Each re-checks its scope (`McpCaller.BeginAsync`).
- **Audit**: `McpCaller` writes one `AuditLogs` row per call (`McpTool` / tool name / `McpCall`, user, IP, user agent) — never token or data.
- **Tests**: `tests/HouseFlow.IntegrationTests/Mcp/McpServerTests.cs` (401, 403, isolation, every tool, pagination, audit, metadata).
- Write tools (`houses:write`) are #306. In production set `OAuth__Issuer` and `OAuth__Resources__0` before enabling `/mcp`.

## Recent Changes (2026-11-11) — Client ID Metadata Documents (#308)

A `client_id` that is an https URL (`https://claude.ai/.well-known/oauth-client-metadata`) is downloaded and turned into an
OpenIddict application, so that the consent screen can show the client's **verified origin** (host of the `client_id`)
instead of the anti-phishing warning. Design and rules: `specs/architecture.md` § « Client ID Metadata Documents ».
- **Application** (`OAuth/ClientIdMetadataDocuments.cs`): `ClientIdMetadataUrl.TryParse` (https, 443, DNS host, path, ≤ 100
  chars = the `ClientId` column), `ClientMetadataDocumentValidator` (DCR rules + `client_id` == URL + https redirect URIs on
  exactly the host of the `client_id`), `ClientMetadataCachePolicy` (TTL 5 min – 1 h, negative cache 1 min),
  `OutboundAddressPolicy.IsPublic` (SSRF filter, incl. Azure wireserver `168.63.129.16` and IPv4-mapped IPv6).
- **Grant types in a document** are filtered (`ClientIdMetadataDocument.ToRegistrationRequest`): unhandled ones (Claude `jwt-bearer`,
  VS Code `device_code`) are ignored, the document is refused only without `authorization_code`; the DCR stays strict. Unit tests use the
  real Claude and VS Code documents.
- **Infrastructure** (`OAuth/ClientMetadataDocumentFetcher`): dedicated `SocketsHttpHandler` — `ConnectCallback` resolves,
  refuses if any address is non-public, connects to the checked address; no redirect/proxy/cookie/decompression; 200 +
  `application/json`, 16 KB counted as read, 5 s; rate limits 10/min per caller IP and 6/min per URL (in memory, per replica).
- **API**: `ClientMetadataDocumentHandler` (OpenIddict `ValidateAuthorizationRequestContext`, ordered before
  `Authentication.ValidateAuthentication`, which runs `ValidateClientId`) → `ClientMetadataProvisioner` creates/updates the application (`cimd`, `cimd_fetched_at`,
  `cimd_expires_at` properties = the cache; refresh only on `/connect/authorize`, fail closed; `/connect/token` never
  downloads). `OAuthClientDescriptors.Apply` is shared with the DCR. Metadata `client_id_metadata_document_supported`.
  `GET /api/v1/oauth/clients?clientId=…&redirectUri=` (query, #389) returns `verifiedClientOrigin` (CIMD client + https redirect on the
  host of the `client_id` + registered redirect URI; never for DCR or loopback). No migration.
- **`client_id` URL**: superseded by #389 — the id travels in the query string (a `%2F` in a path segment is decoded by the production ingress, 404 before Kestrel). Integration test `AUrlClientId_EncodedInTheQuery_IsFoundAndShownAsVerified` (client re-keyed under a URL, flagged `cimd`).
- **Web**: `OAuthConsent.razor` shows the « identité vérifiée » badge (`oauth.consent.verified*`) in place of the warning.
- **Tests**: unit (`OAuth/ClientMetadata*Tests`, `OutboundAddressPolicyTests`, `ClientIdMetadataUrlTests`) with the
  downloader stubbed and the OpenIddict manager mocked; integration `OAuthClientIdMetadataTests` (discovery flag, SSRF
  refusals through the real handler, never a redirect) — the API runs in its own Aspire process and refuses loopback, so a
  document cannot be served to it; E2E: badge with the consent API answer simulated by `page.route`.

## Recent Changes (2026-10-09) — OAuth 2.1 authorization server for MCP clients (#304, OpenIddict)

HouseFlow.API is now an OAuth 2.1 **Authorization Server** (OpenIddict 7.7.1, EF Core stores in `HouseFlowDbContext`) so
that public MCP clients (Claude) access a user's data without any password or long-lived token. The MCP server itself
(resource server, `/mcp`) is #305; RGPD register / retention is #307. Design: `specs/architecture.md` § *Authentification
OAuth 2.1*; contract: `specs/openapi.yaml` (tag `OAuth`).
- **Protocol endpoints** (outside `/api/v1`, OpenIddict passthrough → `OAuthConnectController`): `GET|POST /connect/authorize`,
  `POST /connect/token`, `GET /connect/userinfo` (`{ sub, scope }`), `POST /connect/revocation` (RFC 7009, OpenIddict),
  `POST /connect/register` (anonymous DCR, RFC 7591), metadata `/.well-known/oauth-authorization-server` =
  `/.well-known/openid-configuration` (announces `registration_endpoint`, `token_endpoint_auth_methods_supported: ["none"]`,
  `code_challenge_methods_supported: ["S256"]`).
- **Flows**: authorization code + **PKCE S256 only** (`plain` removed from `CodeChallengeMethods`), refresh tokens with strict
  rotation (`SetRefreshTokenReuseLeeway(0)`: a replayed refresh token is refused and every token of the authorization revoked,
  the consent stays). No implicit / password / client credentials. Lifetimes (`OAuthOptions`, validated at startup): access
  15 min (encrypted JWE, opaque), code 5 min, refresh 30 days sliding, `oauthSession` cookie 10 min.
- **Clients**: DCR only, public (`token_endpoint_auth_method: none`, never a secret), `client_id` = 32 random hex chars (no
  `hf_` prefix: that marks API keys), consent `Explicit`, PKCE required. Redirect URIs (`RedirectUriPolicy`): `https://` on a
  non-loopback host, or `http://` on `127.0.0.1` / `[::1]` / `localhost` (any port — loopback-only clients are `Native`);
  never a fragment, user info, another scheme, a non-ASCII character (look-alike hosts: `IdnHost` is what the screens show) or
  a HouseFlow host (the API as reached, the issuer, the resources, `WebBaseUrl` — a client cannot pose as HouseFlow). `client_name` ≤ 100 chars, no control / bidi characters. Errors
  `invalid_redirect_uri` / `invalid_client_metadata` (RFC 7591 JSON, not ProblemDetails). 5/min per IP in Production/Staging.
- **Scopes**: `houses:read`, `houses:write` (registered in code, `OAuthScopes`); `offline_access` is added by the server to
  every code flow of a client registered with the `refresh_token` grant, never shown to the user. A request without any
  HouseFlow scope defaults to the client's registered scopes (RFC 6749 §3.3), spelled out in the consent `returnUrl`.
- **Audience (RFC 8707)**: `OAuth:Resources` if set, else `{scheme}://{host}/mcp` (`OAuthResources`); the `resource`
  parameter must match, checked at authorize (a **400 JSON** `invalid_target`, never a redirect to an anonymously registered
  client — RFC 9700 §4.11.2) and at token/refresh (`invalid_target`, never wider than the grant).
  An OAuth access token is refused by the REST API and by `/api/v1/oauth/*`, and the API's JWT by `/connect/userinfo`.
- **Keys** (`OAuthKeyDerivation`): HS512 signing and A256KW encryption keys derived from `Jwt:Key` with HKDF-SHA512 — same on
  every replica and restart, nothing to provision; `AddEphemeralSigningKey()` (RSA) only satisfies OpenIddict's startup check
  (ID0086) and signs nothing (no id_token is ever issued — `IssuedTokens_AreProtectedByTheKeysDerivedFromTheJwtKeyAlone`).
  Rotating `JWT__KEY` invalidates every OAuth token (breach procedure updated).
- **Who the user is on `/connect/authorize`**: the `oauthSession` cookie (`OAuthSessionCookie` / `OAuthSessionToken`): a
  10-min HS256 JWT signed with `Jwt:Key`, audience `HouseFlowOAuthSession` + claim `purpose=oauth_session` (never
  interchangeable with the API access token), a **session cookie** (no `Max-Age`: the JWT `exp` bounds it, and it does not
  outlive the browser), `HttpOnly`, `Path=/connect`, `SameSite` from `Auth:CookieSameSite`, `Secure` by the refresh cookie's
  rule (`RefreshTokenCookie.RequiresSecure`). Set by `POST /api/v1/oauth/session`, refreshed by `POST /api/v1/oauth/authorizations`
  with a **single-use claim `consent_client`** (« consent just given » — the only way to skip a re-prompt; the response that
  issues the code re-issues the cookie without it), **cleared by login, register, logout and account deletion**.
  The refresh cookie (`/api/v1/auth`) is untouched. Without it → 302 `{WebBaseUrl}/oauth/authorize?returnUrl=<the request>`;
  consent needed → 302 `{WebBaseUrl}/oauth/consent?returnUrl=…` (`prompt=consent` dropped from the returnUrl); the consent
  screen is shown when there is no valid authorization, a requested scope was not granted (no silent down-scoping: the user
  sees the client wants more), the request's redirect host was never consented, `prompt=consent`, or the code goes to a
  **loopback** listener (native client — any local process can claim its `client_id`, RFC 8252 §8.6: asked every time);
  any `houseflow_consent` parameter (any case, value or count, query or form) → `access_denied`; `prompt=none` →
  `login_required` / `consent_required`. `WebBaseUrl` = `OAuth:WebBaseUrl`, else the first `CORS__ORIGINS` origin, else `http://localhost:3000`.
  Restricted (Art. 18) or deleted accounts: `access_denied` at authorize, `invalid_grant` at refresh.
- **Consent = permanent OpenIddict authorization** (`OAuthConsentService`): one valid per (user, client) — a new consent
  **replaces** its scopes (a withdrawn scope revokes every token issued under it; a duplicate left by a race is revoked) and
  is **bound to the redirect host the user was shown** (`Properties["redirect_hosts"]`, `IdnHost[:port]`, one entry per loopback
  host whatever the port): a client registered with several hosts cannot reuse a consent given for `claude.ai` to receive a
  code on another host. The code carries requested ∩ granted scopes (partial consent → smaller `scope` in the token
  response). `/api/v1/oauth/*` (app JWT only — API keys get 401; `RateLimitPolicies.Session`): `POST session`,
  `GET clients/{clientId}` (`clientName`, `redirectHosts` = the client's registered hosts, allowed `scopes`),
  `GET authorizations` (`redirectHosts` = the consented hosts), `POST authorizations` (`clientId`, `scopes`, **`redirectUri`**
  — must be registered for the client, `ValidateRedirectUriAsync`), `DELETE authorizations/{id}` (revokes the authorization and
  every token under it; the validation handler checks token and authorization entries on each use, so access tokens die at
  once). DTOs: `Application/DTOs/OAuthDtos.cs`.
- **Frontend** (`Features/OAuth/`, layout `OAuthLayout` — session required, no app chrome; specs/ux P16):
  `/{locale}/oauth/authorize` opens the session (`POST /oauth/session`) and resumes the request; `/{locale}/oauth/consent`
  shows the self-declared name (in a `<bdi>`), **the host of this request's `redirect_uri`** (`OAuthReturnUrl.RedirectHost`,
  ASCII/punycode — shown only if it is one of the client's registered hosts, else the `invalid` card), an anti-phishing
  warning, and the requested ∩ allowed scopes as checkboxes (`houses:write` can be unticked) → `POST /oauth/authorizations`
  (with the request's `redirectUri`) then resume, or « Refuser » → `houseflow_consent=denied` (any earlier occurrence
  stripped). « Autoriser » is armed only ~600 ms after the screen is shown and again after each activation of the window
  (`hf.activation`: focus, visibility, back/forward cache — DoubleClickjacking). `OAuthReturnUrl.Validate` (linked into the unit tests) pins the `returnUrl` to the API's
  `/connect/authorize` (same origin as `AppConfig.ApiBaseUrl`, exact path, no fragment / userinfo / backslash / dot
  segment) — anything else shows `OAuthErrorCard` and navigates nowhere; the pages refuse to run inside a frame
  (`hf.isFramed`, fails closed) and the Static Web App now sends `Content-Security-Policy: frame-ancestors 'none'` +
  `X-Frame-Options: DENY` (`staticwebapp.config.json`). `AppRoutes.KnownRoots` has `oauth` (the API's redirects carry no
  locale). P11 gains `#applications` (`ConnectedAppsSection`: list with the consented hosts, rights summary, date, « Révoquer » → M6).
- **Logs / audit**: `OpenIddict` log level capped at Warning (its Information logs dump `code_verifier`, `state`,
  `login_hint`); OpenIddict rows are audited without `Payload`, `ReferenceId`, `ClientSecret` or the concurrency token, and
  the `/connect` endpoints attribute them to the user (account deletion anonymizes them). `--revoke-all-sessions` also revokes
  every valid OAuth token; pseudonymized dumps (`dbtools/pseudonymize.sql`, `verify.sql`) delete all OAuth tables.
- **Tests**: unit `tests/HouseFlow.UnitTests/OAuth/` (redirect URI policy, DCR validation, session token, key derivation) and
  `Web/OAuthReturnUrlTests.cs`; integration `tests/HouseFlow.IntegrationTests/OAuth/` (metadata, DCR, full flow, refusals —
  wrong verifier, replayed code, missing / `plain` PKCE, unregistered redirect URI, foreign resource, denial —, session cookie
  confusions, revocation, restricted / deleted accounts, cookie clearing, derived-keys proof, consent rules — native client
  asked every time, single-use claim, ungranted scope, host binding, narrowing); E2E `e2e/tests/oauth-consent.spec.ts`
  (login → consent → code → tokens, a native client asked again at the next authorization, revocation from P11 with the
  consented host, denial, partial consent in English, foreign returnUrl never followed, forged `redirect_uri` → `invalid`
  card, arming of « Autoriser » — the callback is a real loopback server on an ephemeral port: Playwright does not route the
  target of a 302, and Chromium refuses port 9). An independent security review (no critical/high finding) drove the consent
  rules, the session cookie, the host binding, the `invalid_target` 400 and the arming delay.
- **Not in this issue**: Client ID Metadata Documents (#308 — the consent screen's redirect host + warning is the
  anti-phishing protection meanwhile), pruning of OpenIddict rows / DCR clients and the RGPD register (#307), CORS for
  browser-based MCP clients. In production, set `OAuth__Issuer` and `OAuth__Resources__0` (Terraform) before enabling `/mcp` (#305);
  the per-IP limits on `/connect/token` (30/min) and `/connect/register` (5/min) may need tuning once many users share Claude's
  outbound IPs.

## Recent Changes (2026-10-02) — Catalogue: Climatisation, Alarme, Pompe hydrophore (#295)

- `DeviceCatalog.Entries` gains `airConditioner` (« Entretien », 1 an), `alarm` (« Test de l'alarme », 1 an) and
  `pressurePump` (« Filtres », 6 mois); stored values stay the former French labels, so no migration.
  Icons/tints in `DeviceVisuals` (snowflake/air, siren/safe, droplets/water); i18n `catalog.types|tasks|short.*`
  FR/EN; `specs/requirements.md` table updated.
- `rbac-ui.spec.ts` M5 test no longer depends on the calendar (logged record located by provider, not row position).

## Recent Changes (2026-09-30) — Backend fixes from the PR #287 validation (security, logic, contract)

- **Reverse proxy not trusted — production was affected too.** `UseForwardedHeaders` only trusted loopback, so the
  Azure Container Apps ingress's `X-Forwarded-For` / `X-Forwarded-Proto` were ignored. Production and the PR previews
  are the same Terraform module (`infrastructure/terraform/environment`, `prod.tfvars` vs `pr.tfvars`), with the API
  reachable only through that ingress (`ingress { external_enabled = true, target_port = 8080 }`), so in prod as in the
  previews: every client shared the ingress IP (`::ffff:100.100.0.181`) — one rate-limit bucket for all users (5 logins
  / registrations / **refreshes** per minute for everybody), the proxy IP in the audit trail, the sessions and the
  consent proof — and `Request.IsHttps` was false: refresh cookie without `Secure`, no HSTS. Fix: `HttpEdge` trusts
  `100.64.0.0/10` (the ingress range, not Internet-routable; IPv4-mapped addresses match) with `ForwardLimit = 1`;
  refresh cookie `Secure` whenever not Development; HSTS on HTTPS outside Development. Stored IPs are unchanged in
  nature (the client's, truncated after 30 days by `DataRetentionJob`, never logged). Past rows keep the proxy IP.
- **Rate limiting:** refresh/logout have their own 60/min policy; CORS before the limiter; 429 = ProblemDetails
  `rate_limited` + `Retry-After` (exposed through CORS). See *Sessions*.
- **Auth:** logout revokes the whole family; `xmin` concurrency token on `RefreshToken` (migration
  `AddRefreshTokenConcurrencyToken`, no SQL); the grace path only catches lost races (23505 / `xmin`); corrected
  sibling-expiry comment.
- **Emails case-insensitive:** `EmailNormalizer` everywhere + migration `NormalizeEmailCase` (fails on case duplicates).
- **Error contract (`specs/openapi.yaml`):** `[Produces("application/json")]` removed from the controllers (it
  overrode `application/problem+json` on 404 / validation 400); `AddProblemDetails` + `UseStatusCodePages` give a body
  to bare statuses (challenge 401, route-constraint 404, 429); every 400/401/403/404/429 has a `code` — generic
  `validation_failed`, `unauthorized`, `forbidden`, `not_found`, `rate_limited`, plus `wrong_password` on account
  deletion. A deleted account's still-valid JWT gets 401 `unauthorized` on the `/users/me*` endpoints (was 404).
- **Logic:** a tenant without `canViewCosts` can no longer write cost/provider when creating a record; record
  create/edit responses carry dates as `…T00:00:00Z`; members list reports effective rights (`canViewCosts` true for
  owner/collaborators, `canLogInterventions` false for RO); emptied address/zip/city stored as `null`; export file name
  uses the Paris date; register-with-invitation runs in the accept's Serializable transaction. `houseId` stays in the
  public invitation info (P04 redirects an already-member to the house).
- **Frontend contract only** (`Api/Dtos.cs`, `Api/ApiService.cs`): `ApiException.RetryAfter`,
  `ApiErrorCodes.RateLimited` / `Unauthorized` / `ValidationFailed` / `WrongPassword`.
- Tests: `SessionHardeningTests`, `ApiConsistencyTests`, `HttpEdgeTests` (in-process host, rate limiter on),
  `EmailNormalizationMigrationTests`, RBAC additions, unit tests in `AuthServiceTests` / `UserAccountServiceTests`.

### Frontend fixes from the same validation
- **Session kept unless refused:** `Auth/SessionRefresher.cs` (singleton) is the only caller of `/auth/refresh` (boot
  and 401 replay), single-flight. Only a 401 clears the session; 429 waits `Retry-After` (header or body
  `retryAfter`), 5xx / 408 / network / timeout retry with exponential backoff (0.5 → 8 s, jitter, up to 45 s), then
  « Unavailable » keeps the session (the request fails as 503 → the page's normal retry state). `ApiService.RefreshAsync`
  removed. E2E `ux-robustness.spec.ts`: 8 reloads, 429 → 503 → network → OK, 401 → login.
- **Mobile long-press ⋯ menu:** `hf.menu.swallowNextClick` drops the synthetic click on finger lift (menu stays open,
  nothing underneath fires); the next real press cancels it.
- **Floating ⋯ menus (`MenuButton`, `hf.menu.float`):** the panel is `position: fixed`, placed from the trigger's
  rect (below, or above when there is no room; aligned end/start; 8 px inside the viewport; the mobile tab
  bar `[data-hf-tabbar]` is the floor), re-placed on scroll/resize — never cropped by `.hf-box` (`overflow-hidden`)
  or a scroll area. Compensates a transformed ancestor (modal panel) that becomes the containing block of `fixed`.
- **Modal focus (`hf.modal`, `Modal.razor`):** Esc handled at document level for the top modal; focus kept inside
  after a control is disabled/removed; on close, focus returns to the opener (menu trigger when opened from a menu
  item); M5 focuses « Copier le lien » after invite/resend.
- Malformed house/device ids → P13 404 without an API call (`AppRoutes.ParseResourceId`); P06 redirects to P09 when the
  house doesn't allow adding devices; P10 hides the provider without `canViewCosts`; header re-renders on auth state
  change (first name after profile save); export errors localised at display, 429 wording « un export par heure, tous
  formats confondus »; toast buttons 44 px; M6 device-delete text per mockup; redundant device subtitle hidden
  (`DeviceCatalog.FallbackSubtitle`).
- E2E global timeout raised to 15 min (`playwright.config.ts`, wrapper 17 min in `verify-e2e.sh`) — full runs were
  hitting 10 min under machine load.

## Recent Changes (2026-09-29) — Final visual design `specs/ux` applied (+ house colour `House.colorKey`)

**Fixes found while finishing the design (2026-09-29)**
- **Session loss on rapid reloads (auth bug).** The refresh token rotates on every refresh; a response lost to a
  reload/tab close left the browser with the previous token, and the single 30 s grace per token meant two lost
  responses in a row were treated as theft → family revoked → user logged out. `AuthService.RefreshTokenAsync` now
  derives the grace replacement deterministically (HMAC-SHA512 under a key derived from `Jwt:Key`): any repeat of the
  old token within the window gets the **same** replacement while it is unused; once that replacement has been used,
  replaying the old token still triggers theft detection. Concurrent races on the unique token index are handled.
  No migration. Tests: 2 unit, 1 integration, E2E `session-persistence` « Refresh responses lost to reloads… ».
- **Dates:** month + year uses the full month name everywhere (« octobre 2026 »); P06/M2/M4 previews follow R4
  (relative within 60 days). One capitalisation helper: `DateFormatter.Capitalize`, `AppComponentBase.DueLabel()`.
- **C1 header:** avatar + first name from 640 px (`user-first-name`); the menu button's name includes the first name.
- **M5:** owner-only tenant rights checkboxes restored (« Enregistrer un entretien », « Voir les coûts »:
  `member-permissions`, `member-can-log`, `member-can-view-costs`), hidden in the RW restricted mode.
- **P09 DeviceRow:** subtitle = brand · model, else the device type; the status pill carries the urgency.
- **P06:** « Aucun entretien » when nothing is selected.
- `HouseRoleLabels` lives in `Features/Houses` — `Web/Rules` must stay free of any `Api` dependency (compiled by link
  into the unit tests).
- E2E: 116 tests; the Lucide icon test polls (the icon set loads after first render).

`specs/ux/` (hi-fi handoff: `README.md`, `ecrans-houseflow.html`, `popups-houseflow.html`, `spec-refonte-v2.html`,
`assets/`) replaces the old per-screen mockups (`dashboard.html`, `house.html`, `device.html`, `login.html`… deleted)
and is now the **single UX source of truth**; the duplicate `docs/design/spec-refonte-v2.html` was removed (identical to
`specs/ux/spec-refonte-v2.html` but for whitespace) and `docs/design/01-refonte-ux.md` now points to `specs/ux`, carries
the design's behaviour changes and lists the implementation arbitrations (§ 6). `specs/requirements.md` and
`specs/architecture.md` (new « Frontend : design system » section) were aligned on the delivered product.

### Frontend
- **Foundations** (see *Design System*): new light/dark token set (warm beige background, primary #6366f1, R1 statuses
  `late`/`due`/`ok`), radii/shadows/content-width scales, three widths (640 / 1024), typography utilities, `hf-*`
  primitives restyled (50 px fields with 2 px focus border, segmented controls, pills). Fonts **self-hosted**
  (`wwwroot/fonts`, Bricolage Grotesque + Instrument Sans, OFL) — the README said Google Fonts, rejected for RGPD (no
  visitor IP sent to Google). Full dark mode; theme option « Automatique » renamed « Système » (default).
- **App icon by global status**: `Logo` + favicon (`wwwroot/icons/{icon,favicon}-{ok,due,late,none}.svg`, from
  `specs/ux/assets`, C2PA metadata stripped) driven by `AppIconService` / `AppIconScope` and
  `NavCounterService.Status`; `ok` fixed on public pages, `none` during onboarding and before data. PWA manifest
  `manifest.webmanifest` + `icon-192.png` / `icon-512.png`. Nav badge coloured `late` if ≥ 1 overdue, else `due`.
- **Components**: C1–C8 restyled; new `HouseCard` (replaces `HouseRow`), `SkeletonHouseCards`, `DeviceTile` +
  `DeviceVisuals.cs` (type tint + icon wherever a device appears), `Breadcrumb` (replaces `HouseSelector` on P09/P10);
  `StatusDot` removed (`StatusBadge` pill / `Plain`, `hf-pill`). « Ajouter une intervention » (#489, replaces « C'est fait ») opens M3; P07 has no ⋯ menu; toast #18171f in both themes.
- **Pages / modals**: P01–P15 and M1–M7 per `ecrans-houseflow.html` / `popups-houseflow.html` (3 widths × 2 themes).
  Notable behaviour changes: P01 preview in a browser window with the mockup's `DemoData` (Marc, 2 houses, 3 tasks,
  8/11); P05 tile in the colour the house will get (`nextColorKey`); **P06 three fields per checked device** (editable
  name ≤ 100 reverting to the default on blur, frequency 3 mois / 6 mois / 1 an / 2 ans, « Dernière intervention »), live
  schedule right ≥ 1024 / below 640–1023 / fixed bottom bar < 640; P07/P08 house cards (+ « Tout voir » on P07); P09
  banner, breadcrumb without house selector, members named next to the avatars (no « Partagée · rôle » line); P11
  single 720 px column without side menu (profile « Enregistrer » kept); P13 illustration; M1 colour picker (6
  swatches, radio group); M5 wording « Invitation en attente » / « Renvoyer » (no email is sent).
- **Kept on purpose** (arbitrations, `docs/design/01-refonte-ux.md` § 6): frozen legal texts (only restyled), C7 footer
  on every page, separate Brand / Model fields in M2, real password rule in the P03 hint.
- **E2E** updated for the new structures (house cards, breadcrumb, P11 without side menu, public header, app icon);
  `gdpr-*.spec.ts` selectors untouched.

### Backend — house colour and banner data (`specs/ux/README.md` écart 1)

No more house photo: each house has a banner colour (C4 cards, P09 banner, P04 invitation, P05 tile).
- **Palette** `Core/HouseColors.cs`, order = README « Couleurs de maison » = rotation order:
  `indigo` #6366f1, `orange` #ea580c, `green` #16a34a, `sky` #0284c7, `yellow` #ca8a04, `pink` #db2777.
  OpenAPI enum `HouseColorKey` (same values); `Application/Common/HouseColorKeys.ToKey` maps the generated
  request enum to the stored key (a unit test guards spec ↔ palette drift).
- **Rotation rule** (`HouseColors.Next`): per owner (`House.UserId`), the least-used key among the houses they own,
  ties broken by palette order → 1st house indigo, 2nd orange, … 7th indigo again; a colour freed by a deletion is
  reused first. Houses shared with the caller do not count.
- **API**: `colorKey` on `House` / `HouseSummary` / `HouseDetail` (so also on POST/PUT responses);
  `HousesListResponse.nextColorKey` (colour the caller's next house gets — P05 tile, computed from the list, no extra
  query); `InvitationInfo.houseColorKey` (P04 banner). `CreateHouseRequest.colorKey` optional (omitted/null =
  rotation), `UpdateHouseRequest.colorKey` optional (owner only, omitted/null keeps it). Unknown value (string or
  out-of-range integer — the global `JsonStringEnumConverter` accepts integers) → 400 (`ContractValidation.cs`).
- **Migration** `20260929185025_AddHouseColorKey`: `Houses.ColorKey varchar(16) NOT NULL DEFAULT 'indigo'`, then
  `AddHouseColorKey.BackfillSql` assigns the rotation to existing rows per owner ordered by `CreatedAt`, `Id`
  (tested in `HouseColorTests`). Down drops the column.
- **Global status** (header badge C1/C2, favicon): no new field — derived from `GET /dashboard` counters
  (`overdueCount > 0` → overdue, else `pendingCount > 0` → pending, else up to date).
- **RGPD**: not personal data (a palette key) — classified non-personal in `PseudonymizationTests`; no register change.
- Web client: `Api/Dtos.cs` (`HouseColorKeys` constants, `ColorKey` on HouseDto/HouseSummary/HouseDetail/
  CreateHouseRequest, `NextColorKey`, `InvitationInfo.HouseColorKey`).
- **Banner chips + « Partagée »** (C4 cards P07/P08, P04 banner):
  - `HouseSummary.deviceTypes` (so also `HouseDetail`): `Device.Type` of every device, one per device (duplicates
    kept), oldest device first (`CreatedAt`, then `Id`) — complete list, length = `devicesCount`; the UI truncates
    (« +n »). Order computed in memory by `Application/Common/DeviceChips.TypesInCreationOrder` so list, detail and
    invitation agree (SQL uuid order ≠ .NET `Guid` order). The list adds one constant second SQL statement
    (all devices of the accessible houses), still no N+1.
  - `HouseSummary.membersCount`: owner + accepted members (`HouseMembers` rows other than the owner; pending
    invitations excluded) — available for « n membres ». The « Partagée » badge of a card does **not** use it: it
    means shared **with me** (`userRole ≠ Owner`), so an owned house with members shows no badge (as in the mockup).
  - `InvitationInfo.houseDeviceTypes` (public endpoint): device types only (never names/brands/models/maintenance),
    and only while the invitation is usable — empty list once answered/cancelled/expired (same minimisation as
    `email`). Not personal data; no register change.
  - Tests: `HouseBannerDataTests` (integration), `DeviceChipsTests` (unit).

## Recent Changes (2026-09-28) — RW invites tenants again; legal texts updated (policy 2026-09-28)

Product-owner / privacy-referent decision of 2026-09-28.

- **R5 amended** (`Common/HousePermissions.cs`): a **RW collaborator can invite a tenant, and only a tenant**; everything
  else about members (inviting RW/RO, role change, tenant rights, removal) stays **owner-only**.
  `HousePermissions.Inviters = { Owner, CollaboratorRW }` + `CanHandleInvitation(callerRole, invitedRole)` (owner: any;
  RW: `Tenant` only). `HouseMemberService`: `CreateInvitationAsync` (RW + non-tenant role → 403 `forbidden`),
  `GetHouseInvitationsAsync` (owner sees all, RW only tenant invitations; RO/tenant 403), `ResendInvitationAsync` /
  `RevokeInvitationAsync` (RW allowed on tenant invitations only, whoever created them). `IHouseMemberService.EnsureAccessAsync`
  now returns the caller's `HouseRole`.
- **Capabilities**: new `canInviteTenants` (owner + RW) next to `canManageMembers` (owner) — `specs/openapi.yaml`
  (`Capabilities`, invitation endpoints' summaries), `CapabilitiesDto`, `src/HouseFlow.Web/Api/Dtos.cs`.
- **Frontend**: P09 shows the ⋯ menu when `canManageHouse || canInviteTenants` (RW sees only « Membres ») and makes the
  avatars clickable with `canInviteTenants`. `MembersModal` parameter `CanManageMembers`: false = restricted mode
  (roles as text `member-role-label`, no ✕, invite role fixed to Locataire `invite-role-fixed`).
  `AcceptInvitation` shows the Art. 14 notice (`invitation-privacy-notice`) to signed-in invitees too.
- **Legal texts (FR + EN)** rewritten by the privacy referent: CGU § 4 (tenant creates **and edits** records, never
  deletes; RW invites tenants only; only the owner changes roles/rights or removes), privacy § 3 table (invitee email
  collected, purpose, retention incl. « refusée » and « Renvoyer » +7 d), § 4, § 5 (RW sees tenant invitations; the
  link page shows the invitee email to whoever holds a usable link), § 14 (Art. 14 information via the invitation page;
  14(5)(b) only for other third parties), version histories; `invitations.privacyNotice` = Art. 14 notice.
  **`GdprPolicy.CurrentPolicyVersion` = `LegalConstants.PolicyVersion` = `2026-09-28`** (every user re-accepts via the
  banner); `gdpr-consent-legal.spec.ts` default `POLICY_VERSION` follows.
- **GDPR docs**: register v1.3 (TR-03 inviters/recipients/measures, TR-02 note, points 11 and 12 closed), LIA v1.1
  (§ 3 balancing test redone for the invitee email), `docs/design/01-refonte-ux.md` R5 table.
- **Tests**: integration `RbacPermissionTests` (RW invites tenant / 403 `forbidden` for RW-RO roles / list filtered),
  `InvitationTests.ResendAndCancelInvitation_RW_OnlyTenantInvitations`, capabilities tuples; unit
  `HousePermissionsTests`; E2E `rbac-ui.spec.ts` (RW ⋯ menu limited to « Membres », RW invites + re-sends + cancels a
  tenant invitation in restricted M5), `onboarding.spec.ts` (new notice text).

## Recent Changes (2026-09-27) — Refonte UX (frontend + API, docs/design/01-refonte-ux.md)

Full UX redesign (spec `docs/design/01-refonte-ux.md` + spec v2 HTML, now `specs/ux/spec-refonte-v2.html`; pages P01–P15, modals M1–M7,
components C1–C8, rules R1–R7). The durable description of the new frontend is in *Frontend Architecture*, *Design
System*, *Internationalization*, *Loading UX* and *Testing* above; this entry lists what changed.

### Frontend
- **Pages**: every screen rewritten on the wireframe tokens. New P01 landing (`DemoData` preview), P05 `/setup/house` and
  P06 `/setup/devices` (onboarding with stepper), P13 404/403 page (`ErrorLayout`, header when signed in); P11 split into
  sections (`#profil #preferences #donnees #api #suppression`, theme + language moved there from the header; the email
  reminders section is out of scope). `/houses/new` and `/houses/{id}/devices/new` removed (modals M1/M2).
- **Shell**: `AppShell` (C1 header ≥ 640 px, C2 tab bar < 640 px with the « à traiter » `NavBadge`, C8 banner, C7 footer,
  C5 toast), new `SetupLayout` / `ErrorLayout` / `ProtectedLayoutBase` (R6 `returnUrl` end to end, history replaced),
  locale-less routes redirected to `/fr/…`, signed-in `/login?returnUrl=X` → X.
- **Components**: `AsyncSection` (C6), `MaintenanceRow` (C3 « Ajouter une intervention » → M3), `MaintenanceActions`, M3/M4
  modals, `LastInterventionPicker`, `DeviceRow` (C4), `Modal` form mode + `ConfirmDialog` (M6),
  `MenuButton`/`OverflowMenu`, `ProgressRing`, `StatusBadge`, `Avatar(Stack)`, `Stepper`, skeletons (the house rows,
  house selector and status dot of that version were replaced on 2026-09-29 by `HouseCard` / `Breadcrumb` / pills).
  Removed: `NewHouse`, `NewDevice`, `AddMaintenanceDialog`, `LogMaintenanceDialog`, `MembersSection`, `StatCard`,
  `ScoreRing`, `Breadcrumb`.
- **Services**: `ToastService`, `NavCounterService` (counters from `GET /dashboard`), `SessionService` (single logout path,
  restricted refresh → `/login?reason=restricted`).
- **Rules/**: `ClientDate`, `StatusRules` + `DateFormatter` (R4: overdue always relative), `IntervalRules` — formatting only, the
  backend computes the due dates (#479); unit tests in `tests/HouseFlow.UnitTests/Web/` (linked sources).
- **Permissions in the UI** come only from `capabilities` (no role checks); cost/provider hidden when `canViewCosts` is false.
- **Robustness**: network errors in modals/actions → error banner/toast; culture-aware cost parsing (fr comma, en dot);
  date inputs carry `lang`; 44 px touch targets on mobile; no translucent hovers.
- **Tailwind v4 port** of all redesign tokens (see the Tailwind entry below).
- **E2E**: selectors moved to `data-testid`/roles; `authenticatedPage` goes through P03 → P05; new `setup-page.ts`,
  `maintenance-seed.ts`, `db.ts`, `landing`/`dashboard`/`restricted-account` specs; theme tests moved to `/settings`.
  `gdpr-*.spec.ts` untouched except the post-registration URL (`/fr/setup/house`) in `gdpr-consent-legal.spec.ts`.

### Backend / API

Contract first: `specs/openapi.yaml` now also documents members, invitations, `interventions`, `/dashboard`,
`/users/settings`, `/collaborators` and `/auth/revoke` (403/404 responses documented, `date` vs `date-time` normalised).

- **R1 status, single source**: `IMaintenanceCalculatorService` (`Today`, `CalculateNextDueDate`, `CalculateStatus`,
  `Summarize`) is the only place computing statuses. "Today" is the **caller's calendar day** (#480): the `today` query
  parameter sent by the browser, else the UTC day (`IBusinessDate`, `API/Configuration/RequestBusinessDate.cs`, rules in
  `Application/Common/BusinessDates.cs`). Status values `overdue` / `pending` (due within 10 % of the period) / `up_to_date`,
  plus `none` for a device/house without any maintenance type. The calculator takes an `IBusinessDate` (tests pin the day).
  The « not in the future » check of a record is made by `MaintenanceService` against that same day (the former
  `NotInFutureAttribute` is gone).
- **R2 due dates** (#478 : l'application ne devine jamais de date): from the last record + periodicity; without any record,
  « Après la dernière fois » has **no** due date (« À renseigner », status `none`, in no counter) and « À date fixe » follows its grid
  from today. Creating a maintenance type — or a device with its catalogue type (`CreateDeviceRequest.maintenance`, one
  `SaveChanges`) — takes an optional `lastInterventionDate` (a record on that exact day, no note; `Services/MaintenanceFactory.cs`).
  Deleting a record needs no recomputation (derived on read).
- **Periodicity**: enum gains `Biennial` (stored as int 5 — appended); `Custom` now prefers `CustomMonths` (1–120,
  « Tous les n mois / ans ») over the legacy `CustomDays`. Leaving `Custom` clears both.
- **Dashboard** `GET /api/v1/dashboard`: every task to handle (overdue + 30 days) over all visible houses, no limit,
  sorted by due date; counters `toHandleCount` (nav badge), `overdueCount`, `pendingCount`, `upToDateCount`,
  `totalCount`; `nextTask` (soonest up-to-date task). Each task carries `canLogInterventions`.
- **Summaries**: house and device summaries/details expose `status`, `upToDateCount`, `maintenancesCount`,
  `overdueCount`; device `pendingCount` no longer includes overdue. `score` / `globalScore` kept but obsolete (R3).
- **R5 permissions** (`Common/HousePermissions.cs`, single source): tenants may log **and edit** records (not delete);
  record deletion = owner/RW; invitations and members = **owner only** (RW could invite tenants before — *amended
  2026-09-28: RW can invite a tenant again, see that entry*). House and
  device details expose `userRole` + `capabilities { canLogInterventions, canEditDevices, canDelete, canManageHouse,
  canManageMembers, canViewCosts }` (+ `canInviteTenants` since 2026-09-28). Device detail now sends `houseName`.
- **403/404 convention**: 404 = unknown id, 403 = exists but not accessible — `GET /houses/{id}` of a non-member is now
  403 (was 404), like devices.
- **Errors**: every domain error is RFC 9457 ProblemDetails with a machine `code` (`Common/ErrorCodes.cs`,
  `API/Filters/DomainExceptionFilter.cs` + `ApiProblem`): `invalid_credentials`, `account_restricted` (login **and**
  refresh), `invalid_refresh_token`, `email_taken` (register / profile 409), `export_rate_limited` (429),
  `invitation_invalid`, `invitation_email_mismatch`, `invitation_already_pending`, `invitation_limit_reached` (400,
  create / resend beyond 20 pending invitations per house), `already_member`, `own_invitation`,
  `forbidden`, `not_found`. 403 bodies are no longer empty.
- **Registration no longer creates « Ma maison »** nor an Owner membership; the first house comes from onboarding
  (P05, `POST /houses`). With `?invitationToken=`, the invitation is validated first (unknown/expired → 400
  `invitation_invalid`; different email → 400 `invitation_email_mismatch`; nothing is created) then accepted in the
  same save; `AuthResponse.joinedHouseId` tells the frontend where to go. The demo seed still creates « Ma maison ».
- **Invitations**: `email` required at creation (stored in `Invitations.Email`, no email is sent — the owner copies the
  link), new `Declined` status + `POST /invitations/{token}/decline`, `POST /invitations/{id}/resend` (new token,
  expiry +7 d; old link stops working), cancel = `DELETE /invitations/{id}` (owner only). The owner's list shows
  pending **and expired** invitations (`isExpired`) so they can be re-sent. Public `GET /invitations/{token}` adds
  `houseId`, `email`, `status`, `isAlreadyMember` (with a JWT; null anonymous) and finally fills `invitedByName`
  (the inviter was never loaded). Members are listed owner first.
- **Invitations, hardening round**: accept **and** decline are reserved to the invitee (account email == invitation email,
  trimmed, case-insensitive; legacy rows without email unchecked) → `400 invitation_email_mismatch`; accept checks in the
  order invalid/expired → `own_invitation` → `already_member` → email. Public `GET /invitations/{token}` returns `email`
  only while the invitation is usable (pending, not expired). Resend respects the 20-pending limit and answers
  `409 invitation_already_pending` when another pending invitation targets the same email; cancelling a non-pending
  invitation → `400 invitation_invalid`.
- **404 everywhere for an unknown house id** (devices, members, invitations lists/creation, maintenance endpoints); bare
  `NotFound()` results carry `code: not_found`. `PUT /members/{id}/role` rejects undefined enum values (400).
  `GET /users/me/export?format=xx` and `/auth/revoke` 400 are ProblemDetails.
- **PUT = replacement** for M2 / M3 edits: `UpdateDeviceRequest` `brand`/`model`/`installDate` and
  `UpdateInterventionRequest` `cost`/`provider`/`notes` take the value sent — omitted or null **clears** them
  (required fields `name`/`type`/`date` omitted = kept; a caller without `canViewCosts` cannot touch cost/provider).
  `UpdateHouseRequest` stays a partial update.
- **More DTO fields**: device summary `nextDueDate` / `nextMaintenanceName`; dashboard tasks carry `capabilities`
  (`canViewCosts` for M3 from P07). The frontend no longer calls `GET /due-dates` (endpoint kept; `ApiService.GetDueDatesAsync` removed).
- **Migration** `20260927063741_RefonteUxMaintenanceAndInvitations`: `Maintenances.CustomMonths`,
  `Maintenances.BaselineDueDate`, `Invitations.Email` (255), `Invitations.DeclinedAt`. `Down` first maps rows the old
  code cannot read: Biennial → Custom 730 days, Custom n months → `CustomDays = n × 30`, `Declined` → `Revoked`.
- **RGPD**: invitee email = new personal data of a (often unregistered) third party → register TR-03 v1.2, retention
  policy v1.1 (purged with the invitation, expiry + 30 d), excluded from the audit trail, pseudonymized by `dbtools`
  (+ `verify.sql` check). Open point n° 11 of the register (legal texts, LIA § 3, Art. 14 information) — closed
  2026-09-28, see that entry. Export CSV gains `customMonths`.
- **Visual QA pass** (FR/EN × light/dark × 1280/390, every screen and state): `<html lang>` follows the `/{locale}`
  prefix (`index.html` at boot + `LocaleBoundary` → `hf.setLang` on navigation); P02/P03 placeholders are i18n keys
  (`auth.*Placeholder`; FR values kept identical because frozen GDPR E2E specs select on them); unused
  the old `Components/Breadcrumb.razor` removed (reintroduced on 2026-09-29 for `specs/ux`).
- **Frontend client** (`src/HouseFlow.Web/Api/Dtos.cs`, `ApiService.cs`, hand-written): mirrors all of the above;
  `ApiException` now carries `StatusCode` + `Code` (ProblemDetails `code`) — see `ApiErrorCodes`.
- **Tests**: integration tests create their house explicitly (`TestHelpers.CreateHouseAsync`); new coverage for the
  dashboard, R1/R2, « Dernière intervention », periodicities, R5 capabilities, invitation email/decline/resend,
  registration through an invitation, ProblemDetails codes.

## Recent Changes (2026-09-27) — Tailwind CSS v3 → v4

Reprise de la PR Dependabot qui passait `tailwindcss` en 4.3.3 sans migration (build Web et image
Docker rouges : `tailwindcss: not found`, la CLI vit désormais dans `@tailwindcss/cli`).
- Migration faite avec l'outil officiel `@tailwindcss/upgrade` puis ajustée : config CSS-first dans
  `Styles/app.input.css` (`@theme inline` pour les couleurs/rayons shadcn, `@plugin 'tailwindcss-animate'`,
  `@custom-variant dark (&:is(.dark *))`, `.legal-content` devenu un `@utility`). `tailwind.config.js`,
  `postcss.config.js`, `postcss` et `autoprefixer` supprimés (v4 gère les préfixes via Lightning CSS).
- Sources scannées explicites (`source(none)` + `@source` razor / razor.cs / `Api/**/*.cs` / index.html),
  équivalent strict de l'ancien `content` ; `TailwindInput` du csproj aligné.
- Classes renommées dans 18 `.razor` : `shadow-sm`→`shadow-xs`, `backdrop-blur-sm`→`backdrop-blur-xs`,
  `bg-gradient-to-*`→`bg-linear-to-*`, `flex-shrink-0`→`shrink-0`, `min-w-[10rem]`→`min-w-40`.
- Compatibilité v3 conservée dans `@layer base` : couleur de bordure par défaut (`border-border`, étendue aux
  pseudo-éléments), placeholders gray-400, `cursor: pointer` sur les boutons.
- Écarts résiduels acceptés : pile `font-sans` par défaut de Tailwind 4.3 (identique sur macOS/Windows),
  Preflight v4 qui remet à 0 le padding natif de 1px des `<th>/<td>`.
- Refonte UX portée sur v4 : les tokens (`primary`/`destructive`/`warning` avec `strong`/`soft`/`hover`/`border`,
  statuts `overdue`/`due`/`ok`, `toast`) sont dans le même `@theme inline` (variables HSL light/`.dark` dans
  `@layer base`), les briques `hf-*` restent du CSS `@layer components` (sélecteurs composés, jamais sous variante).
  `@source` couvre aussi `Components/`, `Features/`, `Localization/**/*.cs` (classes composées en C#).
  Hauteurs de ligne `text-xs`…`text-4xl` remises en valeurs absolues v3 (`@theme`) : en v4 ce sont des ratios qui
  suivent `text-[13px]` & co. Piège v4 : l'ordre des utilitaires `display` a changé (`hidden` sort avant
  `inline-flex`/`inline-block`) — ne pas empiler `hidden sm:inline-flex` sur un composant qui pose déjà
  `inline-flex`, utiliser `max-sm:hidden`.

## Recent Changes (2026-09-26) — `LastLoginAt` mesure l'activité, pas la saisie du mot de passe

Un compte **actif** pouvait être supprimé par la purge des comptes inactifs. `Users.LastLoginAt`
n'était écrit que par `AuthService.LoginAsync`, jamais sur le chemin de rafraîchissement — or une
session « Se souvenir de moi » est glissante sur 365 jours, renouvelée à chaque rafraîchissement.
Un utilisateur qui ouvre l'application tous les jours sans jamais ressaisir son mot de passe avait
donc un `LastLoginAt` figé, et la procédure de purge à 3 ans (`data-retention-policy.md` § 5) ne
regardait que cette colonne. Suppression d'un compte actif, avec ses maisons et son historique :
violation de l'Art. 5(1)(d) du RGPD, exactitude.

- **`AuthService.RefreshTokenAsync`** appelle désormais `TouchLastLoginAsync`. Deux précautions
  rendent l'écriture négligeable, et elles sont le cœur du correctif :
  - **Seuil de 24 h** (`AuthService.LastLoginPrecision`). Un jeton d'accès vit 15 minutes : écrire
    à chaque rafraîchissement coûterait un `UPDATE` par quart d'heure et par utilisateur, pour
    servir une règle à 3 ans qui se moque de la minute. Le test est une comparaison de dates sur
    l'utilisateur **déjà chargé** par `.Include(rt => rt.User)` — aucun aller-retour en base. Sur
    le rafraîchissement courant, zéro écriture supplémentaire ; au plus une par utilisateur et par
    jour.
  - **Hors change tracker** : `ExecuteUpdateAsync`, comme le fait déjà `LoginAsync`. L'instance
    chargée n'est volontairement pas alignée — la marquer « modifiée » ferait réécrire la colonne
    au prochain `SaveChanges` de la requête.
- **`HouseFlowDbContext`** exclut `LastLoginAt` du journal d'audit, aux côtés de `CreatedAt` et
  `ModifiedAt`. Sans cela, l'intercepteur aurait produit une entrée d'audit par écriture — un
  événement quotidien par utilisateur, dans une table qui a un an de rétention et un job
  d'anonymisation. L'exclusion est posée dans l'intercepteur plutôt que laissée à la discipline des
  appelants : aucune écriture, même par le change tracker, ne peut plus polluer le journal.
- **Trois tests unitaires** (horodatage périmé → rafraîchi ; récent → intact ; rien dans l'audit) et
  **un test d'intégration** sur PostgreSQL réel, le provider InMemory ne sachant pas exécuter
  `ExecuteUpdate` — c'est-à-dire précisément le chemin de production.
- **`data-retention-policy.md` § 5.1** : le second critère de la requête d'identification (absence
  de jeton de session récent), ajouté en garde-fou avant ce correctif, est retiré — il est devenu
  superflu. Un **contrôle de cohérence** le remplace : une requête qui doit renvoyer zéro ligne, et
  dont la moindre ligne signifie que la mise à jour au rafraîchissement a régressé et qu'aucune
  suppression ne doit être exécutée.

## Recent Changes (2026-09-26) — Modes opératoires des contrôles annuels RGPD

Le dossier de conformité annonçait deux contrôles annuels (Art. 32(1)(d)) sans dire comment les
conduire : un test de restauration réduit à une ligne de tableau, et un exercice de violation
décrit par son scénario mais sans déroulé. Les deux sont maintenant exécutables par quelqu'un qui
ne les a jamais faits.

- **`docs/security/backup-restore-drill.md`** (nouveau) — mode opératoire du test de restauration :
  relevé de `earliestRestoreDate`, restauration PITR sur serveur temporaire, cinq requêtes de
  vérification (schéma, migrations, volumétrie, fraîcheur, clés étrangères non validées),
  destruction vérifiée, fiche de preuve et historique des tests. Deux contraintes réelles y sont
  documentées, découvertes en lisant l'infrastructure : le subnet `snet-db` est un **/28** — le
  minimum de Flexible Server — donc la copie exige un subnet délégué créé pour l'occasion
  (`snet-db-restore`, `10.0.1.0/28`) ; et l'authentification étant **Entra uniquement**
  (`password_auth_enabled = false`), la connexion passe par un jeton
  `https://ossrdbms-aad.database.windows.net` valable une heure, à travers le tunnel du bastion.
- **Limite documentée plutôt que corrigée** — la politique de conservation annonçait la
  « réapplication des suppressions intervenues depuis » : le code ne le permet pas. L'entrée
  d'audit `AccountDeleted` (`UserAccountService`) est écrite **sans identifiant**, par construction,
  pour qu'une suppression ne laisse pas de trace rattachable. Les suppressions ne s'obtiennent donc
  que par différence avec la base vivante, et si celle-ci est perdue, la résurrection des comptes
  supprimés est une **violation de données** au sens de l'Art. 4(12), pas un incident
  d'exploitation. `data-retention-policy.md` § 3.2 le dit désormais.
- **`breach-notification-procedure.md` § 13.0** (nouveau) — préparation à J-7 (dont l'accès au
  guichet de l'APD, le point qui échoue le jour J), règle d'or « aucune action réelle en
  production », déroulé minuté d'une demi-journée en sept séquences avec un livrable écrit par
  séquence, et trois règles pour conduire l'exercice en opérateur unique (écrire sa réponse avant
  de vérifier, chronométrer pour de vrai, interdire le « je saurais faire »).
- **`subprocessors.md` § 2.5.1** (nouveau) — l'instruction précédente envoyait chercher dans le
  portail Azure une « version du DPA acceptée » qui **n'y figure pas** : le DPA est incorporé par
  référence, il ne s'accepte ni ne se signe séparément, et l'entrée *Agreements* n'existe que pour
  les contrats MCA et EA. Le § 2.5 consigne désormais un triplet démontrable (édition archivée,
  date de téléchargement, contrat de rattachement) et le § 2.5.1 donne sept étapes pour établir la
  date du contrat, de la plus directe au recours au support Microsoft.

## Recent Changes (2026-09-19) — Projections EF Core à plat au lieu de graphes d'entités (#218)

Les endpoints de lecture les plus utilisés (`GET /houses`, `GET /devices/{id}`, `GET /houses/{id}`,
`GET /houses/{id}/devices`) chargeaient un graphe d'entités complet (`Include().ThenInclude()`, avec
`QuerySplittingBehavior.SplitQuery`) puis calculaient scores/statuts en mémoire sur des entités
jamais réellement nécessaires. Sans changer une seule réponse de l'API (garde-fou : diff au bit
près, voir plus bas), ces endpoints projettent maintenant directement les colonnes dont
`IMaintenanceCalculatorService` a besoin.

- **`MaintenanceSnapshot`** (`Application/Common/`) — record `(Id, Name, IntervalMonths,
  ScheduleMode, anchors, DeviceId, CreatedAt, LastInterventionDate, Notes)` (#477 ; historique : `Periodicity` / `CustomDays` avant #477) : tout ce que le calculateur lit pour un
  type d'entretien, sans la liste complète des `Intervention`. `IMaintenanceCalculatorService`
  gagne des surcharges `CalculateDeviceScore`/`CalculateHouseScore`/`CalculateMaintenanceWithStatus`
  qui prennent des snapshots au lieu d'entités ; les surcharges historiques (entités) restent
  utilisées par `MaintenanceService` (tâches à venir, hors périmètre de cette issue).
- **`HouseService.GetUserHousesAsync`** — une seule requête SQL : maisons possédées ou dont
  l'utilisateur est membre, aplaties une ligne par (maison, type d'entretien) via `SelectMany` +
  `DefaultIfEmpty` (maisons/appareils sans type gardés), rôle résolu inline (voir plus bas). Le
  rôle et le nombre d'appareils par maison, groupés en mémoire après coup. La boucle
  `GetUserRoleAsync` par maison (N+1) a disparu.
- **`DeviceService.GetDeviceDetailAsync`** — 2 requêtes au lieu d'~5 : une pour les agrégats du
  device (`sum(Cost)`, `count(*)`, calculés par PostgreSQL, pas remontés puis sommés en C#), une
  pour les lignes à plat par type d'entretien. Les agrégats device sont délibérément **hors** de la
  projection par type : une sous-requête corrélée dans une liste `SELECT` s'exécute une fois par
  ligne, donc les y mettre aurait recalculé les mêmes agrégats une fois par type au lieu d'une fois
  par device (mesuré en cours de développement : régression au benchmark avant d'être corrigé).
  `EnsureAccessAsync` + un ancien `ShouldHideCostsAsync` (2 appels, chacun sa propre requête de rôle)
  remplacés par `IHouseMemberService.GetAccessInfoAsync` (1 requête) + dérivations pures
  `EnsureAccess`/`ShouldHideCosts` (H1).
- **`HouseService.GetHouseDetailAsync` / `DeviceService.GetHouseDevicesAsync`** — même traitement
  (lignes à plat device × type d'entretien), en 2 requêtes plutôt qu'une seule : contrairement à
  `GetUserHousesAsync`, il faut ici les colonnes propres du *device* (pas seulement des agrégats),
  ce qui exige un flatten à deux niveaux (maison→appareil→type) ; EF Core ne traduit pas de
  sous-requête corrélée à travers un membre (même scalaire) d'une forme déjà `.Select()`-projetée,
  seulement à travers une entité brute. Toujours une nette baisse par rapport aux 3 requêtes
  split-query + le graphe complet d'avant.
- **Piège du diff bit-à-bit** — deux différences invisibles aux tests unitaires, trouvées par le
  diff des réponses JSON avant/après (pas par les tests) : (1) `Sum(x => (decimal?)i.Cost)` traduit
  par Npgsql en `COALESCE(sum(...), 0.0)` ; quand aucune instance n'a de coût, ce `0.0` (scale 1)
  sérialise différemment du `0` (scale 0) que produit un `Sum()` en mémoire sur une séquence vide.
  Corrigé en calculant côté C# si une instance a un coût non nul (`HasAnyCost`) et en forçant un
  littéral `0m` sinon. (2) L'ordre des lignes (maisons, appareils, types) doit rester un `ORDER BY`
  SQL sur la même colonne qu'avant (id), traduit avant `ToListAsync()` — un tri en mémoire après
  coup ne reproduit pas forcément l'ordre octet-à-octet de PostgreSQL sur un `uuid`.
- **Infrastructure** — `No Reset On Close=true` ajouté aux chaînes de connexion locale
  (`HouseFlow.AppHost/Program.cs`) et de déploiement (prod/preprod/ephemeral). `Hangfire:Enabled`
  (config, défaut `false`) : Hangfire ne tourne plus qu'en Production (`Terraform`), où
  `CleanupExpiredInvitationsJob` est réellement utile ; ailleurs, plus de polling PostgreSQL de
  fond pour un job qui ne sert à rien en dev/CI/preprod/PR éphémères.
- **Validation** — `dotnet test` vert (57 unitaires + 164 intégration, inchangés dans leur
  comportement attendu). Diff bit-à-bit des réponses JSON (binaire `main` vs binaire optimisé, même
  base peuplée via l'API publique) sur `GET /houses`, `GET /houses/{id}`, `GET /houses/{id}/devices`,
  `GET /devices/{id}` (5 devices couvrant maison sans adresse, device sans type, type sans
  instance, instances avec coût nul mélangé à des coûts réels, et instances toutes à coût nul) :
  identiques à l'octet près après les deux corrections ci-dessus.

**Mesures avant/après** (`npx autocannon`, VM partagée à 1 processus API + PostgreSQL locaux —
pas la machine dédiée à 4 cœurs de la mesure de référence de l'issue, donc des gains plus modestes
mais dans le même sens) :

| Endpoint, jeu de données, concurrence | Avant | Après |
|---|---|---|
| `GET /houses` (3 maisons, 30 appareils, 90 types, 180 instances), c=1 | 131 req/s | 328 req/s |
| `GET /houses`, c=64 | 616 req/s | 1664 req/s |
| `GET /devices/{id}` (1 device, 20 types, 400 instances), c=1 | 178 req/s | 204 req/s |
| `GET /devices/{id}`, c=64 | 869 req/s | 1064 req/s |
| `GET /devices/{id}` (1 device, 3 types, 6 instances — proche du réel), c=1/c=64 | ~stable | ~stable |

Le gain sur `GET /devices/{id}` croît avec le volume d'instances (matérialisation évitée), et reste
proche de zéro pour un device de taille réaliste sur une VM locale sans latence réseau — cohérent
avec la note de l'issue selon laquelle la matérialisation d'entités, pas les allers-retours réseau,
domine le coût.

## Recent Changes (2026-09-23) — File d'attente réelle sur le verrou `ovh-dns-zone` (#252)

- **Problème résiduel après #238** : le verrou est court (quelques secondes) mais un groupe de
  concurrence GitHub garde par défaut (`queue: single`) au plus un job en attente — un nouveau
  venu annule celui qui patiente. Trois pushes à quelques secondes d'intervalle suffisaient encore
  à annuler un job DNS
- **Correctif** : `queue: max` sur les trois jobs du groupe `ovh-dns-zone`
  (`deploy-preview-dns` et `cleanup-preview` dans `pr-preview.yml`, `apply-prod-dns` dans
  `pipeline.yml`) — jusqu'à 100 jobs en attente, exécutés dans l'ordre, sans annulation.
  Incompatible avec `cancel-in-progress: true`, jamais utilisé sur ces jobs
  (documenté dans `specs/infrastructure.md` et les commentaires des deux workflows)
- **Inchangé** : le groupe par PR `pr-preview-<n>` (niveau workflow) reste en `queue: single` — un
  nouveau push de la même PR doit remplacer celui qui attend, pas s'y mettre en file. Les groupes
  `approve` (annulation) et `reaper` (hors du groupe `ovh-dns-zone`) ne changent pas non plus

## Recent Changes (2026-09-24) — Spike `claude --cloud` depuis GitHub Actions : pas faisable (#253)

- **Question** : une issue labellisée `claude` peut-elle correspondre à une seule conversation
  Claude Code web, les commentaires suivants étant envoyés à la session existante via
  `claude -p "<commentaire>" --cloud <session_id>` depuis `claude-issue.yml`, authentifié par
  `CLAUDE_CODE_OAUTH_TOKEN` (`claude setup-token`) ?
- **Réponse : non, avec le CLI 2.1.28x.** Créer une session (`claude --cloud "desc"`) exige un TTY
  interactif (« `--cloud requires an interactive terminal` », indépendant de l'auth) et, sur un CLI
  fraîchement installé, passe par l'onboarding interactif. Messager une session existante marche en
  non-TTY (`< /dev/null | cat`), mais **seulement après un `claude login` complet** : avec le
  setup-token seul → « Unable to get organization UUID » ; avec le setup-token + `oauthAccount`
  dans `~/.claude.json` → « Session expired. Please run /login » (le CLI exige alors les vrais
  credentials de login, à refresh token). Aucune combinaison headless ne passe sans copier des
  credentials interactifs, exclu par principe. Tests menés dans le conteneur cloud et sur un poste
  WSL ; le workflow de sonde prévu n'a pas été ajouté (session automatisée non autorisée à créer un
  workflow CI). Détail des commandes et sorties exactes : commentaires de #253
- **Identifiants** : le CLI reconnaît `session_…` (identifiant interne), pas l'URL publique
  `claude.ai/code/cse_…` que poste `claude-issue.yml`, prise pour une description
- **Direction retenue (#258)** : le dialogue d'une session automatisée passe par la **PR**, où
  `subscribe_pr_activity` livre déjà commentaires, reviews et CI dans la même conversation.
  Le mécanisme actuel (routine API, une session neuve par déclenchement) reste en place pour
  l'issue. Une session automatisée se renomme dès l'issue lue (`set_session_title`), au format
  fixe `[<n>] Issue - <titre de l'issue>` (CLAUDE.md, Phase 2), pour rester identifiable dans
  la liste des sessions

## Recent Changes (2026-09-23) — Ressources partagées nommées d'après leur souscription (#230)

- **Plus aucun nom de ressource identique dans les deux souscriptions.** `rg-houseflow-shared`
  devient `rg-houseflow-shared-prod` (production) / `rg-houseflow-shared-ephemeral` (jetable) ;
  `id-houseflow-cert` devient `id-houseflow-cert-prod` / `id-houseflow-cert-ephemeral`. Même
  motif que #199 (`id-houseflow-dumps-writer`/`-reader`) : deux ressources de même nom mais de
  contenu différent se confondent à l'usage (bootstrap, attributions de rôle, débogage manuel)
- **Racine `environment` : aucune nouvelle variable.** `shared_resource_group_name` et
  `certificate_identity_name` étaient des variables à valeur par défaut fixe ; elles deviennent
  des locals déduits de `local.is_permanent` dans `main.tf`, sur le modèle de `dumps_identity`
  (`dbtools.tf`). Les variables Terraform correspondantes sont supprimées de `variables.tf`
- **Racine `shared` : noms littéraux**, puisqu'elle n'est appliquée que dans la souscription de
  production — `rg-houseflow-shared-prod` dans le backend et la data source, `id-houseflow-cert-prod`
  pour l'identité du certificat
- **Backend Terraform de la racine `environment`** : `resource_group_name` n'est plus un littéral
  dans le bloc `backend` (il ne pourrait plus être unique pour les deux souscriptions qu'elle
  sert) mais passé en `-backend-config`, comme `storage_account_name`. Nouvelle variable
  d'environnement `SHARED_RG` dans `pipeline.yml` (`rg-houseflow-shared-prod`) et `pr-preview.yml`
  (`rg-houseflow-shared-ephemeral`)
- **Migration de l'installation existante** : les resource groups ne se renomment pas — il faut
  déplacer ou recréer les ressources dans les nouveaux RG, migrer les states
  (`terraform init -migrate-state`/`-reconfigure`), reposer tout le RBAC touché, puis supprimer
  les anciens RG. Procédure : `docs/azure-setup-guide.md` §12. **Cette migration s'exécute à la
  main, avec des credentials Azure de souscription** — elle n'est pas automatisée par ce lot, qui
  ne livre que le code Terraform cible et le script de migration
- **`tf-plan-guard.sh` reste le garde-fou** : aucune étape de la migration ne doit passer par une
  destruction du Key Vault ou du storage des states
- **Guide de migration (`docs/azure-setup-guide.md` §12) complété le 2026-11-07** : `id-houseflow-dumps-reader`
  (jetable) est explicitement recréée dans `rg-houseflow-shared-ephemeral` (§12.4) ; les attributions
  côté production des identités jetables (`Key Vault Secrets User`, `Storage Blob Data Reader`) sont
  posées sur l'ancien scope si la prod n'est pas encore migrée, puis **refaites sur
  `rg-houseflow-shared-prod`** au §12.6 (un `az resource move` ne transporte pas les attributions)


## Recent Changes (2026-09-23) — Le verrou OVH ne couvre plus que les écritures DNS (#238)

- **Cause des previews « cancelled »** : un groupe de concurrence GitHub ne garde qu'UN job en
  attente — un troisième arrivant annule celui qui attendait (`cancel-in-progress: false` ne
  protège que le job en cours). Le verrou `ovh-dns-zone` couvrait tout `deploy-preview` (~25 min
  à la création) : les previews poussées pendant ce temps finissaient annulées sans avoir eu de
  runner (#233, #235, #237, #163 le 2026-09-23)
- **Trois racines par instance, appliquées dans l'ordre** : `environment` (Azure, calcule les
  enregistrements et expose `dns_records`, `api_custom_domain`, `frontend_custom_domain`) →
  `dns` (écrit les enregistrements OVH, sous le verrou, quelques secondes) → `custom-domains`
  (attente de propagation 60 s, liaisons Container App et Static Web App). `dns` et
  `custom-domains` lisent le state d'`environment` (`terraform_remote_state`) et ne prennent que
  `name` et le storage account des states. States : `<racine>-<nom>.tfstate`
- **Workflows** : `pr-preview.yml` → `deploy-preview-infra` (apply `environment`, restauration,
  frontend) → `deploy-preview-dns` (verrou) → `deploy-preview` (liaisons, fumée, commentaire).
  `pipeline.yml` → `apply-prod` (plan approuvé, frontend) → `apply-prod-dns` (verrou, plan +
  `tf-plan-guard.sh dns`, qui refuse toute suppression d'enregistrement hors `[dns-allow-destroy]`
  ou entrée `allow_dns_destroy`) → `apply-prod-custom-domains` (liaisons, fumée). Le cleanup et le
  reaper suppriment les trois blobs de state
- **Transition sans migration de state** : le premier apply d'`environment` sur un state d'avant
  #238 détruit ses enregistrements OVH, son `time_sleep` et ses deux liaisons ; `dns` et
  `custom-domains` les recréent juste après. En prod, `www` et `api` sont coupés quelques minutes
  (le temps que la Static Web App réémette son certificat) — accepté. `environment` a gardé les
  providers `ovh` et `time` pour pouvoir détruire ces ressources ; retirés avec #568 (prod
  déployée depuis)
- **Plus aucun `-target`** : chaque job applique une racine entière, l'ordre des dépendances vit
  dans le découpage des racines et l'enchaînement des jobs, pas dans une liste de ressources

## Recent Changes (2026-09-23) — Retry EF Core des transactions Serializable (#198)

- **Cause** : la branche production de `Program.cs` enregistrait le `DbContext` sans stratégie de retry, alors qu'Aspire (`AddNpgsqlDbContext`, local/CI) active `EnableRetryOnFailure()` par défaut. Un `40001` (échec de sérialisation Postgres) dans `AcceptInvitationAsync` remontait donc en 500 en production.
- **Correctif** : `npgsqlOptions.EnableRetryOnFailure()` côté production, mêmes valeurs que les défauts Aspire (6 tentatives, délai max 30 s). Npgsql classe `40001` et `40P01` comme transitoires, pas besoin d'`errorCodesToAdd`.
- **Pattern** pour toute transaction explicite : `CreateExecutionStrategy().ExecuteAsync(...)`, `ChangeTracker.Clear()` en tête du délégué (une tentative annulée laisse des entités modifiées suivies), `await using` de la transaction sans rollback manuel. Aucun effet de bord hors base dans le délégué (il est rejoué).
- **HTTP** : `RetryLimitExceededException` (tentatives épuisées, conflits répétés comme panne de base) est mappée en 503 par `DomainExceptionFilter`, pour toute l'API — un 5xx reste visible du monitoring.
- **Idempotence** : réaccepter une invitation déjà acceptée par le même utilisateur renvoie 200 (double clic, ou retry après un commit dont l'accusé de réception s'est perdu).
- `IApplicationDbContext` expose `ChangeTracker`.
- Tests : `InvitationTests` — 8 acceptations concurrentes sur des maisons différentes → toutes 200 ; deux utilisateurs sur la même invitation → un 200, un 400, un seul membre ajouté ; même utilisateur deux fois → 200 idempotent.

## Recent Changes (2026-09-23) — Aspire 13.5.4, MessagePack/OpenTelemetry.Api hors advisory (#159)

- **Constat** : `dotnet restore` remontait `NU1902`/`NU1903` pour `MessagePack` 2.5.192 (2 advisories haute
  sévérité) et `OpenTelemetry.Api` 1.14.0 (1 modérée) — dépendances **transitives** d'Aspire (13.1.0), sans
  référence directe dans le code.
- **Exposition qualifiée** : `MessagePack` n'arrive que via `Aspire.Hosting.Docker`/`.Testing` → `StreamJsonRpc`
  (communication DCP), utilisées uniquement par `HouseFlow.AppHost` (orchestration locale) et
  `HouseFlow.IntegrationTests` — ni l'un ni l'autre n'entre dans une image Docker déployée
  (`src/HouseFlow.API/Dockerfile` et `src/HouseFlow.WebHost/Dockerfile` ne copient que Core/Application/
  Infrastructure/API et Web/WebHost). `OpenTelemetry.Api` en revanche transite bien par
  `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL`, référencé par `HouseFlow.API` lui-même — donc présent dans
  l'image déployée.
- **Correctif** : bascule des quatre références Aspire (`Aspire.AppHost.Sdk`, `Aspire.Hosting.Docker`,
  `Aspire.Hosting.PostgreSQL`, `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL`, `Aspire.Hosting.Testing`) de
  13.1.0 vers **13.5.4**, qui résout `StreamJsonRpc` 2.25.29 (→ `MessagePack` 2.5.302, patché) et
  `OpenTelemetry.Extensions.Hosting` 1.15.3 (→ `OpenTelemetry.Api` 1.15.3, patché). `dotnet restore` ne
  remonte plus aucun `NU1902`/`NU1903`. `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore`
  bump de 10.0.5 à 10.0.11 en cascade (plancher imposé par la nouvelle version d'Aspire).
- **Dependabot** : `.github/dependabot.yml` ajouté (écosystème `nuget`, hebdomadaire) pour que les futurs
  advisories remontent en PR plutôt que dans le bruit du restore.

## Recent Changes (2026-09-22) — Données de prod pseudonymisées dans les previews (#199)

- **Dump nocturne** : `job-dbtools-dump` (instance permanente, cron 02:00 UTC) copie
  `houseflow_prod` (sans le schéma `hangfire`) dans une base de travail `houseflow_dumpwork`, la
  pseudonymise (`dbtools/pseudonymize.sql` : Users, RefreshTokens, ApiKeys, AuditLogs,
  Invitations, adresses des maisons, prestataires et notes d'entretien), la contrôle
  (`dbtools/verify.sql`) et publie `db-dumps/latest.dump` — rien n'est publié au moindre écart.
  Comptes préservés : `preserved_emails` de `instances/prod.tfvars` (mainteneur + démo)
- **Restauration** : `job-dbtools-restore` (instances jetables) vide le schéma `public` et
  restaure le dump en **une transaction**, une seule fois par environnement (table
  `__dbtools_restore`). `pr-preview.yml` le lance après `terraform apply` puis redémarre l'API,
  dont l'init container `--migrate` applique les migrations de la branche sur les données de prod.
  Sans dump disponible, le job avertit et l'environnement garde ses données de démo
- **Un job par instance, déduit de `expires_at`** (comme le verrou) : `dump` sur la prod,
  `restore` sur une PR (`environment/dbtools.tf`)
- **Accès au blob par identité partagée**, sur le modèle d'`id-houseflow-cert-prod`/`-ephemeral`,
  mais nommée par son droit pour ne pas confondre les deux souscriptions : `id-houseflow-dumps-writer` (`Storage Blob Data Contributor`, racine
  `shared`) côté production, `id-houseflow-dumps-reader` (`Reader`, bootstrap §5a du guide) côté jetable. La condition ABAC de `sp-prod`
  s'élargit à `Storage Blob Data Contributor` — **à refaire à la main sur l'installation
  existante** avant le premier `apply-shared` (§4a)
- **`dbtools` réécrit** : les sous-commandes mortes `roles`/`init` disparaissent, `dump`/`restore`
  parlent au Blob Storage par l'API REST avec un token d'identité managée (pas d'azure-cli). Image
  construite par `pipeline.yml` (tag CalVer) et `pr-preview.yml` (`pr-<n>`)
- **`scripts/sanitize-pii.sh` supprimé** : manuel, sans allow-list, et visant une preprod qui
  n'existe plus
- **Tests** : `PseudonymizationTests` (intégration) — base migrée par EF, seed réaliste,
  pseudonymisation + vérification, comptes préservés intacts, hash neutralisé rejeté par BCrypt,
  et classification obligatoire de toute colonne texte du modèle

## Recent Changes (2026-09-21) — Un environnement complet par instance

La refonte annoncée le 2026-09-19 est livrée, mais pas sous la forme décrite alors : le découpage
en quatre resource groups autour d'un serveur PostgreSQL partagé a été abandonné en cours de
route au profit d'environnements entièrement autonomes. Cible à jour :
`specs/infrastructure.md`.

- **Une racine Terraform unique**, `infrastructure/terraform/environment/`, instanciée par un
  `name` et un jeu de variables dans `instances/`. Les cinq racines `env-prod`, `env-preprod`,
  `env-preview`, `deploy-prod`, `deploy-preprod`, la stack `dns` et le module `modules/env` ont
  disparu. La production n'est plus un cas particulier du code : c'est l'instance dont l'échéance
  est vide et le resource group verrouillé.
- **Chaque environnement possède son serveur PostgreSQL, son VNet et son identité.** C'est le
  déplacement qui justifie tout le lot : une montée de version majeure, un changement de SKU ou
  de subnet s'éprouve désormais sur un environnement jetable, alors que la production était
  jusqu'ici le seul terrain d'essai possible. Aucun peering entre VNets, donc deux instances
  peuvent porter le même plan d'adressage.
- **`shared` réduit à ce qui ne peut appartenir à aucun environnement** : le Key Vault,
  `id-houseflow-cert-prod`, le storage des states et le conteneur `db-dumps`. Le serveur
  PostgreSQL, le VNet et les trois identités d'environnement en sont partis.
- **Une PR reçoit un environnement complet** `pr-<n>` (~25 min à l'ouverture, ~2 min par push
  ensuite), et non plus un locataire d'un environnement `preview` partagé.
- **`preprod` a disparu, et avec lui `environment.yml` et `instances/preprod.tfvars`.** Il ne
  reste que deux instances, `prod` et `pr-<n>`. Un environnement de PR étant complet et produit
  par le même apply que la production, il valide les changements d'infrastructure dans la PR qui
  les introduit : un environnement de validation séparé ne prouvait rien de plus et se facturait
  en continu. Dans la foulée, le TTL des environnements de PR passe de douze à quatre heures
  (glissant à chaque événement de la PR), `rg_lock_enabled` et `api_min_replicas` cessent d'être
  des variables pour se déduire de `expires_at == ""` — en tant que variables, elles rendaient
  représentable l'environnement éphémère ET verrouillé, c'est-à-dire un resource group promis au
  reaper qu'il ne peut pas détruire — et `reaper.yml` tourne désormais sous l'environnement GitHub
  `preview`. L'app registration `houseflow-github-preprod` et l'environnement GitHub `preprod`
  n'ont plus aucun consommateur.
- **Frontend en Static Web App (SKU Free) partout**, production comprise. Blazor WebAssembly est
  entièrement statique : la Container App maintenait un réplica pour servir des fichiers. L'image
  `houseflow-frontend` n'est plus construite, et la SWA émet son propre certificat par délégation
  CNAME.
- **L'approbation de production arrive après le plan.** `plan-prod` publie le plan (résumé du run
  + artefact `plan-prod`), `approve-prod` le donne à lire, `apply-prod` applique **ce fichier de
  plan**. Un environnement de PR prouve que le code produit une infrastructure qui marche, jamais
  qu'appliqué à l'état existant de la prod il est inoffensif — un `replace` du serveur
  n'apparaît que dans un plan contre la prod. `apply-shared` n'est plus derrière l'approbation
  (il doit précéder le plan) mais reste couvert par `tf-plan-guard.sh`.
- **`reaper.yml`** (horaire) supprime par **tag** les resource groups expirés, jamais par state :
  un `terraform destroy` exige un state sain, or c'est précisément quand le state est perdu ou
  laissé à moitié écrit qu'un environnement devient un orphelin facturé. La production ne porte
  pas de tag `ttl` — c'est toute sa protection, et elle évite une liste d'exclusion à maintenir.
- **Deux souscriptions Azure**, production et jetables. `HouseFlow Deployer` passe au scope
  souscription avec `resourceGroups/write|delete` (un environnement jetable crée le sien, dont le
  nom n'est pas connu à l'avance). `HouseFlow Shared Tenant` a été supprimé : la racine
  `environment` ne lit plus le Key Vault par data source, son URI arrive en variable.
  **Attention : `AZURE_SUBSCRIPTION_ID` est encore un secret de dépôt** — l'isolement ne sera
  effectif que lorsque des secrets d'environnement le surchargeront (`docs/azure-setup-guide.md`
  §8b).
- **`dbtools` n'est plus appelé par aucun workflow.** L'image, les jobs et
  `scripts/ci/run-dbtools-job.sh` restent sur le disque pour #199 (restauration d'un dump
  pseudonymisé), mais chaque environnement ayant son serveur, Terraform crée la base directement
  et il n'y a plus de rôle à créer en SQL sur le serveur d'autrui.
- **Documentation remise d'équerre** : `docs/azure-setup-guide.md` (bootstrap des deux
  souscriptions, rôles, federated credentials, liste exacte des secrets et variables consommés
  par les trois workflows), `infrastructure/rbac/README.md`, `specs/architecture.md`.

## Recent Changes (2026-09-19) — Refonte infrastructure et pipeline (#222)

Décision de repartir de zéro sur l'infrastructure Azure et le pipeline CI/CD ; cible détaillée
dans `specs/infrastructure.md`. Implémentation à venir issue par issue — ce qui suit décrit ce qui
change par rapport à l'existant documenté plus bas dans ce fichier :

- **4 resource groups** au lieu d'un seul `rg-houseflow` : `shared` (PostgreSQL, Key Vault,
  tfstate, identités managées) et `preprod`/`preview`/`prod`, chacun avec son VNet et son CAE,
  peerés vers `shared` — un run preprod ne peut plus rien faire dans le RG prod.
- **3 app registrations GitHub** (une par environnement) au lieu d'une seule identité OIDC
  partagée par tous les workflows.
- **PostgreSQL reste un serveur unique partagé**, mais la frontière entre environnements passe
  par les rôles PostgreSQL, administrés par des Container Apps Jobs `dbtools`
  (`job-dbtools-roles`, `job-dbtools-init`) — le runner GitHub perd tout accès réseau direct au
  serveur.
- **Certificat wildcard** émis par le pipeline et référencé directement par chaque CAE depuis Key
  Vault (`azapi`), au lieu d'un upload manuel sur l'environnement à chaque run.
- **Un seul workflow `pipeline.yml`** remplace `infra.yml` + `deploy.yml` + `certificate.yml`,
  avec une seule approbation humaine (environnement `prod-approval`) au lieu d'une par workflow.
  `scripts/ci/wait-infrastructure.sh` disparaît (plus de workflow séparé à attendre) ;
  `scripts/ci/run-dbtools-job.sh` apparaît pour piloter les jobs `dbtools`. `scripts/sanitize-pii.sh`
  reste, mais son usage (copie prod → preprod/previews) est repris par le pipeline `dbtools`,
  spécifié dans l'issue #199.
- `infrastructure/terraform/main/` et `deploy-dns-ovh/` disparaissent au profit de `shared/`,
  `modules/env/`, `env-*/` et `dns/`.

## Recent Changes (2026-09-18) — Certificat wildcard et domaines personnalisés (#203)

Prod, preprod et previews de PR sont servis sous `houseflow.cloud` avec **un seul certificat
wildcard `*.houseflow.cloud`** (Let's Encrypt), au lieu d'un certificat géré Azure par hôte.
Cible et conventions : `specs/architecture.md` (« DNS » et « Certificat TLS »). Ce qui a été livré,
dans l'ordre :

- **Key Vault `kv-houseflow`** (`main/key-vault.tf`, mode access policies : le rôle de déploiement
  n'a pas `roleAssignments/write`) — copie durable du certificat (`wildcard-houseflow-cloud`) et
  du compte ACME (`acme-account`). Le rôle custom « HouseFlow Deployer » a reçu les permissions
  `Microsoft.KeyVault/vaults/{read,write,delete}` et `vaults/accessPolicies/write`
  (`infrastructure/rbac/houseflow-deployer.role.json`, commande de mise à jour dans
  `specs/architecture.md`) ; le fournisseur `Microsoft.KeyVault` a dû être enregistré sur
  l'abonnement. Le provider azurerm est configuré avec `purge_soft_delete_on_destroy = false` et
  `recover_soft_deleted_key_vaults = false` : l'API `deletedVaults` est au niveau abonnement,
  hors portée d'un rôle limité au resource group.
- **`certificate.yml`** — émission `lego` (DNS-01 OVH, serveur ACME de production), import PFX
  dans Key Vault (algorithmes legacy 3DES/SHA1 obligatoires, sinon Key Vault et Container Apps
  rejettent le fichier), upload sur l'environnement `cae-houseflow`. Déclenché après un run
  `Infrastructure` réussi sur `main`, au push du workflow, le 1er du mois, ou à la main (`force`).
  Idempotent : n'émet que si le certificat manque, expire dans moins de 30 jours ou vient du
  staging ; refait l'upload à chaque run. Épinglé sur lego 5.5.1 (`lego run --accept-tos …`, la
  v5 a déplacé les options globales sous la sous-commande). Adresse de contact :
  `vars.LETSENCRYPT_EMAIL` (repli `admin@houseflow.cloud`).
- **DNS découplé des apps** — `deploy-dns-ovh` ne lit plus que `main.tfstate` : le FQDN par défaut
  d'une Container App est `<app>.<default_domain>` et l'ID de vérification est une propriété de
  l'environnement. Le DNS s'applique donc *avant* les apps (ordre `main` → DNS → `deploy-*`), ce
  qui supprime le double apply de #203. Nommage aplati : `api-preprod.houseflow.cloud` (un seul
  label, le wildcard ne couvre qu'un niveau). Le CNAME `www` exigeait la suppression, côté OVH,
  de la redirection web et du `TXT www "3|welcome"` posé par défaut (RFC 1034 : un CNAME ne
  coexiste avec rien).
- **Bindings déclaratifs** — `deploy-preprod`/`deploy-prod/custom-domains.tf` :
  `azurerm_container_app_custom_domain` en `SniEnabled` sur l'output `wildcard_certificate_id` de
  `main`. Plus de `azapi` ni de `local-exec az` : les certificats gérés `cert-*-preprod/prod` ont
  été détruits une fois les hôtes rebindés (Azure refuse de supprimer un certificat encore lié).
- **Previews de PR** (`modules/ephemeral-env`) — chaque preview crée ses enregistrements OVH
  (`api-pr-<n>` CNAME + TXT asuid, `pr-<n>` CNAME vers la Static Web App, TTL 60 s), lie
  `api-pr-<n>` au wildcard et `pr-<n>` à la Static Web App (délégation CNAME, certificat émis
  par Azure), après un `time_sleep` de 60 s de propagation. Frontend et API étant same-site, le
  cookie de refresh repasse sur `SameSite=Lax`. `pr-preview.yml` passe les credentials OVH aux
  étapes apply et destroy. Le domaine de la Static Web App est une opération longue dont Azure
  publie l'état au niveau souscription : un second rôle, « HouseFlow Deployer (subscription) »
  (`infrastructure/rbac/houseflow-deployer-subscription.role.json`, `Microsoft.Web/locations/*/read`
  seulement — l'action exacte `staticSitesOperationStatuses/read` n'étant pas publiée par le
  provider), est assigné au même service principal à l'échelle de la souscription
  (`Assign-DeployerSubscriptionRole.ps1`).
- **Workflows** — `infra.yml` : garde-fou sur le plan sauvegardé (refuse toute destruction de
  ressource protégée : environnement, PostgreSQL, Key Vault, VNet, identité, Log Analytics) et
  sur le DNS (destruction d'un enregistrement seulement avec le marqueur de commit
  `[dns-allow-destroy]` ou l'input `allow_dns_destroy`) ; `plan-dns-ovh` s'enchaîne après
  `apply`. `deploy.yml` : attente du run `Infrastructure` (puis `Certificate`) du même commit
  (`scripts/ci/wait-infrastructure.sh`, jusqu'à 2 h — la file GitHub a dépassé l'heure), plus de
  groupe de concurrence au niveau workflow (un run en attente d'approbation bloquait tous les
  suivants), réservation du tag CalVer par push-first avec retry (deux builds concurrents
  généraient le même tag).
- **Vérifié en conditions réelles** — `https://api-preprod.houseflow.cloud/health`,
  `https://preprod.houseflow.cloud/`, `https://api.houseflow.cloud/health`,
  `https://www.houseflow.cloud/` : HTTP 200, `CN=*.houseflow.cloud`, CORS restreint à l'origine
  exacte du frontend.

**Limites connues.** L'apex nu `https://houseflow.cloud` réinitialise la connexion : la
redirection OVH est en HTTP seul (hors Terraform). Les enregistrements `rouss.be` restent à
supprimer manuellement chez OVH (#208). Les certificats gérés `cert-*` ne reviendront pas : tout
nouvel hôte doit se lier au wildcard.

## Recent Changes (2026-09-11)

### Admin interface (US-400 (#191))
- `User.IsAdmin` (migration `20260911193042_AddIsAdminToUser`, default false).
- `AuthService` issues a `role: Admin` claim in JWTs of admins; `UserDto`/`AuthResponse` expose `isAdmin`
  (the Blazor `AuthUser` stores it; the header shows an "Administration" link for admins).
- New `AdminService` + `AdminController` (`GET /api/v1/admin/stats`, `GET /api/v1/admin/users?search&page&pageSize`,
  `PUT /api/v1/admin/users/{id}/admin`), documented in `specs/openapi.yaml` (tag Admin; `SetUserAdminRequest`
  generated + aliased). Self-demotion is refused (400); unknown user → 404.
- Bootstrap admins via `Admin:BootstrapEmails` (appsettings.json → `julienrousselle@outlook.be`): promoted at API
  startup if the account exists, at registration otherwise.
- New page `Features/Admin/AdminPage.razor` (stats tiles via `Components/StatCard.razor`, user list with search,
  pagination and confirm modal for grant/revoke) + `admin.*` i18n keys.
- Tests: `tests/HouseFlow.IntegrationTests/Admin/AdminTests.cs` (9 tests: 401/403 incl. API key, bootstrap flag,
  stats, search/pagination, grant/revoke, self-demotion, 404) and `e2e/tests/admin.spec.ts` (4 scenarios, using the
  `e2e-admin@houseflow.test` bootstrap admin injected by `scripts/dev-api.sh` / CI).

## Recent Changes (2026-09-23) — repasse complète

### Correctifs issus de la relecture en quatre axes (backend, frontend, docs, sécurité)
- **Fenêtre de grâce des refresh tokens bornée.** Le jeton frère introduit lors du merge du
  2026-09-14 neutralisait la détection de réutilisation : les deux branches ne collisionnaient
  plus jamais. Désormais **une seule grâce par jeton parent** (colonne `GraceUsedAt`, migration
  `AddRefreshTokenGraceUsedAt`), le frère **hérite de l'échéance** du jeton qu'il double, et le
  second rejeu retombe sur la révocation de famille. Le contrôle Art. 18 passe **avant** ce bloc.
- **Élévation vers administrateur fermée.** L'unicité des e-mails est désormais insensible à la
  casse à l'inscription **et** à la rectification, comme l'est déjà `AdminBootstrap`.
- **Endpoints RGPD restreints au JWT** (`AuthenticationSchemes = Bearer`) : une clé d'API ne peut
  plus déclencher l'export complet ni changer l'adresse e-mail du compte. `ValidateKeyAsync`
  refuse en outre les clés d'un compte sous limitation Art. 18.
- **`GetClientIp` ne lit plus `X-Forwarded-For`** : la preuve d'acceptation des CGU et la trace
  d'export étaient falsifiables par l'utilisateur lui-même.
- **E-mails retirés des journaux** (`AuthService` ×3, `AdminService`), conformément à ce que la
  documentation affirmait déjà.
- **`DataRetentionOptions` validé au démarrage** : une durée ou une taille de lot à 0 désactivait
  la purge en silence.
- **Migration purgeant les refresh tokens en clair** antérieurs au hachage.
- **5 chemins OpenAPI restaurés** (`/users/me`, `/users/me/export`, `/users/me/consent`), perdus
  dans une résolution de conflit sans que rien ne le signale.
- **Textes légaux corrigés** : tableau des traceurs (seul `houseflow_session` existe), durée réelle
  du cookie, sort d'une maison partagée uniquement avec des locataires, nonce CSP inexistant retiré.
  Version de politique portée à **2026-09-23**, et un test verrouille l'égalité des deux constantes.
- **Registre** : colonnes manquantes ajoutées à TR-01, **fiche TR-08** créée pour le back-office
  d'administration, réserve explicite sur les maisons préservées de `dbtools`, quatre points ouverts
  ajoutés. Sous-traitants, procédure de violation et `SECURITY.md` alignés sur la réalité.
- **Export** : le frontend n'annonce plus « téléchargé » quand le navigateur a échoué, alors que le
  quota horaire est déjà consommé. Un administrateur ne perd plus `IsAdmin` en enregistrant son profil.

## Recent Changes (2026-09-23)

### Fusion de 102 commits de `main` dans la branche RGPD
- **`scripts/sanitize-pii.sh` supprimé côté `main`**, remplacé par la chaîne `dbtools`
  (`pseudonymize.sql` + `verify.sql` bloquant + `PseudonymizationTests`). La suppression est
  acceptée : la couverture de `pseudonymize.sql` englobe strictement celle de l'ancien script.
- **`Users.ConsentPolicyVersion` classée non personnelle** dans `PseudonymizationTests` : c'est
  la seule colonne texte ajoutée par la branche, et le test refuse toute colonne non classée.
- **Fiche TR-07 du registre réécrite.** Elle décrivait une préproduction disparue et affirmait
  qu'aucune personne réelle n'était concernée. C'est faux depuis `preserved_emails` : le compte
  du mainteneur traverse la chaîne **intact** jusque dans les environnements de PR. La fiche le
  dit désormais, et pose la règle qu'ajouter le compte d'un tiers à cette liste exigerait son
  information préalable. Références corrigées dans le README RGPD, les sous-traitants, la LIA
  et la procédure de violation.
- **`verify-e2e.sh`** : la sonde d'assets obsolètes de `main` est conservée, portée sur
  `$FRONTEND_URL` au lieu du port 3000 en dur, pour rester compatible avec les worktrees.

## Recent Changes (2026-09-14)

### Fusion de la session persistante et du hachage des refresh tokens (RGPD, #132–#139)
- Les deux chantiers touchaient la même zone : `main` a introduit les **familles de jetons** (« se souvenir de moi »,
  éviction de la session la moins récemment utilisée au-delà de dix, fenêtre de grâce de 30 s pour la course entre
  onglets) pendant que la branche RGPD hachait les refresh tokens en SHA-256 (Art. 32(1)(a)). L'architecture de
  `main` est conservée, le hachage réappliqué par-dessus : `CreateRefreshToken` rend `(entité, jeton en clair)`,
  la valeur en clair ne sort que vers le cookie HttpOnly, et tous les lookups passent par `TokenHasher.Hash`.
- **Fenêtre de grâce adaptée.** `main` renvoyait à l'onglet perdant le jeton courant ; la base n'en détenant plus
  que l'empreinte, cette valeur n'est pas rejouable. L'onglet perdant reçoit désormais un **jeton frère dans la
  même famille**, sans révoquer celui de l'onglet gagnant : même intention, aucun secret conservé en clair.
- **Cookie de refresh factorisé** dans `src/HouseFlow.API/Authentication/RefreshTokenCookie.cs` : nom, chemin
  restreint `/api/v1/auth` (minimisation, Art. 25/32), `SameSite` configurable (`Auth:CookieSameSite`, `None` sur
  les previews de PR) et expiration. `AuthController` et `UsersController` (suppression de compte) s'appuient sur
  la même source, sans quoi le navigateur refuse la suppression du cookie.
- **Tests d'intégration hors devcontainer** : `POSTGRES_HOST` doit rester **non défini** (garde-fou du
  `IntegrationTestFixture`, qui refuse tout hôte autre que le sidecar `postgres` avant un `DROP DATABASE`).
  Aspire démarre alors son propre conteneur PostgreSQL ; Docker doit tourner.
## Recent Changes (2026-09-16) — Bascule prod vers `houseflow.cloud`

`infrastructure/terraform/deploy-prod` pointait encore vers `houseflow.rouss.be`. Depuis #202
(mergée), les enregistrements DNS de `www.houseflow.cloud` / `api.houseflow.cloud` existent déjà
côté OVH (pilotés par `deploy-dns-ovh`), donc la bascule ne portait que sur `deploy-prod` :

- `var.frontend_domain_prod` → `www.houseflow.cloud`, `var.api_domain_prod` → `api.houseflow.cloud`
  (le frontend est sur `www.`, pas sur l'apex nu — voir `specs/architecture.md` § DNS)
- `var.jwt_issuer` / `var.jwt_audience` alignés sur les nouveaux domaines — invalide tous les JWT
  existants en prod (déconnexion globale), accepté comme non-problème vu l'absence d'utilisateurs
  réels
- `custom-domains.tf` référence déjà les variables (`var.api_domain_prod`/`var.frontend_domain_prod`),
  aucun changement de logique nécessaire — seuls les commentaires documentant les prérequis DNS ont
  été mis à jour
- Les enregistrements DNS `rouss.be` restent en place chez OVH (hors Terraform) le temps de vérifier
  `houseflow.cloud` en prod, à supprimer manuellement ensuite (#208)

L'apply se fait automatiquement au merge sur `main` (job `deploy-prod` de `deploy.yml`, avec
approbation manuelle sur l'environnement GitHub `prod`) — ce changement ne modifie que les valeurs
par défaut des variables Terraform, pas le workflow de déploiement.

## Recent Changes (2026-09-16)

### Issue routine: close the self-retriggering loop on `claude`-labelled issues

Issue #204 fired six automated sessions in thirteen minutes. Each one found the same blocker (#204
depends on #202, not yet merged), posted a comment saying so, and that comment re-triggered
`claude-issue.yml` — the routine comments under the repo owner's GitHub identity, so the workflow
could only tell it apart from a human reply by the `<!-- claude-routine:auto -->` marker, which
those comments didn't carry. The loop stopped only when the `claude` label was removed by hand.

- **Root cause** — the marker requirement lived in the workflow's header comment, in
  PROJECT_KNOWLEDGE.md and in the routine's own prompt (hosted outside the repo), but not in
  `CLAUDE.md`, the one file every session reads before commenting. It is now a rule of its own in
  the Taxonomy section, restated inline at the two points where a session comments (Phase 2 §1
  question-when-blocked, Phase 3 §6 final report).
- **Defence in depth** — `claude-issue.yml` no longer relies on the agent's cooperation alone: the
  `issue_comment` job also skips comments containing the `Generated by [Claude Code]` attribution
  footer, which the agent appends to every GitHub comment it writes.

Not covered here: the `claude` label is still not removed automatically when a session stops
blocked, so a blocked issue stays armed for the next manual re-label.

## Recent Changes (2026-09-14)

### Issue-routine prompt: ask on the issue when info is missing, branch naming tied to the issue

Two gaps in the `claude`-label routine ("Correction issue HouseFlow", `trig_017zpGmaCX8P9nKNdqqkni8h`)
fixed after first real-world use:

- The routine's prompt now explicitly tells it to post clarifying questions as a comment on the
  issue (`gh issue comment`) and stop without coding when something needed to implement safely is
  missing or ambiguous — rather than guessing or silently doing nothing. A later run re-reads the
  issue's comments and can pick up an answer given in the meantime.
- Branches it creates are now named `claude/issue-<n>-<short-kebab-case-summary>` (e.g.
  `claude/issue-201-fix-login-redirect`) instead of the default random `claude/<adjective>-<name>`,
  so a branch is identifiable from its issue at a glance. `CLAUDE.md` Phase 2 documents the same
  convention for interactive sessions, plus the interactive-vs-automated split for when to ask the
  user directly versus commenting on the issue.
- The routine also now posts a final report comment on the issue when done (PR link, brief
  summary, CI state) and is told to keep its own conversational output minimal — GitHub comments
  (questions, blockers, final report) are the primary channel, not the session transcript.
  `CLAUDE.md` Phase 3 documents this "automated session only" step alongside the interactive flow.
- `claude-issue.yml` also triggers on `issue_comment: created`, so replying to Claude's question
  on the issue starts a **new** session (routines don't resume a prior one) that re-reads the
  issue and picks up from the answer. To avoid an infinite loop — a routine's comments post under
  the routine owner's own GitHub identity, indistinguishable from a human reply by author alone —
  every automated comment (the workflow's "session started" ping and the routine's own questions/
  blockers/final report) is prefixed with the `<!-- claude-routine:auto -->` marker. Since the
  marker depends on the session remembering to add it — and #204 showed it doesn't always — the
  trigger treats the `Generated by [Claude Code]` attribution footer as a second automated-comment
  signal. The `issue_comment` trigger only fires when the new comment carries neither signal, the
  issue is still open, still carries the `claude` label, and isn't a PR comment. Caveat: answering
  Claude with GitHub's "Quote reply" copies the footer into the reply and will be ignored — reply
  without quoting, or re-apply the `claude` label.
- The routine is edited from the routines web UI (`update_trigger` refuses routines not created by
  an agent's own `create_trigger` call — this one was created via the web UI/API directly), so its
  prompt is kept in sync with `CLAUDE.md` by hand going forward.

## Recent Changes (2026-09-12)

### Session persistante « Se souvenir de moi », JWT en mémoire, détection de réutilisation (#164)
- Le JWT n'est plus écrit dans `localStorage` (ni le profil dans `sessionStorage`) : `TokenStore` est purement
  en mémoire et `App.razor` échange le cookie HttpOnly contre un access token à chaque démarrage. Avant, fermer le
  navigateur perdait le profil (`sessionStorage`) mais gardait le JWT sur disque → reconnexion forcée sans gain de sécurité.
- Case « Se souvenir de moi » sur `/login` (`LoginRequest.rememberMe`, `specs/openapi.yaml`) : cookie persistant
  365 jours glissants ; sinon cookie de session (24 h serveur).
- `RefreshTokens` : colonnes `FamilyId` (indexée) et `RememberMe` (migration `20260912192157_AddRefreshTokenFamilyAndRememberMe`,
  backfill d'une famille par token existant). Détection de réutilisation par famille avec grâce de 30 s, 10 sessions max
  par utilisateur (éviction LRU), purge des tokens révoqués après 7 jours. Détails : « Sessions » ci-dessus.
- Au démarrage, le refresh n'est tenté que si un indice de session (`localStorage` `houseflow_session`) existe, avec le
  splash affiché et un délai max de 45 s : l'API de preview (0 réplica au repos, ~30 s de démarrage à froid) laissait
  une page blanche à tout visiteur, même déconnecté.
- Attribut `SameSite` du cookie configurable (`Auth:CookieSameSite`, Lax par défaut) et positionné à `None` sur les previews
  PR (frontend et API sur deux sites) ainsi que sur l'API des E2E, dont un scénario pilote le frontend depuis `127.0.0.1:3000`
  pour reproduire ce cas cross-site (#196).
- E2E : plus d'injection de token dans `localStorage` ; les tests posent le cookie `refreshToken` dans le contexte
  Playwright (`e2e/fixtures/auth.ts` : `refreshCookieFrom` / `addRefreshCookie`, qui pose aussi l'indice de session).
  Nouvelle spec `session-persistence.spec.ts`.
  Attention : `page.request` partage le cookie jar du navigateur — préparer les données avec la fixture `request` (isolée)
  quand le test doit ensuite voir la page de login.
- Les shims `window.__setAccessToken` / `__INITIAL_AUTH_TOKEN` et les helpers `hf.local*`/`hf.session*` de `app.js` sont supprimés.

### 2026-09-12 — Claude Code session on labeled issues (`claude-issue.yml` + routine)

Adding the `claude` label to an issue (label created on the repo) starts a **Claude Code cloud
session** whose only instruction is "handle issue #n by following CLAUDE.md". The mechanism:

- A Claude Code **routine** ("Correction issue HouseFlow", id `trig_017zpGmaCX8P9nKNdqqkni8h`,
  created from the routines web UI with `BarbeRouss/HouseFlow` attached, fresh session per fire,
  same cloud environment as the web sessions) holds the prompt. Its saved prompt reads the issue number from the fire payload
  (`issue=<n>`), reads the issue with `gh`, then follows CLAUDE.md end to end (complete the issue
  if needed, implement with tests, 3-step checklist, PR with `Closes #n`, CI watch via the steward
  skill). Ambiguous or oversized issues get a comment and no push.
- `.github/workflows/claude-issue.yml` is a ~20-line trigger: on `issues: labeled` with label
  `claude`, it POSTs `issue=<n>` to the routine's `/fire` endpoint (bearer token in the
  `CLAUDE_ROUTINE_TOKEN` secret) and comments the session URL on the issue. No toolchain on the
  runner — the session runs in the cloud environment with `init-session.sh`, hooks and skills.
- The label is applied by hand, after reading the issue — the human gate against prompt injection
  from untrusted issue bodies. Only the issue number crosses the API; the session reads the issue
  itself.
- Routines' native GitHub triggers only cover pull requests and releases (not issues), hence the
  API trigger. The `/fire` endpoint is in research preview (`anthropic-beta:
  experimental-cc-routine-2026-04-01`), and routine runs count against the account's daily cap.
  Commits and PRs from these sessions carry the routine owner's GitHub identity.
- One-time setup (done from the routines web UI, the in-session API cannot attach a repository):
  routine with `BarbeRouss/HouseFlow` as repository + an **API** trigger; its token lives in the
  `CLAUDE_ROUTINE_TOKEN` repository secret.

### Devcontainer constructible derrière un proxy TLS intercepteur (Claude Code web)

Le build de l'image devcontainer échouait en session Claude Code web (proxy d'egress
qui re-termine le TLS + hôte tournant en root). Corrigé : la CA du proxy est installée
tôt dans le build et le cas hôte root est géré — **no-op en build local**. Limite
connue : au runtime, le conteneur ne peut pas joindre le proxy explicite, donc
`dotnet restore` (et par conséquent `dotnet test`/`build` et `verify-e2e.sh`) ne tourne
pas dans le devcontainer d'une session web — validation via CI ou en local. La règle
« tout passe par le devcontainer » reste en vigueur.

Détails techniques et limite : `.devcontainer/README.md` (section « Derrière un proxy
TLS intercepteur »). Leçon associée : `tasks/lessons.md` (2026-09-12).

## Recent Changes (2026-08-19)

### 2026-09-12 — Deploy pipeline repaired for the Blazor frontend (issue #155)

`deploy.yml` still built the frontend image from the deleted Next.js directory
(`src/HouseFlow.Frontend`), so every Deploy run on `main` failed since the Blazor migration.

- New `src/HouseFlow.WebHost/Dockerfile` (standalone WASM publish + WebHost overlay, Tailwind
  built in a `node:22-alpine` stage, images pinned by digest) → `houseflow-frontend` image, port 3000.
- `HouseFlow.WebHost` serves `/appsettings.json` from `API_BASE_URL` / `DEMO_MODE` so one image
  works for every environment; Terraform env var `NEXT_PUBLIC_API_URL` → `API_BASE_URL`.
- Deploy health check now probes the frontend too; `pr.yml` gained a `docker-images` job that
  builds both images and smoke-tests the frontend one, so this class of breakage fails the PR.
- Root `.dockerignore` (node_modules, bin/obj, .git, e2e…) keeps both build contexts small.
- The "CI" and "Deploy Blazor POC" entries in the Actions tab are orphaned workflows (files
  deleted, old runs remain); they disappear once their runs are deleted.

### Onion architecture fix: business services moved from Infrastructure to Application

The 8 business-logic services (`AuthService`, `HouseService`, `DeviceService`,
`HouseMemberService`, `MaintenanceService`, `MaintenanceCalculatorService`,
`UserSettingsService`, `ApiKeyService`) previously lived in `Infrastructure/Services/` and
used the concrete EF Core `HouseFlowDbContext` directly — Infrastructure implementing
Application's interfaces, the reverse of what onion architecture requires.

They now live in `Application/Services/` and depend on a new persistence port,
`IApplicationDbContext` (`Application/Interfaces/IApplicationDbContext.cs`), instead of the
concrete DbContext. `HouseFlowDbContext` (`Infrastructure/Data/`) implements that interface.
Infrastructure is now limited to the EF Core/Postgres adapter, migrations, and the Hangfire
cleanup job — no business rules remain there.

`Application` gained package references to `Microsoft.EntityFrameworkCore` +
`.Relational` (EF Core abstractions only — `DbSet<T>`, transaction isolation levels — never
Npgsql), plus `BCrypt.Net-Next`, `System.IdentityModel.Tokens.Jwt`, and the
`Microsoft.Extensions.Configuration/Logging.Abstractions` packages the moved services already
depended on.

Frontend untouched. Full backend test suite (190 tests) verified green after the move, run via
`scripts/feature-env.sh` in the project devcontainer.

## Recent Changes (2026-03-31)

### Loading Skeletons (#40)
- Replaced last remaining "Loading..." text (houses list page) with `HousesGridSkeleton`
- All pages now use skeleton loaders: dashboard, house detail, device detail, houses list
- Documented skeleton component inventory and usage patterns in PROJECT_KNOWLEDGE.md

### API Retry Logic (#42)
1. **Axios interceptor** (`src/lib/api/client.ts`): Exponential backoff (100ms→200ms→400ms) with ±25% jitter, max 3 attempts
2. **Idempotent methods only**: GET, PUT, DELETE, HEAD, OPTIONS are retried; POST/PATCH are not (non-idempotent)
3. **Retryable errors**: 5xx, network errors, timeouts. 4xx errors are never retried
4. **UI indicator** (`components/ui/retry-indicator.tsx`): Amber banner with spinner shown during retries
5. **React Query**: Disabled built-in retry (handled at Axios level to avoid double-retrying)
6. **State tracking**: `onRetryStateChange` listener pattern + `useRetryState` hook for UI binding

### Backend Code Generation from OpenAPI (#39)
- Added NSwag as dotnet local tool (14.6.3 then; 14.8.0 since #377) for server-side code generation
- Two NSwag configs: `nswag-dtos.json` (DTOs) and `nswag-controllers.json` (controller bases)
- Generated DTOs in `Application/Generated/Contracts.g.cs` (namespace `HouseFlow.Contracts`)
- Generated controller base classes in `API/Generated/Controllers.g.cs`
- MSBuild targets auto-regenerate when `specs/openapi.yaml` changes
- Migrated 7 request DTOs to generated types via global using aliases in `ContractAliases.cs`
- Updated OpenAPI spec: added User theme/language, HouseSummary userRole, password pattern
- Helper script: `scripts/generate-api.sh`

## Recent Changes (2026-03-29)

### Security Hardening (#52, #49, #46)
1. **Docker image pinning** (#52): All Dockerfiles now use SHA256 digests (devcontainer, API, frontend)
2. **CORS restriction** (#49): Replaced `AllowAnyMethod`/`AllowAnyHeader` with explicit `WithMethods(GET, POST, PUT, DELETE)` and `WithHeaders(Authorization, Content-Type)`
3. **PII sanitization** (#46): New `scripts/sanitize-pii.sh` anonymises Users, RefreshTokens, AuditLogs, and Invitations for prod→preprod sync. Includes prod safety guard.

### Terraform State Split: Isolate Prod/Preprod from Shared Infra
1. **State separation** (`infrastructure/terraform/`):
   - `main/` → shared infra only (VNet, PostgreSQL, CAE, identity, bastion) — `main.tfstate`
   - `deploy-prod/` → prod Container Apps (ca-api-prod, ca-frontend-prod) — `deploy-prod.tfstate`
   - `deploy-preprod/` → preprod Container Apps (ca-api-preprod, ca-frontend-preprod) — `deploy-preprod.tfstate`
   - `ephemeral/` → PR preview environments — `ephemeral-pr-{N}.tfstate` (one state per PR)
   - Deploy directories read shared resources via `terraform_remote_state` from `main.tfstate`

2. **Workflow changes**:
   - `deploy.yml` → each job targets its own Terraform directory with simple `api_image_tag`/`frontend_image_tag` variables
   - `infra.yml` (new) → plan-only on push to `main`, apply via manual `workflow_dispatch` with production approval gate
   - `migrate-container-apps.yml` (one-time) → imports Container Apps into new states, removes from `main.tfstate`
   - Removed `migrate-state.yml` (obsolete one-time state split workflow)

3. **Benefits**:
   - Deploying preprod can no longer accidentally update prod Container Apps
   - Each environment has its own state lock — no concurrency conflicts
   - Infrastructure changes require manual approval, not auto-applied on every deploy

## Recent Changes (2026-03-27)

### VNet Integration & Entra ID Passwordless Auth
1. **Network** (`infrastructure/terraform/network.tf`):
   - VNet 10.0.0.0/16 with delegated subnets (Container Apps /23, PostgreSQL /28)
   - Private DNS Zone for PostgreSQL internal resolution
   - PostgreSQL no longer publicly accessible

2. **Entra ID Auth** (`infrastructure/terraform/identity.tf`, `src/HouseFlow.API/Program.cs`):
   - User-assigned managed identity for Container Apps → PostgreSQL
   - `DefaultAzureCredential` + `UsePeriodicPasswordProvider` for automatic token refresh
   - Password auth disabled on PostgreSQL — Entra ID only
   - Added `Azure.Identity` NuGet package

3. **Bastion** (`infrastructure/terraform/bastion.tf`):
   - SSH tunnel Container App (scale-to-zero) for DBeaver/psql access to private DB
   - Image pinned to `linuxserver/openssh-server:version-10.2_p1-r0`

4. **Security**:
   - Targeted CanNotDelete locks on prod apps + prod/preprod databases (not RG-level)
   - CORS fix: `SetIsOriginAllowed(_ => true)` when origin is wildcard (spec-compliant)

## Recent Changes (2026-03-26)

### US-062 (#80): Azure Container Apps Deployment with Terraform
1. **Terraform Infrastructure** (`infrastructure/terraform/`):
   - Provider azurerm ~4.0 with OIDC backend
   - Separate states: `main/` (shared infra), `deploy-prod/`, `deploy-preprod/`, `ephemeral/`
   - PostgreSQL Flexible Server (B1ms) with prod + preprod databases
   - Container Apps Environment shared across all environments
   - Management locks (CanNotDelete) on prod Container Apps and prod/preprod databases
   - `prevent_destroy` lifecycle on prod resources
   - GHCR registry credentials via PAT

2. **Workflows**:
   - `deploy.yml`: Build & push to GHCR → deploy preprod → manual approval → deploy prod
   - `infra.yml`: Plan on push, apply via manual dispatch with approval
   - Health checks via Container App URLs (`/alive` endpoint)

3. **Security**:
   - Custom RBAC role "HouseFlow Deployer" (not Contributor)
   - Azure Policies: resource type allowlist + PostgreSQL SKU restriction
   - Setup guide: `docs/azure-setup-guide.md`

### US-063 (#88): Ephemeral PR Preview Environments
1. **Terraform Module** (`infrastructure/terraform/modules/ephemeral-env/`):
   - Creates Container Apps + database per PR
   - Shared Container Apps Environment and PostgreSQL server

2. **PR Preview Workflow** (`.github/workflows/pr-preview.yml`):
   - Auto-deploy on PR open/sync, auto-destroy on PR close
   - Max 3 simultaneous preview environments
   - Posts preview URL as PR comment

3. **Local Full-Stack Environment** (.NET Aspire):
   - `dotnet run --project src/HouseFlow.AppHost` orchestre API + Blazor WASM + PostgreSQL
   - En worktree/devcontainer : `scripts/feature-env.sh up <nom>` (conteneur dédié, ports assignés automatiquement)

### API Key Generation for External Integration (Phase 3)
- New `ApiKey` entity with SHA-256 hashed key storage, prefix-based lookup
- `ApiKeyScope` enum: `ReadOnly` / `ReadWrite`
- Dual authentication scheme: `PolicyScheme` forwards to JWT or API key handler based on request headers
- API key auth via `X-API-Key` header or `Authorization: Bearer hf_...`
- `ApiKeysController` with CRUD endpoints at `api/v1/users/api-keys`
- Global `ApiKeyScopeEnforcementFilter` blocks write operations for ReadOnly keys
- Max 5 active keys per user
- New `/settings` page with API key management UI
- i18n support (FR/EN) for all API key strings
- Settings link added to header dropdown menu
- EF migration: `AddApiKeys`

## Recent Changes (2026-03-23)

### Separate DB Migrations from API Startup (#45)
- Removed auto-migration (`Database.Migrate()`) from API startup
- Added `--migrate` CLI mode: `dotnet HouseFlow.API.dll --migrate` runs migrations then exits
- Docker-compose (preprod/prod) now use a `migrate` init container that runs before the API starts
- API depends on `migrate` with `service_completed_successfully` condition
- Integration tests (Testing env) still auto-migrate via Program.cs
- CI E2E tests already used `dotnet ef database update` separately

## Recent Changes (2026-03-18)

### Phase 2: Security Hardening & Background Jobs
1. **Hangfire Background Jobs**:
   - Added Hangfire with PostgreSQL storage (separate `hangfire` schema)
   - `CleanupExpiredInvitationsJob`: daily job that marks expired invitations and deletes old ones (>30 days)
   - Dashboard available at `/hangfire` in Development only
   - Packages: `Hangfire.AspNetCore`, `Hangfire.PostgreSql`, `Hangfire.Core`

2. **Security Fixes**:
   - Cryptographic invitation tokens (32 bytes via `RandomNumberGenerator`)
   - Serializable transactions for invitation acceptance (race condition prevention)
   - Token redaction for non-owner users
   - Max 20 pending invitations per house
   - Self-accept prevention, inviter name masking
   - `CanViewCosts` permission for tenants (new DB column + migration)

3. **CI Improvements**:
   - Added `JunitXml.TestLogger` to test projects for CI test reports
   - `dorny/test-reporter` for backend, frontend unit, and E2E test results
   - Added `permissions: checks: write` to workflow

## Recent Changes (2026-03-17)

### Phase 2: Collaboration
1. **Backend - RBAC & Invitation System**:
   - New entities: `HouseMember` (join table with Role + CanLogInterventions), `Invitation` (UUID token, 7-day expiry)
   - New enums: `HouseRole` (Owner, CollaboratorRW, CollaboratorRO, Tenant), `InvitationStatus`
   - `HouseMemberService`: full RBAC with `GetUserRoleAsync`, `EnsureAccessAsync`, invitation CRUD
   - Backward-compatible: `House.UserId` still indicates owner, `GetUserRoleAsync` checks it first
   - `CreateHouseAsync` and `RegisterAsync` now create both House AND HouseMember(Owner) records
   - Role-based access on all endpoints (devices, maintenance, houses)
   - Tenant cost/provider hiding in maintenance history
   - Configurable `canLogInterventions` for tenants
   - New endpoints: Members CRUD, Invitations CRUD, `/api/v1/collaborators`
   - EF Core migration: `AddCollaborationTables`

2. **Frontend - Collaboration UI**:
   - New API hooks: `useHouseMembers`, `useAllCollaborators`, `useCreateInvitation`, `useAcceptInvitation`, etc.
   - `HouseSummaryDto` and `HouseDetailDto` now include `userRole`
   - Invitation acceptance page at `/{locale}/invitations/{token}`
   - Members management section on house detail page (create invitations, copy links, manage roles)
   - Shared house badges on dashboard cards
   - Role-based UI: hide edit/delete for non-owners, hide add device for read-only
   - Register form supports `?invitation=` query param
   - i18n keys for collaboration features (fr + en)

3. **Tests**: 21 new integration tests for collaboration (invitations, members, RBAC access control)

### Session Initialization (Claude Code Web)
- Added `scripts/init-session.sh` - auto-starts Docker, restores .NET deps, installs npm deps & Playwright
- Added `.claude/settings.json` with SessionStart hook (runs on each new web session)
- **Required network whitelist** for full test execution:
  - Docker Hub: `registry-1.docker.io`, `auth.docker.io`, `*.cloudflarestorage.com`
  - Playwright: `cdn.playwright.dev`, `playwright.download.prss.microsoft.com`

### US-045 (#64): Upcoming Tasks (Dashboard)
- Added `limit` query parameter to `GET /api/v1/due-dates`
- Fixed sorting: tasks never done (null NextDueDate) now appear first
- Frontend dashboard uses `limit=5`
- 3 new integration tests (sorted by date, respects limit, user isolation)

## Recent Changes (2026-03-11)

### Backend Stabilization
1. **Code Review & Fixes**:
   - Fixed AuthController to return 409 Conflict for duplicate email registration
   - Fixed DevicesController.GetDeviceMaintenances missing 403 handler
   - Added 6 new tests for revoke/logout endpoints
   - Added tests for Custom periodicity, DTO validation, authorization

2. **MaintenanceCalculatorService Extraction**:
   - Created `IMaintenanceCalculatorService` interface
   - Centralized score/status calculation logic from HouseService, DeviceService, MaintenanceService
   - Methods: CalculateNextDueDate, CalculateMaintenanceStatus, CalculateDeviceScore, CalculateHouseScore

3. **Database Schema Simplification**:
   - Removed Organizations and HouseMembers tables
   - Direct User → House ownership (UserId on House)
   - User: Name split into FirstName + LastName
   - Device: Metadata replaced with Brand + Model fields

4. **Default Admin User**:
   - Auto-seeded in Development environment only
   - Credentials: admin@admin.com / admin

### Test Coverage
- 85 backend tests passing (7 unit + 78 integration)
- 70 E2E tests passing
- Tests use InMemory database (doesn't check migrations)

## Previous Changes (2025-12-25)

### API-First Workflow Implementation
1. Updated `openapi.yaml`:
   - Made house address fields optional (address, zipCode, city)
   - Added `firstHouseId` to `AuthResponse`
2. Regenerated frontend TypeScript client from OpenAPI
3. Updated backend DTOs and entities to match spec
4. Documented API-First workflow in README.md

### UI/UX Improvements
1. Analyzed wireframes for design specifications
2. Updated color palette to indigo-based theme
3. Increased border radius from 0.5rem to 0.75rem
4. Updated both light and dark mode color schemes

### Internationalization Fixes
1. Added missing translation keys to en.json and fr.json
2. Updated components to use translation keys
3. Eliminated English/French mixing throughout the application

### Feature Implementations
1. **Auto-Create First House**: On registration, creates "Ma Maison" *(removed 2026-09-27 — onboarding P05 creates it)*
2. **Single House Auto-Redirect**: Users with 1 house are redirected to house details *(no longer true)*
3. **Optional Address Fields**: Address, zipCode, city no longer required
4. **Device Creation Flow**: Redirects to device creation after registration *(replaced 2026-09-27 by the P05 → P06 onboarding)*

## Known Issues

- English copy of the landing page (`landing.title` / `landing.subtitle`) and the invitation wording (« Créer
  l'invitation », « Invitation en attente » — no email is sent) await a product review.

## File Locations

### Configuration
- OpenAPI Spec: `specs/openapi.yaml`
- Tailwind Config (v4, CSS-first — no `tailwind.config.js`): `src/HouseFlow.Web/Styles/app.input.css` (`@theme inline`, `@source`, `@plugin`) → output `src/HouseFlow.Web/wwwroot/css/app.css`
- i18n Messages: `src/HouseFlow.Web/Localization/Resources/{fr,en}.json`
- Rider Run Configs: `.idea/.idea.HouseFlow/.idea/runConfigurations/`

### Key Backend Files
- RGPD: `src/HouseFlow.Application/Common/{GdprPolicy,IpAddressAnonymizer,TokenHasher,DataRetentionOptions,CsvExportWriter}.cs`, `Services/{UserAccountService,ConsentService}.cs`, `src/HouseFlow.Infrastructure/Jobs/DataRetentionJob.cs`, `src/HouseFlow.API/Controllers/UsersController.cs`
- Auth Service: `src/HouseFlow.Application/Services/AuthService.cs`
- Admin Service: `src/HouseFlow.Application/Services/AdminService.cs` (+ `Common/AdminBootstrap.cs`, `API/Controllers/AdminController.cs`)
- House Service: `src/HouseFlow.Application/Services/HouseService.cs`
- Device Service: `src/HouseFlow.Application/Services/DeviceService.cs`
- Maintenance Service: `src/HouseFlow.Application/Services/MaintenanceService.cs`
- Maintenance Calculator: `src/HouseFlow.Application/Services/MaintenanceCalculatorService.cs`
- Persistence port: `src/HouseFlow.Application/Interfaces/IApplicationDbContext.cs`
- DTOs: `src/HouseFlow.Application/DTOs/`
- Entities: `src/HouseFlow.Core/Entities/`
- DbContext (implements the persistence port): `src/HouseFlow.Infrastructure/Data/HouseFlowDbContext.cs`
- Migrations: `src/HouseFlow.Infrastructure/Migrations/`

### Key Frontend Files
- API Client: `src/HouseFlow.Web/Api/` (`ApiService.cs`, `Generated/ApiClient.g.cs`, `ApiErrors.cs`, `UiTypes.cs`, `ContractValues.cs`, `RetryState.cs`)
- Pages (by feature): `src/HouseFlow.Web/Features/` (Admin, Auth, Dashboard, Devices, Houses, Invitations, Legal, Settings, Setup, Shared)
- Layouts: `src/HouseFlow.Web/Layout/` (`MainLayout`, `AuthLayout`, `SetupLayout`, `DashboardLayout`, `AppShell`, `ErrorLayout`, `ProtectedLayoutBase`)
- Shared Components: `src/HouseFlow.Web/Components/`
- Services / rules: `src/HouseFlow.Web/Services/` (`ToastService`, `NavCounterService`, `SessionService`, `AppIconService`), `src/HouseFlow.Web/Rules/` (`ClientDate`, `DueStatus` = `StatusRules`/`DateFormatter`/`MoneyFormatter`, `IntervalRules`, `InitialDueRules`)
- Styles (Tailwind source + design tokens): `src/HouseFlow.Web/Styles/app.input.css`
- Static assets: `wwwroot/fonts/` (self-hosted woff2), `wwwroot/icons/` (app icon / favicon by status), `wwwroot/manifest.webmanifest`
- Auth: `src/HouseFlow.Web/Auth/` (`TokenStore`, `AppAuthStateProvider`, `AuthMessageHandler`, `RedirectGuard`, `AppRoutes`)
- Localization: `src/HouseFlow.Web/Localization/` (`Localizer`, `LocalizationState`, `Resources/{fr,en}.json`)
- Runtime config: `src/HouseFlow.Web/wwwroot/appsettings.json` → `AppConfig.cs`

### Frontend Structure
```
src/HouseFlow.Web/
├── Api/                   # ApiService (HttpClient wrapper), DTOs, RetryState
├── Auth/                  # TokenStore, AppAuthStateProvider, AuthMessageHandler, RedirectGuard, AppRoutes
├── Components/            # Shared Razor components (C1–C8, Modal, ConfirmDialog, MaintenanceRow, AsyncSection, ...)
├── Features/              # Routable page components, grouped by area
│   ├── Admin/            # AdminPage (P12)
│   ├── Auth/             # Login (P02), Register (P03)
│   ├── Dashboard/        # Dashboard (P07)
│   ├── Devices/          # DeviceDetailPage (P10), DeviceModal (M2)
│   ├── Houses/           # HousesPage (P08), HouseDetailPage (P09), HouseModal (M1), MembersModal (M5)
│   ├── Invitations/      # AcceptInvitation (P04)
│   ├── Legal/            # LegalPage, PrivacyPolicy (P14), TermsOfService (P15) (+ FR/EN content components, frozen)
│   ├── Settings/         # Settings (P11) + Profile/Data/ApiKeys/DeleteAccount sections
│   ├── Setup/            # SetupHouse (P05), SetupDevices (P06)
│   └── Shared/           # Landing (P01), NotFoundPage (P13), DemoData, DeviceCatalog
├── Layout/               # MainLayout, AuthLayout, SetupLayout, DashboardLayout, AppShell, ErrorLayout, ProtectedLayoutBase
├── Localization/         # Localizer, LocalizationState, Resources/{fr,en}.json
├── Rules/                # ClientDate, DueStatus (StatusRules, DateFormatter, MoneyFormatter), IntervalRules
├── Services/             # ToastService, NavCounterService, SessionService, AppIconService
├── Styles/               # app.input.css (Tailwind source)
├── wwwroot/              # compiled css/app.css, js/app.js, fonts/, icons/, manifest.webmanifest, appsettings.json
└── App.razor, Program.cs, _Imports.razor, ThemeService.cs, AppConfig.cs

e2e/                       # (repo root) Playwright E2E
├── fixtures/             # Playwright fixtures (auth, maintenance-seed, db)
├── pages/                # Page Object Models
└── tests/                # E2E test suites
```

### Frontend Commands
```bash
# Tailwind CSS — the only npm scripts in src/HouseFlow.Web
# `dotnet build` compiles the CSS automatically (BuildTailwindCss MSBuild target),
# so these are only needed for a standalone compile or a live watch during dev.
npm run build:css        # Compile Tailwind (Styles/app.input.css → wwwroot/css/app.css)
npm run watch:css        # Recompile CSS on change

# Blazor build / run / test (dotnet + repo scripts, from repo root)
dotnet build src/HouseFlow.Web    # Build the WASM frontend
bash scripts/dev-web.sh start     # frontend (HouseFlow.WebHost) on :3000
bash scripts/verify-e2e.sh        # Playwright E2E (starts API + frontend)
```

## Environment Variables

```env
# Backend (appsettings.Development.json)
ConnectionStrings__DefaultConnection=Host=localhost;Port=5432;Database=houseflow;Username=postgres;Password=yourpassword
Jwt__Key=YourSuperSecretKeyForJWTTokenGeneration123456
Jwt__Issuer=HouseFlowAPI
Jwt__Audience=HouseFlowClient
Admin__BootstrapEmails__0=julienrousselle@outlook.be   # accounts auto-promoted to platform admin (see "Administration")

# OAuth 2.1 authorization server (#304) — every key optional, section OAuth of appsettings.json
OAuth__WebBaseUrl=https://houseflow.cloud              # front end for /oauth/authorize and /oauth/consent; default: first CORS__ORIGINS origin
OAuth__Issuer=https://api.houseflow.cloud              # default: scheme + host of the request (set it in production)
OAuth__Resources__0=https://api.houseflow.cloud/mcp    # audience of the tokens (RFC 8707); default: {scheme}://{host}/mcp
OAuth__AccessTokenLifetimeMinutes=15                   # 1..15 — OAuth__RefreshTokenLifetimeDays=30, OAuth__AuthorizationCodeLifetimeMinutes=5, OAuth__SessionCookieLifetimeMinutes=10

# Frontend (src/HouseFlow.Web/wwwroot/appsettings.json — resolved into AppConfig at startup;
# written at build time from API_BASE_URL / DEMO_MODE by the WriteRuntimeConfig MSBuild target,
# and served from the same env vars at runtime by HouseFlow.WebHost — Aspire, Docker image)
{ "ApiBaseUrl": "http://localhost:5203", "DemoMode": "false" }
```

## Development Guidelines

### Code Style
- Use C# 13 features (required, init, records)
- Follow Onion Architecture principles
- Keep DTOs in Application layer
- Keep entities in Core layer
- Use async/await for all I/O operations

### Testing
- Write E2E tests for all user flows
- Test both French and English locales
- Test all device types
- Test permission matrix

### Git Workflow
- Main branch: `main`
- Feature branches: `feature/description`
- Always run tests before committing
- Use conventional commits

### Security
- Never commit secrets
- Use Azure Key Vault for production
- Validate all user inputs
- Use parameterized queries (EF Core handles this)
- Hash passwords with BCrypt

## Future Improvements

### Feature Backlog
1. Email notifications for upcoming maintenance
2. File attachments for maintenance logs
3. Stripe integration for premium subscriptions
4. Multi-house selection (if more than 1)
5. Export maintenance history to PDF/CSV

### Technical Debt
1. Set up backend code generation from OpenAPI (currently manual)
2. Add more comprehensive error handling
3. Implement retry logic for API calls
4. ~~Add loading skeletons instead of "Loading..." text~~ ✅ Done (issue #40)
5. Implement optimistic UI updates

## Contact & Resources

- **Quick Start**: `README.md`
- **Specifications**: `specs/` (requirements, architecture, openapi) — le QUOI durable, sans statut d'avancement
- **Maquettes UX**: `specs/ux/` (`README.md` = handoff hi-fi, référence visuelle unique)
- **Task Management**: [GitHub Issues](https://github.com/BarbeRouss/HouseFlow/issues) + [Milestones](https://github.com/BarbeRouss/HouseFlow/milestones)
- **Lessons Learned**: `tasks/lessons.md`

---

**Note**: This is a living document. Update it whenever significant changes are made to the project.
