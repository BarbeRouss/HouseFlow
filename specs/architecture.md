# House Flow - Architecture Technique

## Stack

| Couche | Technologie |
|--------|-------------|
| **Frontend** | Blazor WebAssembly (.NET 11, C#) |
| **UI** | Tailwind CSS + BlazorBlueprint (icônes Lucide) |
| **Backend** | ASP.NET Core 11 Web API |
| **ORM** | Entity Framework Core 11 + Npgsql 11 |
| **Base de données** | PostgreSQL |
| **Auth** | JWT (refresh token en cookie HTTP-only) ; OAuth 2.1 embarqué (OpenIddict) pour les clients MCP |
| **Orchestration** | .NET Aspire |
| **Conteneurs** | Docker |
| **Déploiement** | Azure Container Apps (API) + Static Web App (frontend), Terraform |

### Versions et dépendances

- Cible `net11.0` partout ; SDK et images de base 11.0, épinglées par empreinte.
- **Aucune version préliminaire (rc, preview, beta) en production**, sauf exception validée par Julien.
- Les paquets d'une même famille (ASP.NET Core, `Microsoft.Extensions.*`, EF Core, Aspire) restent alignés sur la même version.
- EF Core, le fournisseur Npgsql et `OpenIddict.EntityFrameworkCore` sont en 11.0 / 7.9 (#378). Le DbContext est enregistré une seule fois pour tous les environnements (`NpgsqlDataSourceBuilder` + `AddDbContext`, retry `EnableRetryOnFailure()`) : le composant client `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` est retiré (sa version 17 n'existe qu'en preview). L'hébergement Aspire (`Aspire.Hosting.*`, SDK de l'AppHost) reste en 13.6.5 ; le passage à Aspire 17 est une PR à part.

---

## Structure du projet

```
/src
  /HouseFlow.AppHost        # .NET Aspire orchestrateur
  /HouseFlow.Core           # Entités et interfaces
  /HouseFlow.Application    # Services métier, DTOs, contrats
  /HouseFlow.Infrastructure # EF Core, migrations, jobs
  /HouseFlow.API            # Contrôleurs REST
  /HouseFlow.Web            # Frontend Blazor WebAssembly (.razor)
  /HouseFlow.WebHost        # Hôte ASP.NET servant le WASM publié
```

---

## Frontend : design system

La référence visuelle est [`specs/ux/`](ux/README.md) (handoff hi-fi : tokens, composants,
15 pages et 7 modales en 3 largeurs × 2 thèmes). Son implémentation :

- **Tokens** : variables CSS clair (`:root`) / sombre (`.dark`) dans
  `src/HouseFlow.Web/Styles/app.input.css`, exposées à Tailwind v4 par `@theme inline` (couleurs,
  rayons, ombres, largeurs de contenu), plus des briques `hf-*` (boutons, champs, cartes,
  pastilles…). Aucune couleur brute dans `Features/` : les teintes par type d'appareil et par
  couleur de maison sont dérivées en CSS (`color-mix`) d'un attribut `data-type` /
  `data-house-color`.
- **Polices** : Bricolage Grotesque (titres) et Instrument Sans (texte) **auto-hébergées** en
  woff2 (`wwwroot/fonts`, licence OFL). Aucune requête vers un CDN de polices : ce serait
  transmettre l'IP du visiteur à un tiers.
- **Thème** : Clair / Sombre / Système, classe `.dark` sur `<html>`, posée par `index.html` avant
  le premier rendu (pas de flash) puis par `ThemeService`.
- **Icône de l'app par statut** : logo du header et favicon (`wwwroot/icons/{icon,favicon}-{ok,due,late,none}.svg`)
  suivent le statut global dérivé des compteurs de `GET /dashboard` (`AppIconService`) ;
  icône `ok` fixe sur les pages publiques, `none` pendant l'onboarding et avant la réponse.
  Manifeste PWA `wwwroot/manifest.webmanifest` (PNG 192/512).

Détail des composants et des classes : [`PROJECT_KNOWLEDGE.md`](../PROJECT_KNOWLEDGE.md)
§ *Design System* et *Frontend Architecture*.

---

## Schéma de données

Le schéma courant — entités, champs et relations — est décrit dans
[`PROJECT_KNOWLEDGE.md`](../PROJECT_KNOWLEDGE.md) § *Database Schema*, tenu à jour à chaque
migration. Ne pas le recopier ici : une copie diverge dès la migration suivante.

---

## Dates

Une date d'**échéance, d'intervention ou d'installation** est un jour de calendrier **sans heure ni fuseau** (#480) :
`DateOnly` dans le code, colonne `date` en base, `format: date` (`yyyy-MM-dd`) dans l'API. Les instants réels (`createdAt`,
`expiresAt`, journaux…) restent des `DateTime` UTC avec leur heure.

« **Aujourd'hui** » n'est pas une horloge du serveur : c'est la date locale de l'appelant, calculée par le navigateur (fuseau
du navigateur) et envoyée dans le paramètre de requête facultatif `today` (`yyyy-MM-dd`) des opérations qui calculent un
statut, une échéance ou la règle « pas dans le futur ». Côté API, `IBusinessDate` (une seule valeur par requête, lue par
`RequestBusinessDate`) la fournit au `MaintenanceCalculatorService` ; absente, c'est la date UTC du `TimeProvider` (clé API,
MCP — argument `today` des outils —, tâches planifiées, graine de la démo). Une valeur illisible ou à plus de 2 jours de la
date UTC du serveur est refusée (400 `validation_failed`). Aucune conversion de fuseau n'existe plus, ni côté API ni côté
frontend (`ClientDate`).

