# Previews de PR sur le homelab, preprod sur Azure

> **Statut : décidé par Julien le 2026-11-12.** Conception et suivi : issue #348 (sous-issues #351, #352, #350, #353).
> Exploitation au quotidien : [`deploy/preview/README.md`](../../deploy/preview/README.md). Vue d'ensemble : `specs/architecture.md`.

## Contexte

Depuis le 2026-11-10, aucune preview Azure ne se crée (`SkuNotAvailable`, `RegionalAllocationFailed`,
`MaxNumberOfRegionalEnvironmentsInSubExceeded`) : plus aucune PR ne peut être validée par product. Chaque preview
Azure paie en plus un Flexible Server, un CAE, une Static Web App et des logs.

## Décision

| | PREVIEW (toute PR du dépôt, hors Dependabot) | STAGING (`main`, permanent, #411) | PREPROD (`main`, à la demande) | PROD |
|---|---|---|---|---|
| Où | LXC `houseflow-preview` (arm64, 6 Gio, VLAN 150) | la même LXC | souscription Azure jetable — **livrée (#350)** | Azure |
| Pile | projet compose `pr-<n>` : web, api, postgres, restore du dump | projet compose `staging`, même pile | topologie de prod, un seul environnement | inchangée |
| Noms | `<n>.pr.houseflow.cloud`, `api-<n>.pr.houseflow.cloud` | `staging.houseflow.cloud`, `api-staging.houseflow.cloud` | `preprod.houseflow.cloud`, `api-preprod.houseflow.cloud` | inchangés |
| Déclencheur | PR ouverte / poussée | chaque push sur `main`, sans approbation (`staging.yml`) | approbation `preprod-approval` | approbation `prod-approval` |
| Données | dump pseudonymisé, restauré une fois | dump pseudonymisé **recréé à chaque déploiement**, puis migrations de `main` | dump pseudonymisé, topologie de prod | production |
| Fin | `down` à la fermeture + TTL 7 jours | jamais (remplacée au déploiement suivant) | destruction en fin de run + TTL 4 h | — |
| Plafond | aucun (alerte mémoire `PreviewHostMemoryHigh`) | une pile de plus en permanence (≈ 240 Mio au repos) | 2 CAE (orphelin ou suppression en cours) | — |

**État au 2026-11-25.** Le code des previews Azure a été retiré (#353) : plus aucune PR ne crée de ressource Azure.
La preprod (#350) a été reconstruite depuis l'historique git (`git show ebd2f6f^:<chemin>`), mais sous une autre
forme que l'ancienne preview par PR : voir la section suivante.

## Staging : `main` en permanence sur le homelab (#411)

Staging est l'environnement où product valide la version exacte de `main` qui s'apprête à partir en production,
**sans attendre ni payer Azure**. La preprod Azure ne sert plus qu'à éprouver ce qui est propre à Azure. Pour une
même version de `main`, BarbeRouss valide sur staging (et/ou lance la preprod), puis approuve `prod-approval`
dans le même run : aucun second pipeline.

- **Réutilise la pile des previews** : `preview.sh up --reset staging <dump>` avec l'identifiant `staging` au lieu
  d'un numéro (projet compose `staging`, images `houseflow-preview-*:staging`, hôtes `staging.houseflow.cloud` et
  `api-staging.houseflow.cloud`, un seul niveau sous la zone comme `preprod` / `api-preprod` ; `preview.sh` utilise
  la zone `houseflow.cloud` — réglage `STAGING_DOMAIN` — pour `staging` et `pr.houseflow.cloud` pour les numéros de
  PR ; aucune ressource Azure, aucun coût). « staging » ne peut pas entrer en collision avec un numéro de PR.
- **`staging` ≠ `preprod`** : `staging` est l'environnement du homelab (suit `main`, permanent, gratuit) ; `preprod`
  est celui d'Azure (à la demande, topologie de production).
- **Prérequis hors dépôt (BarbeRouss, une fois, sans coût)** : le wildcard `*.pr.houseflow.cloud` ne couvre pas ces
  noms. (1) OVH, zone `houseflow.cloud` : deux CNAME `staging` et `api-staging` vers `traefik.internal.` (comme
  `*.pr` ; la zone n'est pas gérée de façon exhaustive par Terraform, pas de dérive de plan). (2) Traefik du
  homelab : un certificat Let's Encrypt (DNS-01) pour ces deux noms — pas le wildcard `*.houseflow.cloud`, qui est
  celui de la production — et la même route que les previews (`geoblock-be`, vers le Traefik de la LXC). Le
  déploiement et `verify.sh` passent par le Traefik de la LXC (en-tête `Host`) : ils réussissent sans ces deux
  actions, mais `https://staging.houseflow.cloud` ne répond pas à l'extérieur tant qu'elles manquent.
- **Ancien nom** : staging s'appelait « recette » (#411, PR #412). Le premier déploiement détruit l'ancienne pile
  (`preview.sh down recette`, étape temporaire `LEGACY(#411)` à retirer avec #413).
- **Workflow dédié** `.github/workflows/staging.yml` (`push` sur `main` + `workflow_dispatch`), pas une étape de
  `pipeline.yml` : aucun `needs` commun avec `plan-prod`, `preprod-approval`, `prod-approval`. Un échec ou une
  indisponibilité de staging (LXC arrêtée, build ARM en échec) n'arrête ni la preprod ni la production, et un
  refus ou une attente d'approbation n'arrête pas staging.
- **Un push plus récent remplace le déploiement en cours** (`concurrency: staging`, `cancel-in-progress`) : annuler
  un `up` est sans risque, la restauration est une transaction et le run suivant redéploie tout.
- **Données** : à chaque déploiement, la base est recréée depuis `db-dumps/latest.dump` (le dump pseudonymisé de la
  nuit, 24 h au plus), puis les migrations de `main` sont appliquées dessus : staging éprouve aussi les migrations
  sur des données de type production. Ce qui a été saisi pendant une session sur staging est perdu au déploiement suivant. Mode
  démo actif, comme les previews. Dump absent ou vide : `--reset` échoue **avant** tout arrêt (script) et
  `dbtools restore` échoue si `FORCE=true` sans dump ; la restauration (`clear` + `restore` + marqueur) est une
  seule transaction, un dump illisible laisse l'ancienne base. Pas de repli silencieux sur des données vides.
- **Visibilité** : l'environnement GitHub `staging` (job `report`) montre le dernier déploiement (commit, statut,
  lien) ; le résumé du run donne l'adresse, le commit, la PR fusionnée et la date du dump. Le job `report` échoue si
  le déploiement a échoué : jamais de faux « vert » sur staging hors service. `scripts/preview/verify.sh`
  (partagé avec les previews) contrôle front, API, `appsettings.json` et le CORS du front vers l'API.
- **Cycle de vie** : permanent. Son état (`$PREVIEW_ROOT/staging/`) et son projet ne sont pas sous `pr-*` : ni
  `preview.sh reap`, ni `preview-reaper.yml`, ni la fermeture d'une PR ne peuvent la voir ; `preview.sh ls` la
  distingue (`staging … (permanent)`). Seul `preview.sh down staging`, à la main, la supprime.
- **Sécurité du runner** : celle de la section suivante. `push` sur `main` et `workflow_dispatch` n'existent que
  pour les porteurs du droit d'écriture ; chaque job exige `github.repository` et `refs/heads/main` ; aucun secret du
  dépôt ; lecture seule du dump par OIDC (environnement `preview-homelab`, aucun nouvel identifiant fédéré).
- **RGPD** : même dump pseudonymisé, même machine, même finalité que les previews ; aucun nouveau sous-traitant. Seule
  différence : pas de TTL, la base vit jusqu'au déploiement suivant (`docs/gdpr/processing-register.md`, TR-07).

## Preprod Azure : la version de `main`, à la demande

**Décision de BarbeRouss du 2026-11-25 (option C, #350, PR #387)** : « On a ainsi la dernière version de main,
vraiment celle qui part en prod. » La preprod n'est pas déclenchée par une PR (ni par des chemins d'infra, ni par
un label) : c'est un étage du pipeline de livraison.

**Décision de BarbeRouss du 2026-12-04, qui remplace le caractère obligatoire** : la preprod ne tourne que sur
demande. Le plan de production tourne toujours ; BarbeRouss choisit ensuite entre la preprod d'abord et la prod
directe, et peut enchaîner de la preprod à la prod dans le même run. La prod n'est jamais bloquée par une preprod
obligatoire, et aucune ressource Azure de preprod n'est créée sans sa demande.

Mécanisme : après `plan-prod`, **deux approbations attendent en parallèle dans le même run** (« Review deployments »),
`prod-approval` (existante) et `preprod-approval` (nouvelle, reviewer BarbeRouss, branche `main`, aucun secret). Une
approbation GitHub ne transporte pas de valeur et un push sur `main` n'a pas d'entrée : deux environnements sont la
seule mécanique native qui porte le choix dans un seul run.

- Prod directe : approuver `prod-approval`, rejeter `preprod-approval`. Aucun job preprod, aucune connexion Azure
  `preview`.
- Preprod d'abord : approuver `preprod-approval` seul. Les jobs `preprod-*` déploient la version de `main` en cours
  de livraison (les images du job `build` de ce run) sur la topologie de production, dans la souscription jetable.
  `prod-approval` reste en attente dans le même run ; la preprod vérifiée, l'approuver : pas de second pipeline.
- `approve-prod` et `apply-prod` ne dépendent d'aucun job preprod : une preprod en échec ou indisponible n'empêche
  pas la prod.
- Si `preprod-approval` est laissée en attente (prod directe sans rejet), rien n'est créé et la prod n'est pas
  bloquée ; le prochain push sur `main` périme les deux approbations.

Pourquoi : le code se teste très bien sur le homelab (la preview de chaque PR) ; Azure ne sert qu'à éprouver ce qui
est propre à Azure, sur ce qui part réellement en production. Plus de preprod par PR, plus de label `preprod`.

Fonctionnement :

- Un seul environnement, à nom stable (`rg-houseflow-preprod`, `preprod.houseflow.cloud`, `api-preprod.houseflow.cloud` :
  un seul niveau sous la zone, le certificat est un wildcard), state propre (`environment|dns|custom-domains-preprod.tfstate`).
- Topologie de production, **sans repli** de région ni de SKU. Un refus de capacité (`SkuNotAvailable`,
  `RegionalAllocationFailed`, …) est une erreur explicite dans le résumé du run, sans effet sur la prod.
- Plafond de 2 Container Apps Environments dans la région avant tout `apply` (un orphelin, un CAE en suppression).
- Propriété : deux runs peuvent viser la preprod en même temps (l'un attend l'approbation, l'autre arrive sur `main`).
  Le tag `owner-run` du resource group (`scripts/ci/preprod-owner.sh`) dit lequel la détient ; le plus récent la
  reprend, le périmé n'y touche plus. Sans lui, la destruction du run périmé détruirait la preprod du run récent.
- Destruction : `preprod-destroy`, seulement si la preprod a été créée, une fois le run terminé côté prod
  (`apply-prod` réussi ou non, `prod-approval` rejetée, annulée ou périmée) ; la prod n'attend pas. Filet : `reaper.yml` (tag `ttl`, 4 h glissantes, souscription jetable seulement).
  Si `prod-approval` est donnée plus de 4 h après la preprod, elle a disparu : le plan de production reste valide, le résumé donne
  l'échéance.
- Coût : aucun nouveau service ni SKU (Flexible Server B1ms ≈ 13 €/mois s'il tournait en continu, CAE en
  consommation, Static Web App Free) ; un seul environnement, quelques heures, seulement quand BarbeRouss la demande : < 5 €/mois en pratique.

Contrepartie assumée : une erreur d'infrastructure n'est vue qu'**après** le merge, sur `main`, et seulement si la
preprod est demandée.
`plan-prod` montre l'effet sur la prod existante ; la preprod prouve que le code produit un environnement qui marche
depuis zéro. Une reprise d'environnement encore vivant ne prouve pas la création depuis zéro : celle-ci est éprouvée
dès que la preprod a expiré (TTL 4 h), ce qui est le cas de la plupart des runs.

## Chaîne réseau

client → Traefik du homelab (TLS, certificat wildcard `*.pr.houseflow.cloud`, `geoblock-be`) → HTTP →
Traefik de la LXC (provider Docker, labels `Host` posés par chaque projet compose, aucun port publié, aucun
fichier édité) → conteneurs. L'API fait confiance aux deux proxys (`X-Forwarded-For`/`-Proto`,
`HttpEdge:ForwardLimit=2`) pour connaître l'IP du client et se savoir en HTTPS. Le wildcard couvre toutes les
previews : aucun workflow ne touche au Traefik du homelab ni au DNS.

## Build et déploiement (#352)

- **Les images sont construites par GitHub, pas par la LXC** (option B de #348) : `linux/arm64` natif sur
  `ubuntu-24.04-arm`, poussées sur GHCR (`houseflow-preview-{api,web,dbtools}:pr-<n>`, paquets distincts de ceux
  de la prod), tirées par la LXC. Pourquoi : la LXC est la ressource rare (Cortex-A72, 6 Gio pour toutes les previews) ;
  un build Blazor WASM par push la saturerait. Coût : un job de plus et la purge des tags `pr-<n>`.
  Repli si les runners ARM hébergés disparaissent : `docker build` local sur la LXC sous les mêmes noms, puis
  `preview.sh up --no-pull` (documenté dans le README).
- **Le runner ne teste rien** : build .NET, tests unitaires, d'intégration et E2E restent sur `ubuntu-latest`
  (`pr.yml`). Pas d'E2E contre la preview.
- **Pas de plafond** (décision de Julien, 2026-11-13) : toute PR a sa preview sur ses événements, aucune attente de
  place. Garde-fou : l'alerte `PreviewHostMemoryHigh` (mémoire de la LXC > 85 %).
  Le runner ne fait tourner qu'un job à la fois : deux PR ne peuvent pas se doubler.
- **Le dump** (`db-dumps/latest.dump`, pseudonymisé) est lu en OIDC avec `id-houseflow-dumps-reader`
  (lecture seule), uniquement tant que la base de la preview n'est pas restaurée, puis supprimé du disque.
- **Nettoyage** : à la fermeture (`down`, label, versions GHCR), et `preview-reaper.yml` en filet (TTL 7 jours
  glissants depuis le dernier déploiement, PR fermées, versions sans tag).

## Sécurité du runner

Le dépôt est **public** et le compte `BarbeRouss` est un compte utilisateur (pas de *runner groups*). Un
runner enregistré **au niveau du dépôt** n'est utilisable que par ce dépôt ; il est **persistant**, ce qui
est acceptable parce que seuls les porteurs du droit d'écriture (agents, Julien) y font tourner du code. Pour
qu'un fork n'y arrive pas :

> Limite : sur un `pull_request` de fork, GitHub exécute la version du workflow **de la PR**. Les points 1 à 3
> et 6 (condition de même dépôt, garde-fou) protègent contre l'erreur d'un contributeur honnête, pas contre une
> PR hostile qui les retirerait. La barrière effective est le point 4 (approbation de tous les contributeurs
> extérieurs) et l'absence de secret sur la LXC (point 5).

1. `preview.yml` : `pull_request` et `workflow_dispatch` seulement ; jamais `pull_request_target`,
   `issue_comment` ni `workflow_run` ;
2. condition `head.repo.full_name == github.repository` (et auteur ≠ Dependabot) sur chaque job du runner et sur
   le build, évaluée **par GitHub avant** l'attribution au runner ;
3. label de runner dédié `houseflow-preview` (le runner n'a pas `self-hosted`, `linux` ni `ARM64`) ;
4. approbation requise pour tous les contributeurs extérieurs (réglage GitHub) ;
5. droits minimaux par job, aucun secret du dépôt, OIDC pour le seul dump ;
6. `scripts/ci/check-self-hosted-guard.sh` en CI : refuse un job auto-hébergé sans la condition, ou dans un
   workflow déclenché par un événement hors `pull_request`/`workflow_dispatch`/`schedule`/`push`.

La suppression à la fermeture et le reaper tournent avec le script de la branche par défaut, pas celui d'une PR.

## Compromis assumés

- La preprod arrive tard (après le merge) : le fonctionnel se valide sur la preview de la PR, la preprod ne prouve que
  l'infrastructure et la livraison de la version exacte de `main`.
- Pas de TLS entre l'API et PostgreSQL en preview (réseau Docker interne du projet, données pseudonymisées,
  durée bornée).
- La LXC est un point unique : si elle tombe, plus de preview ni de staging. Acceptable pour de la validation, pas pour la prod.
- Staging passe après les déploiements de preview en cours (un seul job à la fois sur le runner) : quelques minutes de retard possibles, sans effet sur la livraison.
- Les mesures de durée (build ARM, déploiement) sont à relever sur les premiers runs ; les chiffres de #348
  (3 à 6 min contre 15 à 30 min sur la LXC) étaient des estimations.
