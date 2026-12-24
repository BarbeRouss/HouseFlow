# Infrastructure HouseFlow — cible

Ce document décrit l'infrastructure Azure et le flux de déploiement (le QUOI). Il ne porte
aucun statut d'avancement. Domaine : `houseflow.cloud`. Région : `westeurope`. Préfixe : `houseflow`.

**Où tourne quoi.** Les previews de pull request tournent sur le **homelab** (docker compose sur la
LXC `houseflow-preview`, issue #348 : `docs/design/02-previews-homelab.md`, `deploy/preview/README.md`),
pas sur Azure. Azure porte la **production** et la **preprod** (#350) : la version de `main` qui s'apprête à
partir en production, déployée à la demande (avant ou sans la prod, même run) sous la forme « environnement complet et autonome » décrite
ci-dessous. Il n'existe pas d'environnement Azure par PR.

## Principes

1. **Un environnement possède tout ce dont il dépend** — son resource group, son réseau, son
   serveur PostgreSQL, son Container Apps Environment, son identité. Rien de ce qui peut être
   dupliqué n'est partagé. C'est ce qui rendra un changement d'infrastructure éprouvable avant la
   production : une montée de version majeure de PostgreSQL, un changement de SKU ou de subnet
   peut s'appliquer d'abord sur la preprod (#350, à la demande), jamais sur celui qui porte la production faute
   d'autre cible.
2. **La production n'est pas un cas particulier du code.** C'est l'instance de la racine
   Terraform dont l'échéance (`expires_at`) est vide : le verrou de la base et le réplica d'API
   maintenu s'en déduisent. Une instance à échéance (la preprod, #350) porte un tag `ttl`, pas de verrou,
   scale-to-zero et un job `dbtools restore`.
3. **Ce qui reste partagé n'est ni du compute ni de la donnée** : le certificat wildcard (Let's
   Encrypt plafonne les certificats identiques à 5 par semaine, donc un environnement ne
   peut pas émettre le sien), la zone DNS, le storage des states.
4. **Pas de `terraform_remote_state`** entre environnements : les références croisées passent par des
   data sources sur des noms fixes. Un service principal ne lit que ses propres states. (Exception
   assumée : `dns` et `custom-domains` lisent le state de l'`environment` de leur propre instance.)

## Les instances

```
 PRODUCTION (permanente)              PREPROD (depuis main, #350)
 ──────────────────────────           ────────────────────────────────────────
 rg-houseflow-prod                    rg-houseflow-preprod : même forme, même région
   vnet-houseflow-prod                et mêmes SKU (défauts de variables.tf), sans
   psql-houseflow-prod                 bastion, mode démo, tags ttl (4 h) et owner-run
   cae-houseflow-prod · log-houseflow-prod
   id-houseflow-prod · ca-bastion-prod
   ca-api-prod · swa-prod
   houseflow_prod
   www · api · apex (308 vers www)
   lock sur la base, aucun tag ttl

            ┌── PARTAGÉ — ni compute ni donnée ─────────────────┐
            │  kv-houseflow   certificat *.houseflow.cloud      │
            │                 + compte ACME                     │
            │  id-houseflow-cert-prod/-ephemeral  seule identité │
            │                 habilitée à lire le secret du cert │
            │  id-houseflow-dumps-writer / -reader  db-dumps    │
            │  st…tfstate     les states                        │
            │                 + conteneur db-dumps (le dump     │
            │                 pseudonymisé de la nuit)          │
            │  zone OVH       houseflow.cloud                   │
            └───────────────────────────────────────────────────┘
```

Chaque environnement a son propre VNet et aucun peering n'existe entre eux : deux instances
peuvent donc porter le même plan d'adressage (`10.0.0.0/16`, `snet-db` en `/28`, `snet-cae` en
`/23`) sans se gêner, et il n'y a pas de registre de plages à tenir.

Deux instances sont décrites :

| instance | échéance | lock (base) | bastion | charge API | hôtes DNS |
|---|---|---|---|---|---|
| `prod` | ∅ (permanente) | oui | oui | 1 réplica minimum | `www`, `api`, apex |
| `preprod` (à la demande) | 4 h glissantes | non | non | scale-to-zero | `preprod`, `api-preprod` |

Les colonnes « lock » et « charge API » ne sont pas des réglages : elles se déduisent de
l'échéance (`environment/main.tf`, locals). En faire des variables rendrait représentable l'environnement
à échéance **et** verrouillé, c'est-à-dire une base promise à une destruction qu'elle ne peut
pas subir. Un état qu'on ne peut pas écrire est un état qu'on ne peut pas atteindre par erreur.

De même, l'émetteur OAuth et la ressource MCP (`OAuth__Issuer`, `OAuth__Resources__0`, local `oauth_env` dans
`environment/apps.tf`) se déduisent de la permanence : fixés sur `https://<api_host>.<zone>` et
`https://<api_host>.<zone>/mcp` en prod, absents d'une instance non permanente.

Les jeux de variables sont versionnés dans `infrastructure/terraform/environment/instances/`
(`prod.tfvars`, `preprod.tfvars`) : ils décrivent des environnements, pas des secrets, et sans eux la
production ne serait pas reproductible.

## Souscriptions

La production et les environnements non permanents (la preprod, #350) vivent
dans des souscriptions distinctes ; la souscription « jetable » héberge aussi son storage de states et
l'identité de lecture des dumps. C'est une frontière qu'aucun tag mal posé ni aucun bug de filtre
ne peut franchir : le service principal de la souscription jetable n'a aucun rôle dans la souscription
de production.

Chaque souscription a son propre resource group partagé, nommé d'après elle —
`rg-houseflow-shared-prod` ou `rg-houseflow-shared-ephemeral` — portant son storage de states (les
noms de storage account sont uniques au niveau mondial) et ses identités partagées :
`id-houseflow-cert-prod`/`-ephemeral`, plus `id-houseflow-dumps-writer` côté production ou
`id-houseflow-dumps-reader` côté jetable. Aucun stack ne lit le state d'un autre, donc un storage
central ne rendrait service à personne.

Deux liens seulement entre les deux souscriptions, tous deux en lecture et dans le même sens. Le
certificat wildcard vit dans le Key Vault de la souscription de **production** ; l'identité de
certificat de la souscription jetable y reçoit `Key Vault Secrets User` sur le secret seul. Le
dump pseudonymisé vit dans le conteneur `db-dumps` de la production ; l'identité de dumps de la
souscription jetable y reçoit `Storage Blob Data Reader` sur ce conteneur seul. Les deux sont
attribués une fois au bootstrap. Le sens de la dépendance compte : le jetable lit le permanent,
jamais l'inverse.

## Identités et RBAC

Une identité propre par environnement, deux identités partagées par souscription, et **deux
attributions de rôle dans toute l'infrastructure** (plus leurs homologues jetables, posées au
bootstrap).

| identité | portée | rôle |
|---|---|---|
| `id-houseflow-<nom>` | resource group de l'environnement | administratrice Entra de **son** serveur PostgreSQL, et d'aucun autre. Aucun rôle RBAC Azure. |
| `id-houseflow-cert-prod` / `id-houseflow-cert-ephemeral` | resource group partagé de sa souscription (`rg-houseflow-shared-prod` / `-ephemeral`) | `Key Vault Secrets User` sur le secret du certificat. Attachée à chaque CAE pour sa référence Key Vault. |
| `id-houseflow-dumps-writer` / `id-houseflow-dumps-reader` | resource group partagé de la souscription de production / jetable | sur le conteneur `db-dumps` : `Storage Blob Data Contributor` / `Reader`. Attachée au job `dbtools` de chaque environnement. |
| service principal GitHub | souscription | `HouseFlow Deployer` |

C'est cette séparation qui rend un environnement créable sans droit d'attribution de
rôle. Si l'identité de l'environnement devait lire le Key Vault ou le dump, il faudrait lui
attribuer un rôle **à chaque création** — donc confier au service principal de déploiement le pouvoir de
distribuer des rôles, ce que `HouseFlow Deployer` n'accorde pas délibérément.

Le rôle `HouseFlow Deployer` est assignable au **scope souscription** (un environnement crée son
propre resource group) et porte
`resourceGroups/write` et `delete`. Détail dans `infrastructure/rbac/README.md`.

## PostgreSQL

Un serveur Flexible Server par environnement, `psql-houseflow-<nom>`, en accès privé
(`public_network_access_enabled = false`) dans le subnet délégué de son propre VNet, résolu par
une zone DNS privée locale à l'environnement.

Authentification **Entra ID uniquement**, pas de mot de passe. Deux administrateurs : l'utilisateur
humain (accès `psql` via le bastion, arrêté par défaut, démarré à la demande, arrêt automatique ≤ 1 h) et l'identité de l'environnement, qui est aussi le nom de son
rôle PostgreSQL.

La base applicative `houseflow_<nom>` est créée par Terraform. Il n'y a plus de création de base
en SQL par un job d'administration : c'était nécessaire quand plusieurs environnements se
partageaient un serveur, ce qui n'est plus le cas.

**Le nom du serveur est un label DNS globalement unique**, d'où la contrainte sur `name` : 1 à 20
caractères, minuscules, chiffres et tirets.

## Données de prod hors production

Un environnement non permanent démarre avec une copie **pseudonymisée** de la prod de la nuit : c'est
ce qui fait valider les migrations de la branche sur des données réalistes. La donnée personnelle ne
quitte jamais la production en clair. Ce dump est consommé par les **previews du
homelab** et par le staging (`preview.yml`, `staging.yml`, lecture OIDC avec `id-houseflow-dumps-reader`) ; la preprod
(#350) le restaure aussi à sa création (`job-dbtools-restore`).

```
prod     job-dbtools-dump      cron 02:00 UTC
         pg_dump → base de travail → pseudonymisation → vérification → db-dumps/latest.dump
homelab  preview.sh up         lit latest.dump (OIDC) → base de la preview ou du staging → migrations de la branche
preprod  job-dbtools-restore   lit latest.dump à la création → migrations de main
```

- **Pseudonymisation dans la production, avant publication.** Tous les comptes sont remplacés sauf
  une allow-list (`preserved_emails`, `instances/prod.tfvars`) ; un contrôle bloque la publication
  au moindre écart. Détail et procédures : `dbtools/README.md`.
- **Un seul job par instance Azure, déduit de la permanence** : `dump` sur la prod, `restore` sur une instance non
  permanente (la preprod, #350). Comme le verrou, ce n'est pas une variable.
- **Les droits viennent de la souscription**, pas du code : `id-houseflow-dumps-writer` ne peut écrire que
  côté production ; `id-houseflow-dumps-reader` ne peut que lire. Nul ne peut substituer le dump ni
  lire la base de prod.
- **Pas une sauvegarde** : un seul `latest.dump`, remplacé chaque nuit. La sauvegarde de la prod,
  c'est le PITR de son serveur.

## Frontend : Static Web App

Blazor WebAssembly est entièrement statique — aucun rendu côté serveur, donc aucun compute à
payer. Le frontend est servi par une Static Web App en SKU **Free** (0 $), là où une Container App
maintenait un réplica en permanence. Le `wwwroot` compilé est téléversé avec le jeton de
déploiement de la Static Web App.

La Static Web App émet elle-même son certificat par délégation CNAME : elle ne consomme pas le
wildcard, qui ne sert qu'à l'API.

## Certificat TLS

Le certificat `*.houseflow.cloud` (+ apex) est émis par Let's Encrypt en validation DNS-01 contre
la zone OVH, et importé dans `kv-houseflow`. Chaque Container Apps Environment le référence
**dans le Key Vault**, sans version : un renouvellement est repris sans redéploiement.

Le compte ACME est sauvegardé dans le Key Vault et réutilisé — Let's Encrypt limite les créations
de compte par IP, et les runners GitHub partagent les leurs.

Émission idempotente : le job ne réémet que si le certificat est absent, expire dans moins de 30
jours, ou a été émis par le serveur de staging. **La limite de 5 certificats identiques par
semaine est la contrainte structurante de toute l'architecture** — c'est elle qui interdit un
certificat par environnement et impose le Key Vault partagé.

## DNS (OVH, zone `houseflow.cloud`)

Chaque environnement pose ses propres enregistrements : il n'y a pas de stack DNS centrale qui
devrait connaître à l'avance tous les hôtes. (Les previews du homelab n'y écrivent pas : elles vivent
sous `*.pr.houseflow.cloud`, DNS et certificat posés à la main côté homelab, hors Terraform ; `staging` et `api-staging`
sont deux CNAME posés à la main vers le Traefik du homelab, `deploy/preview/README.md`.)

Convention : **un seul label sous la zone** (le wildcard ne couvre qu'un niveau), donc
`api-preprod` et non `api.preprod`. Pour chaque hôte d'API, un CNAME vers le FQDN par défaut de la
Container App et un TXT `asuid.<hôte>` portant l'ID de vérification du CAE, qu'Azure exige avant
d'accepter le hostname. Pour chaque frontend, un CNAME vers la Static Web App.

L'enregistrement racine (apex) n'est géré que pour la prod (`apex_redirect`) : un `A` vers l'IP statique du CAE et un
TXT `asuid`, l'API répondant 308 vers `www` (`specs/architecture.md`, « Redirection apex → www »). Aucune
redirection web OVH ne doit coexister avec lui.

TTL de 3600 s sur un environnement permanent, 60 s sur un environnement à échéance — qui se recrée avec
une nouvelle Static Web App, donc un nouvel hôte par défaut.

La zone est le seul point de contention entre environnements : tout ce qui y écrit par Terraform ou en CI
(`apply-prod-dns`, `preprod-dns` et `preprod-destroy`) partage le groupe de concurrence `ovh-dns-zone`, qui le sérialise ;
`reaper.yml` reste hors du groupe (il ne doit jamais attendre derrière une création de plusieurs minutes, et reprend au
passage suivant en cas de conflit), et le job `certificate` de `pipeline.yml` n'y pose qu'un TXT `_acme-challenge` éphémère. C'est pour que ce verrou ne couvre que les
écritures OVH, et pas le provisionnement Azure, que le déploiement d'un environnement est découpé en
trois racines appliquées dans l'ordre :

| Racine | Contenu | Verrou `ovh-dns-zone` |
|---|---|---|
| `environment` | tout Azure ; **calcule** les enregistrements (leurs cibles sont des attributs du CAE et de la Static Web App) | non |
| `dns` | **écrit** les enregistrements dans la zone OVH | oui — quelques secondes |
| `custom-domains` | attend la propagation (60 s), puis lie les domaines côté Azure (Container App avec le wildcard, Static Web App qui émet son certificat) | non |

L'ordre n'est pas négociable : les cibles DNS n'existent qu'après `environment`, et Azure ne lie un
domaine qu'une fois le DNS résolu publiquement. Un groupe de concurrence GitHub garde par défaut
(`queue: single`) au plus **un seul job en attente** : un troisième arrivant annule celui qui
attendait. Tant que le verrou couvrait un apply complet (~25 min à la création), les déploiements
poussés pendant ce temps finissaient annulés (#233, #235, #237, #163). Le groupe `ovh-dns-zone`
porte désormais `queue: max` (#252) : une vraie file, jusqu'à 100 jobs en attente, exécutés dans
l'ordre sans annulation — incompatible avec `cancel-in-progress: true`, jamais utilisé sur ces
jobs. Le verrou reste court par ailleurs, la file n'ayant d'intérêt que si l'attente elle-même
reste raisonnable.

## Sondes de santé de l'API

Trois routes anonymes, en texte brut (`Healthy` / `Unhealthy`), sans détail (#595) :

| Route | Contrôle | Qui l'appelle |
|---|---|---|
| `/alive` | aucun : 200 tant que le processus répond | sondes `liveness_probe` et `startup_probe` de Container Apps (`apps.tf`) |
| `/health` | la base de données | sonde externe, pipeline |
| `/health/jobs` | fraîcheur de la dernière purge RGPD entièrement réussie (moins de 36 h) ; toujours 200 hors production, où Hangfire est désactivé | sonde externe |

Une panne des tâches de fond ne redémarre jamais l'API (l'API de prod n'a qu'un réplica : un redémarrage est une coupure
pour les utilisateurs) : elle se signale par `/health/jobs`, et se traite à la main. Voir
`docs/architecture/adr-006-background-jobs-health.md` et `docs/operations/hangfire-alert.md`.

## Racines Terraform

```
infrastructure/terraform/
  environment/          un environnement complet et autonome (Azure)
    instances/          prod.tfvars, preprod.tfvars
  dns/                  ses enregistrements dans la zone OVH (seule racine avec le provider `ovh/ovh`)
  custom-domains/       ses domaines personnalisés côté Azure
  shared/               Key Vault, identités du certificat et des dumps, conteneur db-dumps
  modules/ovh-dns-zone/ le module des enregistrements, appelé par `dns/`
```

`environment`, `dns` et `custom-domains` sont instanciées par `name` (`prod`, `preprod`), chacune avec son state
(`environment-<nom>.tfstate`, `dns-<nom>.tfstate`, `custom-domains-<nom>.tfstate`) et le storage
account passé en `-backend-config`. `dns` et `custom-domains` ne prennent que `name` et ce storage
account : elles lisent tout le reste dans le state d'`environment` (`terraform_remote_state`).

`shared` ne contient plus ni serveur PostgreSQL, ni VNet, ni identités d'environnement. Son
resource group et son storage account sont créés au bootstrap, hors Terraform : le backend doit
exister avant le premier apply.

## Flux de déploiement

```
 merge main ──► build ──► apply-shared ──► certificat     pipeline.yml
                      ──► plan-prod       plan publié dans le résumé + artefact
                      ──► approbation     lecture du plan
                      ──► apply-prod      applique CE plan, pas un nouveau
                      ──► apply-prod-dns ──► apply-prod-custom-domains

 02:00 UTC ────► dump pseudonymisé de la prod             job-dbtools-dump

 PR ouverte/poussée ──► preview docker compose sur le homelab   preview.yml (pas d'Azure)
 PR fermée ─────────► down + purge GHCR · filet : TTL           preview.yml · preview-reaper.yml
 push sur main ───────► staging docker compose sur le homelab   staging.yml (pas d'Azure)
```

La preprod (#350) est un étage du même `pipeline.yml`, en parallèle du plan :

```
 build ──► preprod-infra ──► preprod-dns ──► preprod-deploy ──► (avec plan-prod) approbation
                                                          preprod-destroy ──► preprod-verify-cleanup
                                          (après apply-prod, ou approbation refusée / périmée)
 toutes les heures ──► reaper.yml : preprod orpheline (tag ttl expiré)
```

**L'approbation arrive après le plan, et c'est l'essentiel.** Un environnement créé depuis zéro
prouve que le code produit une infrastructure qui fonctionne, jamais que ce même code appliqué à
l'état existant de la production est inoffensif. Un `replace` du serveur PostgreSQL n'apparaît que
dans un plan contre la prod. L'apply consomme le fichier de plan approuvé : si l'état a bougé
entre-temps, Terraform refuse plutôt que d'appliquer autre chose que ce qui a été lu.

`apply-shared` n'est pas derrière l'approbation — il doit tourner avant pour que le plan de prod
soit calculable — mais son garde-fou (`scripts/ci/tf-plan-guard.sh`) rejette toute destruction de
ressource protégée.

**La preprod (#350), à la demande.** Décisions de BarbeRouss du 2026-11-25 (option C : depuis `main`) et du
2026-12-04 (à la demande ; raison et contrepartie dans `docs/design/02-previews-homelab.md`). Le plan de
production tourne toujours. Ensuite **deux approbations attendent en parallèle dans le même run** : `prod-approval`
(`approve-prod`) et `preprod-approval` (`approve-preprod`). Prod directe : approuver `prod-approval`, rejeter
`preprod-approval`. Preprod d'abord : approuver `preprod-approval` seul, puis `prod-approval` dans le même run une
fois la preprod vérifiée. La version de `main` en cours de livraison est alors déployée sur la topologie de
production, dans la souscription jetable : jobs `preprod-infra` → `preprod-dns` → `preprod-deploy` (environnement
GitHub `preview`, mêmes trois racines que la prod : `environment`, `dns` sous le verrou `ovh-dns-zone`,
`custom-domains`). `approve-prod` et `apply-prod` ne dépendent d'aucun job preprod : la prod n'est jamais bloquée,
même par une preprod en échec. Aucune ressource ni connexion Azure `preview` sans `preprod-approval`. Rien de tout
cela quand le run ne livre rien (`build` sauté : cron du certificat, push de documentation seule).

L'environnement GitHub `preprod-approval` (reviewer requis : BarbeRouss, branche `main` seule, aucun secret : l'OIDC
reste sur `preview`) est à créer une fois dans Settings > Environments ; sans lui, GitHub le crée sans reviewer et
la preprod partirait sans approbation.

- **Un seul environnement, à nom stable** (`rg-houseflow-preprod`, hôtes `preprod` et `api-preprod`), construit avec
  les images du job `build` du même run (jamais `latest`). Reprise d'un environnement vivant ou création depuis zéro ;
  échéance glissante de 4 h (tag `ttl`), dump pseudonymisé restauré, fumée (`/alive`, frontend servi avec la bonne
  `ApiBaseUrl`).
- **Sans repli** de région ou de SKU : un refus de capacité est une erreur explicite (« capacité Azure indisponible
  pour la preprod, relancer plus tard »), sans effet sur la prod, qui reste approuvable.
- **Plafond** de 2 Container Apps Environments dans la région (`MAX_PREPROD_ENVS`, ceux en suppression comptent), sauf
  si la preprod existe déjà.
- **Propriété** : le tag `owner-run` (variable Terraform `owner_run`, jamais posé en production) désigne le run qui
  détient la preprod ; `scripts/ci/preprod-owner.sh` le pose à la reprise et le vérifie avant le DNS, le déploiement
  et la destruction. Un run périmé ne détruit pas la preprod d'un run plus récent.
- **Destruction** : `preprod-destroy` (`destroy-environment.sh` : enregistrements OVH, puis `az group delete`, puis blobs
  de state) une fois le run terminé côté prod (prod appliquée, échouée, rejetée ou périmée) et seulement si la preprod a été
  créée, puis `preprod-verify-cleanup` (`sweep-managed-rg.sh` : attend la suppression et
  supprime le resource group `ME_cae-…` s'il subsiste). La prod n'attend pas. Filet : `reaper.yml` (toutes les heures,
  souscription jetable seulement, tag `ttl` expiré ; jamais la production, jamais les previews du homelab).
- Une erreur d'infrastructure n'est vue qu'après le merge, et seulement si la preprod est demandée ; une preprod encore vivante qu'on
  reprend ne prouve pas la création depuis zéro (éprouvée dès qu'elle a expiré).

## Bootstrap (manuel, une fois — détail dans `docs/azure-setup-guide.md`)

1. Deux souscriptions : production et environnements jetables.
2. Dans chacune, un resource group partagé nommé d'après elle (`rg-houseflow-shared-prod` ou
   `rg-houseflow-shared-ephemeral`), un storage account de states (nom globalement unique) et son
   conteneur `tfstate`. Ils doivent préexister à tout apply.
3. Rôles custom déployés et assignés : `HouseFlow Deployer` au scope souscription.
4. App registrations GitHub + federated credentials — **la casse du `subject` est significative**
   (`repo:BarbeRouss/HouseFlow:environment:prod`).
5. `id-houseflow-cert-prod`/`id-houseflow-cert-ephemeral` dans chaque souscription, et pour celle
   des jetables, `Key Vault Secrets User` sur le secret du certificat dans le Key Vault de
   production (attribution inter-souscriptions, faite une fois).
6. Environnements GitHub `prod`, `prod-approval` (required reviewers), `preprod-approval` (required reviewer,
   branche `main`), `preview-homelab` (previews et staging du homelab, `deploy/preview/README.md`), `staging` et
   `preview` (souscription jetable : la preprod et le reaper, #350). Noms référencés par les workflows (jamais de
   valeur dans le dépôt ; leur portée, dépôt ou environnement, se règle dans GitHub) : secrets `AZURE_CLIENT_ID`,
   `AZURE_SUBSCRIPTION_ID`, `AZURE_TENANT_ID`, `JWT_KEY`, `BASTION_SSH_PUBLIC_KEY`, `GHCR_PAT`,
   `ENTRA_ADMIN_OBJECT_ID`, `ENTRA_ADMIN_NAME`, `OVH_APPLICATION_SECRET`, `OVH_CONSUMER_KEY` ; variables
   `OVH_APPLICATION_KEY`, `LETSENCRYPT_EMAIL`, `KEY_VAULT_NAME`, `POSTHOG_KEY`, et pour `preview-homelab`
   `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`, `DUMPS_READER_CLIENT_ID` (`PREVIEW_TTL_HOURS`, facultative).
   Les noms des storage accounts de states sont des constantes des workflows, pas des variables.
7. Avant un premier apply après une suppression : `az keyvault purge --name kv-houseflow`
   (soft-delete de 7 jours) — ou mieux, `az keyvault recover`, qui rend le vault **et** son
   certificat sans consommer le quota Let's Encrypt.