**Seul le backend calcule les dates d'échéance** (#479, `docs/architecture/adr-004-backend-computes-due-dates.md`) : échéance,
statut R1, fenêtre « à faire », grille « À date fixe » et ancrage n'ont qu'une implémentation, `MaintenanceSchedule` et
`MaintenanceCalculatorService`. Le frontend n'affiche que ce que l'API renvoie (`nextDueDate`, `status`, `maintenanceNextDueDate`) et
n'en met en forme que le libellé (« dans 5 j », « octobre 2027 », couleurs). **Le backend seul décide des états, des ordres et des
nombres de jours ; le frontend formate et traduit** (#514) : il affiche les listes dans l'ordre reçu (aucun tri), le `status` reçu
(un libellé par état : `overdue`, `pending`, `up_to_date`, `to_fill`, `no_period`, `none` ; un état inconnu n'affiche aucun badge) et
`daysUntilDue` pour « aujourd'hui / dans n j / en retard de n j » (la date `nextDueDate` ne sert qu'au mois et à l'année au-delà de
60 jours). La page de démo publique, sans API, écrit ses états, jours et ordre en dur (`DemoData`, ADR-004 §4). Les aperçus « Prochaine échéance » des formulaires (M4,
P06) appellent `POST /maintenances/preview`, qui passe par le même chemin que la création : sans écriture, pas de règle copiée.

---

## API

Le contrat est [`openapi.yaml`](openapi.yaml), et il fait autorité : les DTOs et les bases de
contrôleurs en sont générés par NSwag (`nswag-dtos.json`, `nswag-controllers.json`). Toute liste
d'endpoints recopiée dans un document deviendrait fausse en silence — c'était le cas de celle qui
figurait ici, restée sur `/api/...` alors que l'API est versionnée `/api/v1/...`.

Chaîne de génération : `scripts/generate-api.sh` (et les cibles MSBuild `GenerateContracts` / `GenerateControllers`)
produit `src/HouseFlow.Application/Generated/Contracts.g.cs` et `src/HouseFlow.API/Generated/Controllers.g.cs`,
puis réécrit les `[EnumMember(Value = "x")]` de NSwag en `[JsonStringEnumMemberName("x")]` (System.Text.Json
ignore `EnumMember` et écrirait `Up_to_date` au lieu de `up_to_date`). Les fichiers générés sont **commités** :
l'image Docker de l'API n'embarque pas l'outil nswag et publie avec `SkipNswagGeneration=true`. Le job
`api-codegen-drift` de la CI régénère tout et échoue sur la moindre différence : le contrat et le code généré ne
peuvent pas diverger. Un contrôleur concret par base générée (`XxxController` pour `XxxControllerBase`) ; le contrôleur
hérite de la base, implémente chaque opération par `override` sans redéclarer verbe ni route, et répond avec les
types du contrat (mapping depuis les DTO des services dans `API/Mapping`).

**Front Blazor** (#553) : la chaîne `specs/openapi.yaml` → client et DTO du front est la même, avec sa propre
configuration (`nswag-web-client.json`) et sa sortie commitée `src/HouseFlow.Web/Api/Generated/ApiClient.g.cs`
(un client par tag OpenAPI, `HttpClient` injecté). Un champ renommé dans le contrat casse donc le build du front au
lieu d'un écran en production. Le front garde à la main ce qui n'est pas le contrat : la session et le refresh
(`AuthMessageHandler`, sur le `HttpClient` des clients générés), le retry, la conversion des erreurs HTTP en
`ApiException` (`ApiErrorMapper`) et les états d'affichage. Tous les tags sont branchés (compte, puis maison, #554) :
aucun DTO d'API n'est écrit à la main dans le front, les pages utilisent les types générés (enums du contrat, `Guid`,
`DateOnly`) et `Api/ContractValues.cs` fait le pont vers les valeurs du fil (classes CSS, clés de traduction).

---

## Modèle d'autorisation (RBAC)

Quatre rôles par maison. Chaque endpoint vérifie le rôle du membre avant d'autoriser
l'action ; un utilisateur non-membre reçoit 403. Les réponses API masquent les champs
coûts et prestataire pour les locataires.

| Action | Owner | Collaborator RW | Collaborator RO | Tenant |
|--------|:---:|:---:|:---:|:---:|
| Voir maison / appareils | ✅ | ✅ | ✅ | ✅ |
| Voir coûts / prestataires | ✅ | ✅ | ✅ | ❌ |
| Logger un entretien | ✅ | ✅ | ❌ | ⚙️ `canLogInterventions` |
| Créer type d'entretien | ✅ | ✅ | ❌ | ❌ |
| CRUD appareil | ✅ | ✅ | ❌ | ❌ |
| Modifier / supprimer maison | ✅ | ❌ | ❌ | ❌ |
| Inviter collaborateur | ✅ | ❌ | ❌ | ❌ |
| Inviter locataire | ✅ | ✅ | ❌ | ❌ |
| Gérer permissions membres | ✅ | ❌ | ❌ | ❌ |
| Retirer un membre | ✅ | ❌ | ❌ | ❌ |

`canLogInterventions` est un drapeau par locataire, activé par défaut, modifiable par le
seul propriétaire.

Implémentation : `HouseMemberService.RequireRoleAsync` (`src/HouseFlow.Application/Services/`),
masquage des coûts dans `MaintenanceService`, couverture dans
`tests/HouseFlow.IntegrationTests/Collaboration/RbacPermissionTests.cs`.

## Authentification OAuth 2.1 pour les clients MCP (Authorization Server embarqué)

L'API est aussi un **Authorization Server OAuth 2.1** (OpenIddict, stores EF Core dans `HouseFlowDbContext`),
pour que des clients MCP grand public (Claude) accèdent aux données d'un utilisateur **sans mot de passe ni
token longue durée**. Le serveur MCP lui-même (Resource Server, `/mcp`) est décrit dans la section suivante.

| Élément | Choix |
|---|---|
| Flux | Authorization code + **PKCE S256 obligatoire** ; refresh token avec rotation stricte (réutilisation refusée). Aucun autre grant. |
| Clients | Enregistrement dynamique `POST /connect/register` (RFC 7591), clients **publics** (pas de secret), redirect URIs `https://` ou loopback uniquement ; ou **Client ID Metadata Document** : `client_id` = URL https dont HouseFlow télécharge le document (voir ci-dessous). |
| Endpoints | `/connect/authorize`, `/connect/token`, `/connect/userinfo`, `/connect/revocation` ; métadonnées RFC 8414 `/.well-known/oauth-authorization-server` (et `/.well-known/openid-configuration`). |
| Scopes | `houses:read`, `houses:write` (+ `offline_access`, mécanisme interne des refresh tokens). |
| Durées | access token 15 min (chiffré, opaque pour le client), code 5 min, refresh token 30 jours, cookie de session OAuth 10 min. |
| Audience | `resource` RFC 8707 = URL du serveur MCP (`OAuth:Resources`, sinon `{host}/mcp`) ; un token OAuth n'est jamais accepté par l'API REST, et réciproquement. |
| Identification sur `/connect/authorize` | cookie de session dédié `oauthSession` (JWT HS256 à audience propre, `Path=/connect`, 10 min, effacé au login/logout/suppression) posé par `POST /api/v1/oauth/session` depuis le front connecté — le cookie de refresh existant (`/api/v1/auth`) n'est pas élargi. Un claim à usage unique « consentement à l'instant » est le seul moyen de sauter l'écran. |
| Consentement | écran Blazor `/oauth/consent` (nom du client, **hôte de redirection de la requête**, scopes cochables, « Autoriser » armé après un court délai) ; la décision est une autorisation permanente OpenIddict **liée à l'hôte consenti**, redemandée si le client veut un scope non accordé, un autre hôte, ou livre le code à un listener loopback (client natif, RFC 8252 §8.6) ; listée et révocable dans « Réglages › Applications connectées ». |
| Clés | signature HS512 et chiffrement A256KW **dérivées (HKDF) de `Jwt:Key`** — identiques sur toutes les répliques et après redémarrage, aucun secret supplémentaire ; une clé RSA éphémère ne sert qu'à satisfaire le contrôle de démarrage d'OpenIddict (aucun id_token n'est émis, un test d'intégration le prouve). Tourner `JWT__KEY` invalide aussi tous les jetons OAuth. |

Ce que OAuth ne couvre pas : une fois `houses:write` accordé, le client agit avec l'autorité de l'utilisateur
(injection de prompt côté LLM). Les scopes, la durée courte, la révocation et l'audit bornent le rayon d'action ;
`houses:write` reste refusable sur l'écran de consentement sans refuser la lecture.

Configuration (section `OAuth`, tout optionnel) : `WebBaseUrl` (défaut : première origine de `CORS__ORIGINS`),
`Issuer` et `Resources` (défaut : hôte de la requête — à fixer en production), durées. Implémentation :
`src/HouseFlow.API/OAuth/`, `Controllers/OAuthConnectController.cs`, `Controllers/OAuthController.cs`,
`src/HouseFlow.Application/OAuth/`, écrans `src/HouseFlow.Web/Features/OAuth/`, tests `tests/HouseFlow.IntegrationTests/OAuth/`.
### Client ID Metadata Documents (CIMD, issue #308)

Un `client_id` qui est une URL https (`https://claude.ai/.well-known/oauth-client-metadata`) rend l'**origine du
client vérifiable** : l'écran de consentement affiche l'hôte du `client_id` comme identité vérifiée au lieu de
l'avertissement anti-hameçonnage. Décisions durables :

- **Règle « même hôte »** : toute `redirect_uri` https du document doit être sur **exactement l'hôte du `client_id`**
  (port par défaut). Pas de liste des suffixes publics : ni dépendance ni liste à tenir à jour, ni cas limites
  (`github.io`, `azurewebsites.net`). Un client qui sépare ses hôtes garde le DCR. Les `redirect_uris` loopback
  restent admises (clients natifs) mais **sans badge** : tout programme local peut présenter un `client_id` public.
- **Grant types** : un document décrit le client, il ne s'adresse pas à HouseFlow. Les grant types que HouseFlow ne gère
  pas (`jwt-bearer` chez Claude, `device_code` chez VS Code) sont **ignorés** ; l'application ne reçoit que
  `authorization_code` et, s'il est déclaré, `refresh_token`. Le document n'est refusé que si `authorization_code`
  manque. Le DCR garde sa règle stricte (tout autre grant type est refusé).
- **Politique SSRF sortante** (`ClientMetadataDocumentFetcher`, seul endroit où HouseFlow télécharge une URL fournie
  par un appelant anonyme) : https, port 443, `ConnectCallback` qui résout le DNS, **refuse si une seule adresse n'est
  pas publique** (loopback, RFC 1918, link-local dont l'IMDS Azure, CGNAT, multicast, IPv6 locale, IPv4-mapped déballées,
  wireserver Azure `168.63.129.16`) puis se connecte à l'adresse vérifiée (le TLS valide toujours le nom d'hôte : pas de
  DNS rebinding) ; aucune redirection, aucun proxy ni cookie, pas de décompression, `200` + `application/json`, 16 Ko
  lus sans se fier à `Content-Length`, 5 s ; limite par IP appelante (10/min) et par URL (6/min), échec mémorisé 1 min.
  Les logs portent l'hôte et la raison, jamais le document.
- **Cache = la ligne `OpenIddictApplications`** (propriétés `cimd`, `cimd_fetched_at`, `cimd_expires_at`, aucune
  migration) : TTL = `Cache-Control: max-age` borné à [5 min, 1 h], 1 h par défaut, partagé par toutes les répliques.
  Rafraîchissement **uniquement sur `/connect/authorize`** ; en cas d'échec (réseau, statut, document invalide)
  l'autorisation est refusée, sans copie périmée. `/connect/token` ne télécharge jamais : un jeton ne dépend pas de la
  disponibilité d'un tiers. Un client CIMD est une application **partagée** (clé = URL) ; consentements et
  autorisations restent par utilisateur. Un document modifié met l'application à jour : une `redirect_uri` retirée est
  refusée dès l'`/authorize` suivant, les jetons déjà émis vivent jusqu'à leur révocation normale.
- Le handler OpenIddict `ClientMetadataDocumentHandler` s'exécute **avant** `Authentication.ValidateAuthentication` (qui exécute `ValidateClientId`) ; un refus est
  `invalid_client` affiché au navigateur, jamais une redirection vers une `redirect_uri` non validée.

## Serveur MCP (Resource Server, `/mcp`)

Le SDK officiel `ModelContextProtocol.AspNetCore` expose, dans `HouseFlow.API`, un serveur MCP en
**Streamable HTTP** (pas de stdio), sans état (`Stateless`) : chaque appel est authentifié.

| Élément | Choix |
|---|---|
| URL | `https://<api>/mcp` — à saisir comme « connecteur personnalisé » dans Claude (l'OAuth se découvre seul). |
| Authentification | tokens OAuth du serveur d'autorisation embarqué uniquement (schéma OpenIddict Validation, politique `McpRead`) ; le JWT de l'API REST et les clés d'API sont refusés (401), et inversement. |
| Découverte | `401` + `WWW-Authenticate: Bearer resource_metadata="…/.well-known/oauth-protected-resource"` ; métadonnées RFC 9728 (ressource, serveur d'autorisation, scopes, `header`), aussi sous `…/oauth-protected-resource/mcp`. |
| Contrôles | signature/expiration/révocation (OpenIddict), **audience** = ressource MCP, scope `houses:read` (403 sinon) ; chaque tool revérifie le scope qu'il exige (`houses:read` pour la lecture, `houses:write` pour l'écriture). |
| Tools de lecture | `list_houses`, `get_house`, `list_devices`, `get_device`, `list_interventions`, `list_due_dates` — ils appellent les services Application existants avec l'identité du token : **même contrôle d'accès par foyer que l'API REST**, un foyer inaccessible est indiscernable d'un foyer inexistant. |
| Tools d'écriture | Scope `houses:write`, jamais destructifs (**aucune suppression via MCP**), `readOnlyHint=false`, `destructiveHint=false`. `log_intervention` (crée une entrée à chaque appel) et `update_intervention` (idempotent) passent par `MaintenanceService` ; `create_device` (crée à chaque appel) et `update_device` (idempotent) par `DeviceService` : **mêmes règles que l'API REST** (accès au foyer et rôle éditeur, date non future, masquage des coûts). Entrées validées strictement côté tool (dates `yyyy-MM-dd`, coût 0–1 000 000, longueurs 200/2000, nom et type obligatoires) car les attributs de validation REST ne s'exécutent pas sur un appel direct. En modification, un argument omis = valeur inchangée (le tool relit la valeur courante avant d'appeler le service, qui remplace) ; chaîne vide = effacer notes, fournisseur, marque ou modèle. |
| Pagination | `limit` (1-50, défaut 25) / `offset` ; réponses `{ items, total, offset, hasMore }`. |
| Audit | une ligne `AuditLogs` par appel (`EntityType=McpTool`, `EntityId`=tool, `Action=McpCall`, utilisateur, horodatage, IP, user agent) — ni token, ni donnée renvoyée. |

Implémentation : `src/HouseFlow.API/Mcp/` ; tests `tests/HouseFlow.IntegrationTests/Mcp/`. En production, Terraform (`infrastructure/terraform/environment/apps.tf`, local `oauth_env`) fixe `OAuth__Issuer=https://api.houseflow.cloud` et `OAuth__Resources__0=https://api.houseflow.cloud/mcp` sur l'API de la seule instance permanente (valeurs publiques, hors Key Vault, 0 $). Les environnements de PR ne les portent pas : leurs métadonnées annoncent leur propre hôte (`api-<n>.pr.houseflow.cloud`).

### Deux serveurs MCP, un seul processus

L'API héberge **deux** serveurs MCP : un seul `AddMcpServer()` (même SDK, même conteneur, aucune ressource Azure en plus), dont l'identité
et les tools sont choisis **à chaque requête** d'après le chemin (`ConfigureSessionOptions`, mode stateless : appelé à chaque requête ;
`McpSetup.ConfigureServer`).

