# Lessons Learned

Règles tirées de corrections passées, à relire en début de session. Format : la règle (impérative), puis `Pourquoi :`.
Une leçon tient en quelques lignes ; une procédure longue vit dans un script de `scripts/` ou dans la doc, pas ici.
Les règles appliquées à chaque tour sont dans [`CLAUDE.md`](../CLAUDE.md) (checklist avant push, API-first, PR + suivi CI,
issue auto-documentée, source de vérité unique des issues, worktrees parallèles, RGPD) : elles ne sont pas répétées ici.
Une nouvelle leçon va dans le thème qui lui correspond, sans date.

---

## CI, Git et GitHub Actions

### Tester en local ce qui va dans un Dockerfile ou un workflow
Valider `dotnet restore/build/publish` et vérifier avec `ls` que chaque fichier ou dossier référencé (`COPY`, chemins de workflow) existe.
Pourquoi : un chemin supposé existant fait échouer le build CI, et chaque essai coûte un push et plusieurs minutes.

### Construire en PR tout ce que le pipeline déploie
Toute image construite par `pipeline.yml` doit aussi l'être dans `pr.yml` (job `docker-images`, sans push, avec smoke test) ; l'image
`dbtools` n'y est pas encore. Lors d'une migration de stack, chercher par `grep` dans les workflows et dans Terraform les chemins et
variables de l'ancienne stack.
Pourquoi : la chaîne de déploiement n'était exercée qu'après le merge ; le pivot Next.js → Blazor avait laissé des références mortes
et tous les déploiements ont échoué pendant des semaines (#155).

### Mettre le propriétaire GHCR en minuscules
`OWNER=$(echo "$owner" | tr '[:upper:]' '[:lower:]')` avant tout `docker push ghcr.io/...` (voir `pipeline.yml`).
Pourquoi : GHCR refuse les majuscules et `github.repository_owner` en contient.

### Une PR en conflit n'a pas de CI : le silence des workflows est un symptôme
Quand aucun run n'apparaît sur un push, vérifier `mergeable_state` et `git merge-tree --write-tree HEAD origin/main` avant de regarder
la CI. Fusionner `origin/main` (jamais de rebase d'une branche partagée), régénérer le code d'API si `specs/openapi.yaml` a bougé des
deux côtés, vérifier `dotnet ef migrations has-pending-model-changes`, puis rejouer la checklist.
Pourquoi : les workflows `pull_request` tournent sur le commit de merge virtuel ; sans merge possible, rien ne démarre et rien n'est signalé.

### Après une résolution de conflit, comparer les inventaires, pas seulement le build
Pour un fichier de contrat ou de configuration, comparer avant/après (`git show <avant>:f | grep '^  /'` contre l'état fusionné) et
relire `git diff <base>...HEAD -- <fichier>`.
Pourquoi : trois fusions de `specs/openapi.yaml` ont fait disparaître cinq chemins RGPD sans qu'aucun test ne bronche (les contrôleurs
étaient écrits à la main, rien ne reliait le contrat aux routes).

### Après un merge qui touche `package.json`, `npm install` avant le premier build
`git diff --name-only` indique les `package.json`/lockfiles touchés ; `rm -rf node_modules && npm install` si un outil change de version
majeure. Après un merge qui bump une dépendance NuGet, purger `bin/` et `obj/` puis `dotnet restore --force` si un build échoue avec
un type introuvable (`ManagedError: Could not resolve type`, visible seulement dans la console du navigateur).
Pourquoi : `git merge` ne met pas à jour `node_modules` (ignoré) et un build incrémental peut garder une assembly NuGet périmée.

### Un workflow supprimé reste listé tant que des runs existent
Pour faire disparaître un workflow orphelin, supprimer ses runs (`gh api -X DELETE repos/<owner>/<repo>/actions/runs/<id>`).
Pourquoi : GitHub garde visible tout workflow qui a encore un run. Vérifier aussi que la stack Azure d'un POC est détruite avant de
supprimer son Terraform.

### Un groupe `concurrency` n'est pas une file d'attente sans `queue: max`
Pour sérialiser des jobs sans en perdre, `concurrency: { group: …, queue: max }` (jusqu'à 100 en attente, incompatible avec
`cancel-in-progress: true`), et garder le verrou le plus court possible. Pour un « cancelled », comparer l'heure d'annulation à celle
de création des runs du même groupe (`gh api …/runs/<id>/jobs`).
Pourquoi : par défaut (`queue: single`), un nouveau venu annule le job qui attend ; `cancel-in-progress: false` ne protège que le job en cours.
Avant d'affirmer qu'une limite d'outil est définitive, relire sa documentation à jour.

### Job sur runner auto-hébergé d'un dépôt public (`preview.yml`)
- Mettre la condition `github.event.pull_request.head.repo.full_name == github.repository` dans le `if:` de **chaque** job du runner.
  Elle protège d'une erreur honnête, pas d'un fork hostile (le workflow de la PR est celui du fork) : la barrière réelle est le réglage
  « Require approval for all outside collaborators » et l'absence de secret sur le runner. Ne jamais écrire qu'un fork « ne peut pas »
  atteindre le runner. Le lint est `scripts/ci/check-self-hosted-guard.sh`.
- `runner` n'existe pas dans `jobs.<id>.env` : poser `$RUNNER_TEMP` dans une étape (`GITHUB_ENV`). Le runner n'a pas `gh` (seulement
  `curl` + `jq`) : les appels API GitHub se font dans un job hébergé.
- `docker/build-push-action` avec `provenance: false` et `sbom: false`, sinon chaque version GHCR gagne un manifeste d'attestation sans
  tag que le reaper pourrait supprimer en cassant une image vivante.
- Une entrée `workflow_dispatch` est une chaîne libre : la valider une fois (`^[1-9][0-9]*$`), la passer par `env:` et lire `"$VAR"`,
  jamais `${{ … }}` dans un `run:` (injection de script).
- Bash : `IFS=$'\t' read` fusionne les tabulations consécutives et décale les champs vides ; utiliser `|`.

### docker compose : les clés d'une table `labels:` ne sont pas interpolées
Quand un nom de label doit contenir une variable (`traefik.http.routers.pr-${PR_NUMBER}-api.rule`), utiliser la forme liste
(`- "clé=valeur"`) et vérifier avec `docker compose config` (voir `deploy/preview/compose.yaml`).
Pourquoi : compose n'interpole que les valeurs ; avec une table, tous les projets partageraient des routeurs au nom littéral.

---

## Tests et E2E

### Un bug de comportement remonté par l'utilisateur reçoit un test E2E
Le test Playwright qui reproduit le scénario arrive dans le même commit que le correctif (navigation, redirections, UX).
Pourquoi : sans lui, la régression revient ; les tests unitaires ne voient pas le routage ni les parcours complets.

### Ne pas recompiler `HouseFlow.Web` pendant que le devserver le sert
Après un `dotnet build src/HouseFlow.Web` ou un changement de `.razor`/`.cs` du front, redémarrer le front (`scripts/dev-web.sh`) avant
l'E2E ; `scripts/verify-e2e.sh` redémarre l'API et le front lui-même. Pour diagnostiquer un boot WASM bloqué sur « Chargement… 0 % »,
ouvrir la page dans un Chromium headless et logger les réponses ≥ 400 (`page.on('response')`), et sonder « comme un navigateur »
(avec `Accept-Encoding: gzip`, en validant le contenu et pas seulement le code HTTP), avant d'accuser la charge de la machine.
Pourquoi : le build remplace les assets `_framework` fingerprintés sous le devserver (404 sur le runtime,
`appsettings.json` vide en gzip) ; un `curl` nu ne voit rien. Ne jamais éditer un script bash pendant qu'il s'exécute.

### Un process lancé en arrière-plan redirige ses flux hors de l'enveloppe
`setsid bash -c "…" > log 2>&1 < /dev/null &` (redirections à l'extérieur du `bash -c`, voir `scripts/dev-api.sh`). Si une commande
« bloque » alors que son travail est fini, regarder `ls -l /proc/<pid>/fd/1` : un `pipe:[…]` hérité est le coupable.
Pourquoi : sinon le shell enveloppe garde le stdout de l'appelant et `verify-e2e.sh | tail` attend un EOF qui ne vient jamais.

### Les `pkill` vivent dans des fichiers de script
Ne jamais lancer `pkill -f "<motif>"` depuis un shell dont l'argv contient ce motif ; cibler un motif absent de la ligne de commande
(`HouseFlow.Web.dll`) et le mettre dans un script (`scripts/dev-*.sh`).
Pourquoi : l'argv de `bash -lc '…'` contient le texte du script, le `pkill` se tue lui-même (et `pkill -f HouseFlow.API` tue l'API des
autres worktrees).

### E2E de plusieurs worktrees en parallèle : un jeu de ports et une base par worktree
`API_PORT=5301 WEB_PORT=3301 DB_NAME=houseflow_x bash scripts/verify-e2e.sh` ; 5203/3000 restent à l'agent principal. Un seul process
`dotnet test` d'intégration ou `verify-e2e.sh` à la fois par base : les autres agents se limitent à `dotnet build` et aux tests
unitaires. Un worktree + un conteneur par agent (`scripts/feature-env.sh`), commit de la base commune d'abord.
Pourquoi : `IntegrationTestFixture` remet `houseflow_test` à zéro et l'API de test écoute sur :5203 ; deux conteneurs sur le même
dossier partagent `obj/`, `bin/`, `wwwroot/css/app.css` et `Generated/`. Figer le contrat API ↔ front avant de lancer les agents.

### `page.request` partage le cookie jar du navigateur
Pour préparer des données via l'API sans connecter le navigateur, utiliser la fixture `request` (ou `context.clearCookies()`) ; pour
le connecter, poser le cookie (`addRefreshCookie` dans `e2e/fixtures/auth.ts`). Dans un test qui compte les erreurs console, filtrer
par `msg.location().url` le 401 attendu du refresh plutôt qu'assouplir l'assertion.
Pourquoi : le cookie `refreshToken` posé par l'API atterrit dans le contexte navigateur et l'app démarre connectée.

### Playwright ne route pas la cible d'un 302
Pour une URL de retour de test (`redirect_uri` OAuth), démarrer un vrai serveur loopback sur un port éphémère
(`createServer().listen(0, '127.0.0.1')`, voir `e2e/tests/oauth-consent.spec.ts`).
Pourquoi : seule la première URL d'une chaîne de redirections passe par `page.route`, et Chromium refuse certains ports (`ERR_UNSAFE_PORT`).

### Les matchers E2E sur une route trop large captent les nouvelles routes
Viser `/devices/{id}/maintenances` par regex plutôt que `url().includes('/maintenances')`.
Pourquoi : une route ajoutée dessous (`POST /maintenances/preview`) est captée par le matcher large.

### Un échec massif et uniforme est un signal d'environnement, pas une régression
Même erreur sur des tests sans rapport avec le diff (timeouts HTTP à 100 s, échec en quelques ms, run qui ne sort plus rien) : vérifier
`nproc`/`free -h`, `docker info`, `docker ps -a` puis `docker logs <conteneur>` avant de chercher dans le code, et rejouer un
sous-ensemble en série (`--filter` et `-- xunit.parallelizeAssembly=false xunit.parallelizeTestCollections=false`). Lire le message :
« Refusing to reset the test database: POSTGRES_HOST is … » est une précondition d'environnement.
Pourquoi : xUnit lance une `WebApplicationFactory` par classe en parallèle (contention sur peu de cœurs) et une dépendance qui ne
démarre pas se manifeste en timeouts côté appelant. Sur la VM agents, l'intégration et l'E2E ne tournent pas en local (voir le SOUL).

### Un volume Docker nommé survit à un changement de version majeure de PostgreSQL
Après toute montée de l'image PostgreSQL, supprimer les volumes de l'AppHost :
`docker volume ls --format '{{.Name}}' | grep '^houseflow.apphost-' | xargs -r docker volume rm`.
Pourquoi : Aspire réutilise un volume **nommé** entre deux runs ; l'image 18 refuse de démarrer sur des données 17 (conteneur `Exited (1)`,
tests qui traînent sans message). Piège purement local, la CI part d'un disque vierge.

### Docker « présent mais malade » : lire `/tmp/dockerd.log`
Si `docker info` échoue après avoir relancé `dockerd`, lire `/tmp/dockerd.log` ; un `containerd` orphelin se tue avec
`pkill -x containerd; rm -f /run/containerd/containerd.sock /var/run/docker.pid`. Après un redémarrage de conteneur, comparer
`docker info | grep -i "https proxy"` à `$HTTPS_PROXY` et relancer `dockerd` s'ils diffèrent.
Pourquoi : un démon qui ne démarre pas écrit pourquoi ; `dockerd` fige le port du proxy sortant, qui change à chaque redémarrage.

### Client NSwag du front : deux réglages que seuls les tests d'erreur révèlent
Dans `Api/GeneratedClientSettings.cs` : `ReadResponseAsString = true` (sinon `GeneratedApiException.Response` reste vide sur une réponse
d'erreur déclarée et `code`/`retryAfter` sont perdus) et un convertisseur d'enum pour les enums utilisés comme élément de liste
(`List<OAuthScope>`). Garder des tests qui passent par le client avec un `HttpMessageHandler` factice (429, liste d'enums).
Pourquoi : NSwag pose le convertisseur sur les propriétés, pas sur les éléments de liste ; un test qui n'appelle que le mapper ne le voit pas.

---

## API et contrat

### Une valeur pouvant contenir `/` ne va jamais dans un segment de chemin
Un identifiant ou une URL externe (ex. `client_id` CIMD) va en paramètre de requête ou dans le corps, sans double encodage.
Pourquoi : l'ingress Azure Container Apps décode `%2F` avant Kestrel (404 en production) alors que `TestServer` passe.

### Retry API : jamais sur une requête non idempotente
Ne retenter automatiquement que GET, PUT, DELETE, HEAD, OPTIONS (voir `Api/RetryState.cs`) ; POST/PATCH : l'utilisateur décide, sauf
endpoint garanti idempotent (clé d'idempotence).
Pourquoi : un POST en timeout a pu être traité, retenter risque un doublon.

### Contrôler la dérive de tous les dossiers `Generated`
`git status --porcelain --untracked-files=all -- src | grep '/Generated/'`, pas un pathspec `src/*/Generated`.
Pourquoi : le front génère un niveau plus bas que le backend et le pathspec ne voit pas un dossier non suivi plus profond.

### Dans `specs/openapi.yaml`, une `description:` contenant « : » va entre guillemets
Pourquoi : sinon NSwag échoue sans message clair (« invalid mapping »). Après un changement du contrat, `dotnet tool restore`
(NSwag, `dotnet-tools.json`) avant le build.

---

## Blazor

### Services partagés entre composants et handlers HTTP : Singleton
`TokenStore`, `AuthenticationStateProvider`, `RedirectGuard` s'enregistrent en `AddSingleton` (voir `Program.cs`).
Pourquoi : `IHttpClientFactory` résout le `DelegatingHandler` dans un scope DI séparé ; en `Scoped`, le handler voit une autre instance
(requêtes sans `Authorization`, `NotifyChanged` qui n'atteint pas les abonnés).

### `Value="_champ"` sur un paramètre `string` passe la chaîne littérale
Écrire `Value="@_type"` pour lier un champ à un paramètre `string` d'un composant (`HfSelect`).
Pourquoi : Razor ne traite en expression que les paramètres non-string ; le trigger restait sur le placeholder alors que l'API recevait
la bonne valeur. Un E2E qui ne vérifie que le comportement ne voit pas ce bug (ni une icône absente) : asserter aussi l'affichage
(texte du trigger, `svg > path` non vide).

### Icônes : namespace `.Components` et ids Lucide canoniques
`@using BlazorBlueprint.Icons.Lucide.Components` (le `LucideIcon` du namespace racine est un no-op) et les noms Lucide exacts en
kebab-case (`triangle-alert`, `house`, `circle-alert`, `log-out`) ; en cas de doute, rendre une page de test et vérifier `svg > path`.

### Ne jamais conditionner le premier rendu à un aller-retour réseau
Ne restaurer la session (`/auth/refresh`) que si un indice non sensible de session existe (`localStorage`, voir `App.razor`) ; pendant
une attente réseau au démarrage, afficher le loader du splash (jamais un composant vide) et borner l'attente avec un
`CancellationToken`. Pour un « ça marche en local », chercher d'abord ce que l'environnement cible a de différent (scale-to-zero,
cross-site, Release) et le rejouer (`curl -w %{time_total}`).
Pourquoi : un visiteur sans session regardait une page blanche pendant les ~30 s de démarrage à froid de l'API de preview.

### Publier le client Blazor en standalone, puis l'overlayer sur l'hôte
Dans `src/HouseFlow.WebHost/Dockerfile` : `dotnet publish HouseFlow.Web` puis overlay de son `wwwroot`. Vérifier un publish dans un vrai
navigateur (attendre la disparition de `.hf-splash`), pas avec `curl`.
Pourquoi : seul le publish du projet WASM résout les placeholders de fingerprint (`importmap`, `blazor.webassembly#[.{fingerprint}].js`) ;
l'hôte seul sert un `index.html` qui ne boote jamais, avec des 200 HTTP trompeurs.

### Mesurer un libellé qui tient dans son segment avec la largeur du texte
`Range.selectNodeContents(...).getBoundingClientRect()` contre `clientWidth`, pas `scrollWidth`.
Pourquoi : `scrollWidth` ne voit que la moitié droite d'un texte centré qui déborde des deux côtés. Les classes Tailwind absentes des
sources ne sont pas dans `app.css` : une page de test statique doit utiliser le CSS construit après la modification.

---

## Authentification, sécurité et RGPD

### Un seul détenteur de la persistance de session : le cookie HttpOnly
L'access token vit en mémoire et se reconstruit au boot via `/auth/refresh` ; toute session longue vient avec rotation et détection de
réutilisation par famille (avec fenêtre de grâce pour les onglets concurrents).
Pourquoi : un JWT en `localStorage` est lisible par XSS et une « reconnexion forcée » ne protège rien si le secret reste sur disque ;
sans rotation, un cookie volé vaut toute la durée de session.

### Hacher un secret stocké : inventorier tous les chemins qui le relisent
Pas seulement ceux qui le comparent.
Pourquoi : la fenêtre de grâce renvoyait le jeton courant, impossible avec une base qui n'a plus que son empreinte.

### Modifier un mécanisme de sécurité : écrire d'abord le scénario d'attaque qu'il arrête
Vérifier que la nouvelle forme l'arrête encore ; un test vert ne prouve que le cas nominal.
Pourquoi : remplacer le jeton courant par un jeton frère indépendant supprimait la collision qui trahit le voleur (session parallèle
permanente et invisible). La grâce est bornée à un usage par jeton parent et le frère hérite de l'échéance qu'il double
(`AuthService`, `RotationGracePeriod`).

### Un horodatage qui fonde une décision destructrice est écrit par TOUS les chemins d'entrée
Lister les chemins qui devraient l'alimenter (purge, désactivation, facturation), pas seulement celui qui porte son nom. `LastLoginAt`
(purge à 3 ans) est aussi mis à jour par le refresh de session, avec un seuil de 24 h plutôt qu'une écriture par jeton (15 min), et par
`ExecuteUpdate` hors change tracker, la propriété étant exclue de l'intercepteur d'audit (`HouseFlowDbContext`).
Pourquoi : un compte actif chaque jour via le refresh aurait été purgé comme inactif ; une écriture par le tracker aurait créé une
entrée d'audit quotidienne par utilisateur.

### Après une fusion multi-agents, auditer l'invariant transversal
Lancer un audit indépendant contre une checklist externe et tester les invariants qui traversent les features (ex. `AuditLogs` sans
l'email après `DELETE /users/me`) ; poser le contexte d'audit avec l'identifiant dès qu'il est connu, avant le premier `SaveChanges`.
Pourquoi : chaque agent testait son périmètre ; les entrées d'audit d'inscription portaient `UserId = null`, échappaient à
l'anonymisation et l'email survivait un an.

### « J'accepte la politique de confidentialité » n'est pas un consentement Art. 7
Traitement nécessaire au service : case « J'accepte les CGU » (contrat, Art. 6(1)(b)) + mention d'information (Art. 13) ; case séparée
et optionnelle pour toute finalité facultative. Vérifier toute exigence juridique d'une issue auprès des sources primaires (CNIL, EDPB).
Pourquoi : l'EDPB (LD 05/2020) interdit le consentement groupé avec les CGU, et un consentement non refusable n'est pas libre.

### Un document qui décrit le code devient faux sans conflit ni erreur
Après toute fusion, relire les documents qui décrivent le système (registre `docs/gdpr/processing-register.md`, politique de
conservation, `SECURITY.md`, `PROJECT_KNOWLEDGE.md`) : chercher les fichiers supprimés ou renommés (`git diff --diff-filter=D
origin/main...HEAD`), grepper les noms de scripts disparus, vérifier les valeurs chiffrées (durée d'un cookie, une requête suffit).
Quand c'est possible, donner un test au document (un test verrouille l'égalité des deux constantes de version de politique).
Pourquoi : Git ne détecte que les conflits textuels ; un registre Art. 30 faux est un manquement, pas une coquille.

---

## EF Core et migrations

### Lire ce que le framework configure avant d'écrire une résilience maison
Transaction explicite rejouable : `CreateExecutionStrategy().ExecuteAsync(...)`, `await using` de la transaction sans rollback manuel,
`RetryLimitExceededException` quand les tentatives sont épuisées, `ChangeTracker.Clear()` en tête du délégué s'il relit des entités
modifiées par une tentative annulée, et aucun effet de bord hors base (mail, appel externe) dans un délégué rejouable (passer par un
job Hangfire après commit).
Pourquoi : Aspire et Npgsql gèrent déjà `EnableRetryOnFailure` et les erreurs transitoires (`40001`) ; une boucle de retry maison a
produit un bug par itération de test (#198).

### Renommer une entité : écrire la migration à la main
`dotnet ef migrations add` scaffolde `DropTable` + `CreateTable` (données perdues). Garder le snapshot généré, réécrire `Up`/`Down` avec
`RenameTable`, `RenameColumn`, `RenameIndex` et `ALTER TABLE … RENAME CONSTRAINT` (PK/FK ne suivent pas), puis vérifier sur un
PostgreSQL jetable avec des données et `dotnet ef migrations has-pending-model-changes`. `dotnet-ef` n'est pas installé sur la VM :
`dotnet tool install dotnet-ef --version 11.0.0 --tool-path <dir>`, avec `ConnectionStrings__houseflow` et `SkipNswagGeneration=true`.

### Changer le type d'une colonne : SQL explicite avec `USING`
`ALTER TABLE … TYPE date USING (col AT TIME ZONE 'UTC')::date` (et le `Down` symétrique), testé sur une base en `Pacific/Auckland`.
Un test de migration « jusqu'au niveau N » projette (`Select(x => new { … })`) les seules colonnes du niveau N.
Pourquoi : le `AlterColumn` scaffoldé n'a pas de `USING` : PostgreSQL convertit avec le fuseau de la session et un jour peut bouger ;
lire une entité avec le modèle le plus récent échoue dès qu'un type de colonne a changé.

### `dotnet ef migrations add` réécrit tout le snapshot (EF 11)
Écrire la migration, son `Designer.cs` (copie du précédent) et la ligne du snapshot à la main, dans le style existant.
Pourquoi : la commande reformate `HouseFlowDbContextModelSnapshot.cs` en entier (diff de ~900 lignes).

---

## Terraform et Azure

### Un state Terraform par périmètre déployé indépendamment
Les ressources partagées restent dans un state commun lu via `terraform_remote_state` ; ne jamais mettre deux environnements
déployés indépendamment dans le même state, ni N environnements éphémères avec `for_each`.
Pourquoi : un `apply` sur un state partagé mettait à jour la prod en contournant son approbation, et une PR supprimait l'environnement
d'une autre (ressources vues comme orphelines, lock global, `force-unlock` risqué).

### Découper la racine Terraform selon la frontière voulue, ne pas énumérer des `-target`
Une racine par verrou ou par cycle de vie, reliées par `terraform_remote_state` ; chaque job applique une racine entière. Vérifier une
option CLI avant de la promettre (`terraform <cmd> -help`).
Pourquoi : une liste de 19 `-target` dans un workflow est une seconde source de vérité qui dérive à chaque ressource ajoutée.

### Déplacer des ressources entre states : vérifier locks, outputs et locals dépendants
Pourquoi : un `azurerm_management_lock` référençait encore la ressource déplacée et le `plan` aurait échoué.

### Après un import, lire le `plan` : un `-/+` signale un mauvais identifiant
Importer `azurerm_storage_container` sous son ID ARM (`…/storageAccounts/<compte>/blobServices/default/containers/<nom>`), pas l'URL
blob (voir `docs/azure-setup-guide.md` § 12.5).
Pourquoi : avec azurerm 4.x l'URL importe sous `storage_account_name` et le plan suivant remplace le conteneur (perte du dump).

### Changer `identity_ids` d'un Container Apps Environment laisse l'ancienne identité attachée
Après l'apply, vérifier `az containerapp env show --query identity.userAssignedIdentities` et détacher l'ancienne
(`az containerapp env identity remove --user-assigned <id>`, extension `containerapp`) **avant** de supprimer l'identité.
Pourquoi : l'API traite `userAssignedIdentities` en PATCH fusionnant, sans drift visible dans le state ; une identité supprimée laisse
une référence morte.

### Nommer une ressource d'après son droit ou sa souscription, jamais par symétrie
`id-houseflow-dumps-writer` (prod) / `id-houseflow-dumps-reader` (souscription jetable), choisi dans le code selon la permanence.
Pourquoi : deux ressources de même nom dans deux souscriptions sont confondues par l'opérateur qui les manipule à la main.

### Un script d'opération unique vit hors dépôt
Ce qui se garde, ce sont les corrections de fond apprises en le jouant, reportées dans `docs/azure-setup-guide.md`.
Pourquoi : un script au dépôt doit être maintenu et testé.

### `az` sous Windows : parenthèses nues et chemins MSYS
Dans un script PowerShell, éviter les parenthèses nues dans `--query` (`length(@)`) : compter côté PowerShell avec `--query "[].id"`.
Depuis Git Bash, `MSYS_NO_PATHCONV=1` devant `az` quand un argument est un scope `/subscriptions/...`.
Pourquoi : `az.cmd` passe par cmd.exe qui traite `( ) & | < > ^` comme spéciaux, et MSYS réécrit `/subscriptions/...` en chemin Windows.

---

## Devcontainer, sessions web et diagnostic

### Épingler le devcontainer sur la version de runtime de la CI
`.devcontainer/Dockerfile` référence l'image SDK par digest, alignée sur le SDK de la CI.
Pourquoi : un devcontainer sur un SDK/runtime preview différent de la CI a produit un faux « problème réseau NuGet » pendant des
semaines (`NU1301 … RevocationStatusUnknown`) ; sur le runtime publié, le même code réseau passe.

### Un message d'erreur nomme un symptôme : réfuter l'explication plausible avant de corriger
Reproduire avec le composant le plus nu (un `HttpClient` nu, un callback de validation), et comparer les **runtimes** avant d'accuser
le réseau. Un correctif qui contourne (monter un cache NuGet pour éviter le réseau) signale qu'on n'a pas trouvé la cause.
Pourquoi : « NuGet exige la révocation TLS » tenait debout et était faux ; deux tests de trente secondes l'auraient démontée.

### Devcontainer derrière un proxy TLS intercepteur (session Claude Code web)
`scripts/feature-env.sh` dépose la CA du proxy dans le contexte de build (placeholder vide, donc no-op, sinon) et le Dockerfile
l'installe avant tout téléchargement HTTPS ; si l'hôte est root (`id -u` = 0), rester root dans le conteneur (`USERNAME=root`).
Pourquoi : le proxy re-termine le TLS avec une CA inconnue du conteneur de build, et renommer le compte root échoue. Détails dans
`.devcontainer/README.md`.

### En session web, la checklist tourne sur l'hôte, pas dans le devcontainer
`scripts/init-session.sh` (hook de session) installe .NET, Docker et PostgreSQL sur l'hôte : `export PATH=/usr/share/dotnet:$HOME/.dotnet/tools:$PATH`
(vérifier `which dotnet` dans les sous-shells), `127.0.0.1 postgres` dans `/etc/hosts`, `pg_ctlcluster 16 main start`, puis
`POSTGRES_HOST=postgres` (branche « sidecar » de l'AppHost, sans Docker). Quand Docker tourne et que le conteneur PostgreSQL est celui d'Aspire, laisser `POSTGRES_HOST` non défini.
Pourquoi : le marqueur `/tmp/houseflow-e2e-verified` de `verify-e2e.sh` doit être lu par le hook pre-push de l'hôte, et
`IntegrationTestFixture` n'accepte que `POSTGRES_HOST=postgres` (il fait un `DROP DATABASE`). Docker et PostgreSQL ne survivent pas à
un redémarrage du conteneur : relancer `scripts/init-session.sh` quand toute la suite échoue instantanément.

---

## Travail avec les issues et les spikes

### Séparer le besoin des moyens quand une dépendance a changé la topologie
Quand une issue est périmée par une autre PR, le besoin (stable, souvent dans « Contexte ») n'a pas changé : proposer la transposition
et ne bloquer que si le **besoin** est flou, en nommant la décision précise qui manque plutôt que la liste des écarts.
Pourquoi : prendre la lettre des critères (écrits pour une topologie disparue) pour l'intention a fait conclure à tort « ambigu » (#199).

### Avant une création en masse d'issues, cartographier par sujet
Faire la table de correspondance sujet par sujet (pas seulement par clé `US-XXX`) et la faire valider ; rattacher un recouvrement à
l'issue existante plutôt que créer un doublon. Après génération, relire le rendu et détecter les rubriques vides (`grep -c` sur les
cases à cocher).
Pourquoi : quatre US avaient déjà une issue sous un autre titre, et une trame appliquée mécaniquement produit des rubriques vides
qui laissent croire à une information perdue.

### Un spike se tranche avec le test le plus court
Décomposer le mécanisme en étapes et ne tester que celles réellement inconnues ; préférer un test que l'utilisateur lance en une
minute à une sonde CI à livrer. Une erreur du CLI n'est une conclusion que si elle vaut pour toutes les variantes d'entrée.
Pourquoi : prendre le critère d'acceptation pour la question du spike a fait chercher le mauvais problème (#253).