| | `/mcp` — « HouseFlow: my houses » | `/mcp-docs` — « HouseFlow API documentation (public, no user data) » |
|---|---|---|
| Nom annoncé | `houseflow` | `houseflow-api-docs` |
| Contenu | les données de l'utilisateur (maisons, appareils, interventions) : les 10 tools de `HouseFlowTools` | la documentation publique de l'API : 4 tools de `ApiDocsTools` (`list_operations`, `get_operation`, `search_documentation`, `get_authentication_guide`), tous en lecture seule |
| Accès | OAuth uniquement (`houses:read` / `houses:write`), 401 + métadonnées RFC 9728, ressource OAuth | **anonyme**, aucun identifiant accepté ; ni 401, ni ressource OAuth (`OAuth__Resources__*` inchangé) |
| Audit | une ligne `AuditLogs` par appel | aucune (pas d'utilisateur : `ApiDocsTools` n'a ni `McpCaller` ni `DbContext`) |
| Limite | limite globale (200/min par client) | `RateLimitPolicies.PublicDocs` : 60/min par client (IPv4 ou /64 IPv6, fenêtre en mémoire, aucune donnée personnelle conservée) ; au-delà : 429 `rate_limited` + `Retry-After` |

- **`/mcp-docs` est un chemin frère de `/mcp`, pas `/mcp/docs`** : le défi 401 et la ressource OAuth se déclenchent sur `StartsWithSegments("/mcp")`,
  un sous-chemin les aurait hérités. À conserver : aucune route `/mcp/...` ne doit servir de contenu public.
- **Même source que la page `/{locale}/developers/api`** (qui affiche le contrat public `houseflow-api.openapi.json` avec Scalar, #557) : `api-reference.json`, généré à chaque build depuis `specs/openapi.yaml` par
  `tools/HouseFlow.ApiDocs` (cible MSBuild `GenerateApiDocs` de `HouseFlow.API.csproj`, sortie sous `obj/`), embarqué dans l'assembly
  et chargé une fois au démarrage dans `ApiDocsCatalog` (singleton immuable). Aucune copie écrite à la main ; publier un changement de contrat
  = redéployer l'API (comme la page). Le filtre est celui du générateur : une opération qui refuse les clés d'API (`ApiKeyAuth` absent ou
  `x-houseflow-public: false`) n'est ni listée, ni cherchable, ni renvoyée par `get_operation`.
- **Aucun identifiant n'est utilisé** : un middleware (`UseHouseFlowMcpDocsAnonymous`), placé avant `UseAuthentication`, retire `Authorization`,
  `X-API-Key` et `Cookie` des requêtes `/mcp-docs` : une clé n'est pas validée (pas d'accès base, `LastUsedAt` inchangé), ni rattachée à la requête, ni journalisée.
- **Réponses bornées et lisibles par un agent** : `list_operations` et `search_documentation` paginent (`page` ≥ 1, `pageSize` 20 par défaut, 50 au plus, clampé ;
  `total`, `nextPage` nul à la fin) ; opération inconnue → erreur d'outil « Operation 'x' not found. Use list_operations or search_documentation… » (jamais un 500) ;
  recherche sans résultat → liste vide + `message`. Les descriptions des tools sont en anglais ; les résumés d'opération sont renvoyés en français et en anglais.


---

## Déploiement

### Local (développement)
```bash
dotnet run --project src/HouseFlow.AppHost
```
Lance : API (.NET) + Frontend (Blazor WASM) + PostgreSQL (Docker), orchestrés par .NET Aspire.

### Azure — la production et la preprod

Azure porte la **production** et la **preprod** (#350). Les previews de pull request tournent sur le homelab
(voir « Previews de PR sur le homelab »). La preprod est la version de `main` en cours de livraison, déployée
par `pipeline.yml` **à la demande** de BarbeRouss, dans le même run que la production ; il n'existe pas
d'environnement Azure par PR.

**Infrastructure :** Terraform (`infrastructure/terraform/`), une racine `environment/`
instanciée par un `name` et un jeu de variables dans `instances/` — complétée, pour le DNS, par
les racines `dns/` et `custom-domains/` (voir « DNS » ci-dessous). Un environnement possède tout
ce dont il dépend — son resource group, son VNet, son serveur PostgreSQL, son Container Apps
Environment, son identité :

```
rg-houseflow-prod      vnet · psql-houseflow-prod · cae · ca-api-prod · swa-prod · id-prod
rg-houseflow-preprod    la même chose (région et SKU de la prod), tag ttl + owner-run, sans bastion (#350)
rg-houseflow-shared-*  kv-houseflow · id-houseflow-cert-* · id-houseflow-dumps-writer · states · conteneur db-dumps
                        (-prod / -ephemeral selon la souscription)
```

La production est permanente. La preprod (un seul environnement à nom stable) n'existe que le temps d'une
livraison, et seulement si `preprod-approval` est approuvée : détruite une fois le run terminé côté prod
(TTL glissant de 4 h en filet).

**Données hors production :** une copie **pseudonymisée** de la prod de la nuit. Le job `dbtools dump`
de la production pseudonymise une copie de la base (tous les comptes sauf une allow-list), la vérifie, et
ne publie dans `db-dumps` qu'un dump sans donnée personnelle ; il est aujourd'hui restauré par les
previews du homelab (`preview.sh up`, lecture OIDC), puis l'API applique les migrations de la branche sur
ces données. Détail : `specs/infrastructure.md`, `dbtools/README.md`.

La production n'est pas un cas particulier du code : c'est l'instance dont l'échéance est vide, ce
dont découlent le verrou du resource group et le réplica d'API maintenu. Ces deux-là ne sont pas
des réglages mais des conséquences : en faire des variables rendrait représentable l'environnement à
la fois à échéance et verrouillé, c'est-à-dire un resource group promis à une destruction qu'il ne peut
pas subir. Un état qu'on ne peut pas écrire est un état qu'on ne peut pas atteindre par erreur.

C'est aussi ce qui rendra un changement d'infrastructure éprouvable avant la production (la preprod, #350) :
une montée de version majeure de PostgreSQL, un changement de SKU ou de subnet s'appliquera d'abord sur un
environnement dédié, plutôt que sur celui qui porte la production faute d'autre cible.

La production et les environnements non permanents (la preprod) vivent dans **deux souscriptions
distinctes**, du même tenant. Le seul lien est le certificat wildcard, lu depuis le Key Vault de production
par l'identité de certificat de la souscription jetable.

**Authentification CI/CD :**
- GitHub Actions → Azure : Workload Identity Federation (OIDC), une app registration par
  environnement GitHub qui accède à Azure (`prod` ; `preview`, souscription jetable : la preprod et son reaper)
- Azure → GHCR : PAT classique `read:packages`

**Workflows :**

```
merge main ──► build ──► apply-shared ──► certificat        pipeline.yml
                     ──► plan-prod       plan publié et archivé
                     ──► approbation     lecture du plan
                     ──► apply-prod      applique CE plan, pas un nouveau

PR ouverte/poussée ──► preview docker compose sur le homelab   preview.yml (voir plus bas)
push sur main      ──► staging (homelab, permanent)           staging.yml, à côté de la livraison (voir plus bas)
```

L'approbation arrive **après** le plan : un environnement créé depuis zéro prouve que le code produit
une infrastructure qui fonctionne, jamais que ce même code appliqué à l'état existant de la production
est inoffensif.

Les PR sont validées sur la preview du homelab. Sur `main`, le plan de production tourne toujours ; deux
approbations attendent alors en parallèle dans le même run : `prod-approval` (prod directe) et `preprod-approval`
(passer d'abord par la **preprod Azure**, #350 : la version de `main` qui s'apprête à partir en production, mêmes
images, même `terraform apply` que la production, région et SKU de la prod sans repli, puis `prod-approval` dans ce
même run). La production ne dépend jamais de la preprod ; aucune ressource Azure de preprod n'est créée sans
demande ; elle est détruite une fois le run terminé côté prod. Une erreur d'infrastructure n'est vue qu'après le
merge, et seulement si la preprod est demandée : décisions de BarbeRouss du 2026-11-25 (preprod depuis `main`) et du
2026-12-04 (à la demande), voir `docs/design/02-previews-homelab.md`.

**Protections :** rôle Azure custom `HouseFlow Deployer` plutôt que Contributor et sans droit
d'attribution de rôle, Azure Policy (allowlist de types + SKU PostgreSQL restreints), lock
`CanNotDelete` sur le resource group et la base de production, garde-fou `tf-plan-guard.sh`
contre la destruction des ressources critiques (CAE, PostgreSQL, Key Vault, VNet, identités).

Détail complet (souscriptions, RBAC, instances, flux de déploiement, bootstrap) :
[`specs/infrastructure.md`](infrastructure.md).

### Previews de PR sur le homelab

Décision de Julien du 2026-11-12 (issue #348) : chaque PR de ce dépôt est validée sur une **preview
docker compose** de la LXC `houseflow-preview` (arm64, homelab), pas sur Azure ; Azure ne garde que la
production et la preprod. Décision et compromis : [`docs/design/02-previews-homelab.md`](../docs/design/02-previews-homelab.md) ;
exploitation : [`deploy/preview/README.md`](../deploy/preview/README.md).

```
client ─HTTPS─▶ Traefik du homelab ─HTTP─▶ Traefik de la LXC ─▶ web   <n>.pr.houseflow.cloud
                TLS *.pr.houseflow.cloud    provider Docker       api   api-<n>.pr.houseflow.cloud
                geoblock-be                 réseau « previews »   postgres (réseau du projet seulement)

PR ouverte/poussée ─▶ preview.yml : resolve ─▶ build (hébergé arm64 → GHCR) ─▶ deploy (runner LXC) ─▶ report
PR fermée          ─▶ preview.yml : cleanup-preview (down) + cleanup-registry (label, versions GHCR)
horaire            ─▶ preview-reaper.yml : TTL glissant 7 jours, PR fermées, purge GHCR
```

- **Staging permanent (#411)** : `staging.yml` déploie chaque push sur `main` sur
  `https://staging.houseflow.cloud` (API `https://api-staging.houseflow.cloud`), même pile et même runner que
  les previews (projet compose `staging`, images `…:staging`), sans approbation ni ressource Azure. La base est
  recréée à chaque déploiement depuis le dump pseudonymisé de la nuit, puis les migrations de `main` s'appliquent.
  Jamais ramassée par le reaper ni par la fermeture d'une PR ; indépendante de `pipeline.yml` (la preprod Azure,
  `prod-approval` et la prod se comportent comme avant). Colonnes : PREVIEW (PR) / STAGING (`main`, permanent,
  homelab) / PREPROD (`main`, à la demande, Azure) / PROD (Azure). Voir `docs/design/02-previews-homelab.md`.
- **Build hors de la LXC** : les trois images `ghcr.io/barberouss/houseflow-preview-{api,web,dbtools}:pr-<n>`
  sont construites en `linux/arm64` natif sur `ubuntu-24.04-arm` ; la LXC ne fait que les tirer
  (`preview.sh up`), jamais de `docker build`.
- **Sécurité du runner** (dépôt public, runner persistant) : déclencheurs `pull_request` et
  `workflow_dispatch` seulement ; chaque job du runner conditionné à
  `head.repo.full_name == github.repository` et hors Dependabot ; droits minimaux, aucun secret du dépôt ;
  `scripts/ci/check-self-hosted-guard.sh` le vérifie en CI. Ces garde-fous protègent contre l'erreur d'un
  contributeur honnête (une PR de fork exécute le workflow de la PR) : la barrière contre un fork hostile est le
  réglage GitHub « Require approval for all outside collaborators ».
- **Pas de plafond** de previews (garde-fou : alerte `PreviewHostMemoryHigh`) ; **TTL** glissant de 7 jours depuis le
  dernier déploiement (`PREVIEW_TTL_HOURS`) ; suppression à la fermeture de la PR.
- **Données** : le dump pseudonymisé de la prod, lu en OIDC (`id-houseflow-dumps-reader`, environnement
  GitHub `preview-homelab`, sans secret), restauré une fois par preview ; PostgreSQL sans TLS sur le réseau
  interne du projet (la preprod et la prod gardent TLS + Entra).
- **Tests** inchangés : tous sur les runners hébergés de `pr.yml`. Pas d'E2E contre la preview (un runner
  hébergé ne passerait pas `geoblock-be`) : la validation de la preview est celle de product.

### DNS

**Domaine :** `houseflow.cloud`, chez OVH, piloté par Terraform (provider `ovh/ovh`). Chaque
environnement pose ses propres enregistrements, via le module `modules/ovh-dns-zone` : il n'y a
pas de stack DNS centrale qui devrait connaître à l'avance tous les hôtes. Les enregistrements
sont calculés par `environment`, écrits par la racine `dns`, puis liés côté Azure par la racine
`custom-domains` — trois states par environnement, pour que le verrou de la zone ne couvre que
les écritures OVH.

| Enregistrement | Cible |
|---|---|
| `www`, `api` | prod |
| `<n>.pr.houseflow.cloud`, `api-<n>.pr.houseflow.cloud` | la preview homelab de la PR `<n>` (hors Terraform et hors de ce wildcard) |
| preprod | `preprod`, `api-preprod` (#350, détruits avec l'environnement) |
| staging | `staging`, `api-staging` (#411, deux CNAME vers `traefik.internal.` posés à la main, hors Terraform ; certificat Let's Encrypt à deux noms sur le Traefik du homelab, pas le wildcard de prod) : le homelab, `staging` ≠ `preprod` (Azure) |

Un seul label sous `houseflow.cloud` (`api-preprod`, pas `api.preprod`) : le certificat wildcard
`*.houseflow.cloud` ne couvre qu'un niveau. La zone est le seul point de contention entre
environnements — seule la racine `dns` y écrit, sous le groupe de concurrence `ovh-dns-zone`, qui
sérialise ces écritures. Les credentials OVH ne sortent jamais de la CI. Le module ne gère
l'enregistrement racine (`""`) que pour un `A`, celui de l'apex (voir ci-dessous).

**Redirection apex → www (#217) :** `https://houseflow.cloud/…` aboutit sur `https://www.houseflow.cloud/…`
(`www` est l'hôte canonique). Le frontend est une Static Web App : un CNAME est impossible à l'apex
(RFC 1034), et son SKU Free n'offre l'apex qu'avec un A vers une IP régionale que `azurerm` n'expose
pas, sans réglage « hôte par défaut » pour rediriger plutôt que servir l'appli en double. L'apex est
donc un **second hostname de la Container App de l'API**, qui a déjà l'ingress, l'IP statique du CAE et
le certificat wildcard (son SAN couvre `houseflow.cloud`) — aucune ressource nouvelle, 0 $ :

- `environment` (variable `apex_redirect`, vraie en prod seulement) calcule deux enregistrements :
  `A @` vers `static_ip_address` du CAE et `TXT asuid` (validation du hostname), ajoutés à
  `dns_records`, et la sortie `apex_custom_domain` ; il pose aussi `ApexRedirect__Host` /
  `ApexRedirect__Target` sur la Container App. `dns` les écrit (le module accepte `subdomain = ""`
  pour un A seulement) et `custom-domains` lie l'apex avec le wildcard.
- L'API (`ApexRedirectMiddleware`, enregistré en tout premier, avant le rate limiter et CORS, et
  seulement si `ApexRedirect:Host` est configuré) répond **308** avec `Location` = `Target` + chemin +
  query à toute requête dont le `Host` est l'apex, méthode quelconque. La cible vient de la
  configuration, jamais de la requête. L'ingress du CAE a déjà redirigé `http` vers `https` sur le
  même hôte : deux sauts, jamais de repli en HTTP.
- Hors prod (`apex_redirect = false`, PR, tests), rien n'est enregistré : l'apex ne se valide pas sur un
  environnement de PR, seulement en prod par `curl`.

**Bascule, dans cet ordre** (la redirection web OVH est une fonctionnalité distincte de la zone DNS —
endpoint `/domain/zone/{zone}/redirection`, que le provider `ovh/ovh` n'expose pas et que le token OVH
de la CI ne doit jamais toucher) :

1. Fusion de la PR de #217 : le middleware part en prod, inactif ; `apex_redirect` reste `false`.
2. Une PR d'une ligne passe `apex_redirect = true` dans `instances/prod.tfvars`. Après le merge, relire
   le `plan-prod` de `main` : il ne doit montrer que des ajouts (`A @`, `TXT asuid`, hostname apex,
   `ApexRedirect__*`), aucune modification des enregistrements existants de l'apex (`MX`, SPF, `NS`).
3. **Julien, à la main, juste avant `approve-prod`** dans l'espace client OVH (Domaines → houseflow.cloud →
   Redirection) : supprimer la redirection web de l'apex, qui pose elle-même un A vers `213.186.33.5` et
   ne peut pas coexister avec celui de Terraform. L'apex est coupé entre cette suppression et la fin de
   l'apply : d'où le dernier moment. Si elle est oubliée, la création du `A @` échoue côté OVH (job `dns`
   en échec, rien de détruit) : supprimer la redirection puis relancer le job.
4. `approve-prod` : le pipeline écrit les enregistrements puis lie le hostname. Un retour arrière
   (`apex_redirect = false`) supprime des enregistrements DNS et demande `[dns-allow-destroy]`.

**Création/rotation des credentials API OVH :**
1. Générer un token sur https://api.ovh.com/createToken/ (token restreint, ANO-101), avec exactement ces règles d'accès :
   - `GET /domain/zone/houseflow.cloud/record` et `GET /domain/zone/houseflow.cloud/record/*`
   - `POST /domain/zone/houseflow.cloud/record`
   - `PUT /domain/zone/houseflow.cloud/record/*`
   - `DELETE /domain/zone/houseflow.cloud/record/*`
   - `POST /domain/zone/houseflow.cloud/refresh`

   Ce token n'a pas accès à `/redirection` : la redirection web de l'apex se supprime à la main (étape 3 ci-dessus).
2. Valider le Consumer Key via l'URL de confirmation renvoyée (connexion + 2FA)
3. Stocker `OVH_APPLICATION_SECRET` et `OVH_CONSUMER_KEY` en secrets GitHub du repo, `OVH_APPLICATION_KEY` en variable de repo
4. Pour une rotation : générer un nouveau token avec les mêmes règles, mettre à jour les 3 valeurs, révoquer l'ancien token dans l'espace client OVH

**Ancien domaine décommissionné :** la prod servait auparavant depuis `houseflow.rouss.be` / `api.houseflow.rouss.be` (sous-domaine de `rouss.be`, hors zone gérée par Terraform). Ces enregistrements DNS restent temporairement en place chez OVH, gérés manuellement, le temps de vérifier `houseflow.cloud` en conditions réelles — à supprimer manuellement une fois cette vérification faite.

### Certificat TLS

Certificat wildcard `*.houseflow.cloud` (+ SAN `houseflow.cloud`), Let's Encrypt, validation
DNS-01 contre la zone OVH (`lego`, compte ACME persisté dans Key Vault). Émis par le job
`certificate` de `pipeline.yml` (après l'infra partagée, sur cron mensuel, ou à la demande via
`force_certificate`) et stocké dans `kv-houseflow` (`wildcard-houseflow-cloud`).

Chaque Container Apps Environment référence ce certificat **directement dans Key Vault**
(ressource `azapi`, identité partagée `id-houseflow-cert-prod` ou `-ephemeral` selon la
souscription) plutôt que de l'importer localement :
une nouvelle version dans Key Vault est reprise automatiquement, sans redéploiement. Seuls les
hôtes d'API et l'apex (porté par la même Container App, #217) s'y lient — les Static Web Apps
émettent le leur par délégation CNAME, et ne consomment donc pas le quota Let's Encrypt.

Ce que le wildcard ne remplace pas : le TXT `asuid.<hôte>` reste exigé par Azure pour **chaque**
hostname custom (preuve de propriété, indépendante du certificat).

Détail (format PFX, idempotence, serveur ACME de staging) :
[`specs/infrastructure.md`](infrastructure.md).

---

### Journaux de l'API

Serilog écrit sur la console (asynchrone) : Azure Container Apps la transmet à **Log Analytics**, qui reste la référence de
diagnostic Azure (30 jours). **En production seulement**, une copie part aussi vers **PostHog Logs** (Cloud EU) par le sink
OTLP de Serilog, en lot et en asynchrone (#450, [ADR-002](../docs/architecture/adr-002-server-logs-posthog.md)) :

- L'export n'existe que si `PostHog__LogsEndpoint`, `PostHog__ProjectToken` (clé publique `phc_...`, pas un secret, la
  même que celle des événements MCP de #451) et `PostHog__Environment` sont posées sur la Container App de l'API.
  Terraform pose les deux premières ensemble avec `posthog_logs_enabled = true` (`instances/prod.tfvars`) si
  `posthog_project_token` est fourni (`TF_VAR_posthog_project_token` : étape
  `Plan` de `plan-prod` dans `pipeline.yml`, variable de dépôt `POSTHOG_KEY`). Preprod, previews, dev, E2E et tests n'exportent rien.
- Un PostHog absent, mal configuré ou injoignable ne bloque jamais le démarrage ni une requête : avertissement console
  (sans la clé) ou échec d'envoi tracé par `SelfLog` sur la console.
- Un filtre (`SensitivePropertyScrubber`) retire d'abord les propriétés à risque (e-mail, IP, jeton, mot de passe...) et
  remplace l'exception par son type et sa pile d'appels.
- **Couper l'export** : vider `PostHog__LogsEndpoint` sur la Container App (portail ou `az containerapp update`) crée une
  révision sans export, sans toucher au code ; le prochain `apply` remettrait la valeur, la coupure durable est
  `posthog_logs_enabled = false` dans `prod.tfvars`. La sortie console, donc Log Analytics, n'est jamais touchée.
- Coût : 0 (offre gratuite, 10 Go ingérés par mois, 14 jours de rétention ; à la limite l'ingestion s'arrête, sans facturation).

## Coûts estimés (MVP)

La production est la seule dépense Azure permanente ; les previews de PR tournent sur le homelab (pas de coût
Azure). La preprod (#350) ajoute un Flexible Server B1ms (≈ 13 €/mois s'il tournait en continu), un CAE en
consommation (scale-to-zero) et une Static Web App Free : un seul environnement, quelques heures par livraison,
moins de 5 €/mois en pratique, environ 13 €/mois au pire (une preprod jamais nettoyée, ce que le reaper empêche).

| Service | Coût |
|---------|------|
| Static Web App (SKU Free), VNet, identités, Key Vault | 0€ |
| Azure Container Apps (Consumption) — un réplica d'API maintenu en prod | négligeable |
| Azure PostgreSQL prod (B1ms, 32 Go) | ~15€/mois |
| Log Analytics prod (au Go ingéré) | ~1€/mois |
| **Total permanent** | **~16€/mois** |

---
