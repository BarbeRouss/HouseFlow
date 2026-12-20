# `dbtools`

Image d'outillage base de données : elle produit chaque nuit un dump **pseudonymisé** de la prod,
et le restaure dans chaque environnement de PR à sa création. Elle ne s'exécute que comme
**Container Apps Job**, dans le CAE de l'environnement — seul chemin réseau vers son serveur
PostgreSQL privé, que le runner GitHub n'a pas.

```
prod     job-dbtools-dump      cron 02:00 UTC
         pg_dump houseflow_prod (sans le schéma hangfire) → base de travail houseflow_dumpwork
         → pseudonymize.sql → verify.sql (une violation = rien n'est publié)
         → pg_dump -Fc → db-dumps/latest.dump

preview  restore               `preview.sh up` (homelab, voir « Previews du homelab » plus bas) : db-dumps/latest.dump
         → base de la preview, en une transaction, une seule fois → les migrations de la branche s'appliquent
         (preprod Azure, #350 : `job-dbtools-restore`, lancé par le job `preprod-infra` de `pipeline.yml`)
```

L'authentification est **exclusivement** par identité managée : le script demande des tokens
Entra à l'endpoint d'identité injecté par Container Apps — `ossrdbms-aad` pour PostgreSQL, où le
token tient lieu de mot de passe, et `storage.azure.com` pour l'API REST du Blob Storage. Aucun
mot de passe ni clé de compte n'existe nulle part.

## Qui a le droit de quoi

Chaque job porte deux identités :

| Identité | Sert à | Droit |
|---|---|---|
| `id-houseflow-<nom>` (celle de l'environnement) | PostgreSQL | administratrice Entra de **son** serveur, et d'aucun autre |
| `id-houseflow-dumps-writer` (prod) ou `id-houseflow-dumps-reader` (PR), dans le resource group permanent de la souscription | blob `db-dumps` | **Contributor** pour `-writer`, **Reader** pour `-reader` |

Le nom annonce le droit, mais c'est la souscription qui le garantit : la souscription jetable ne
contient qu'`id-houseflow-dumps-reader`. Une PR qui modifierait ce code ne pourrait donc ni
écraser le dump (aucune identité de sa souscription ne peut écrire), ni atteindre la base de prod
(autre souscription, autre VNet, autre administrateur). Détail : `infrastructure/rbac/README.md`.

## Ce qui est pseudonymisé

`pseudonymize.sql` remplace tout ce qui identifie une personne, sauf pour les comptes de
`PRESERVED_EMAILS` (`preserved_emails` dans `instances/prod.tfvars`), qui restent intacts avec
leurs maisons et tout ce qu'elles contiennent. La correspondance ignore la casse.

| Table | Traitement |
|---|---|
| `Users` | e-mail `user-<id>@pseudonymise.invalid`, prénom et nom génériques, hash BCrypt valide qu'aucun mot de passe ne vérifie |
| `RefreshTokens` | tous supprimés, comptes préservés compris |
| `OpenIddictTokens`, `OpenIddictAuthorizations`, `OpenIddictApplications` | OAuth (applications tierces) : jetons, consentements et clients enregistrés tous supprimés, comptes préservés compris |
| `DataProtectionKeys` | clés de Data Protection ASP.NET (#503, ADR-005) : des **secrets** stockés en clair en base, tous supprimés, comptes préservés compris ; chaque environnement génère les siennes |
| `LoginThrottles` | compteurs d'échecs de connexion par empreinte d'e-mail (#539) : tous supprimés, comptes préservés compris (empreintes calculées avec la clé de la prod, parfois de tiers sans compte) |
| `ApiKeys` | supprimées, sauf celles des comptes préservés |
| `AuditLogs` | utilisateur, IP, user-agent, valeurs avant/après et données annexes vidés ; l'action, l'entité et la date restent |
| `Invitations` | jeton remplacé |
| `Houses` | nom, adresse, code postal, ville remplacés ; le pays reste |
| `Interventions` | prestataire et notes (texte libre) remplacés **pour toutes les maisons, comptes préservés compris** : ces champs nomment couramment un tiers (un artisan), qui n'a pas choisi cette diffusion |
| `Maintenances` | mémo (`Notes`, texte libre) remplacé **pour toutes les maisons, comptes préservés compris**, pour la même raison |

Le schéma `hangfire` n'est pas copié : les jobs de la prod ne doivent pas se rejouer dans une
preview, et leurs arguments peuvent contenir des données personnelles.

`verify.sql` contrôle ensuite le résultat contre les valeurs **attendues** — et non contre les
valeurs d'origine — et le dump échoue sans rien publier au moindre écart. Le test
`PseudonymizationTests` exécute les deux fichiers sur une base migrée par EF, et échoue si une
colonne texte est ajoutée au modèle sans être classée : **toute nouvelle colonne pouvant porter
une donnée personnelle doit être traitée dans `pseudonymize.sql` et contrôlée dans `verify.sql`.**

## Restauration

La base d'une PR est vidée et restaurée **dans une seule transaction** : l'API ne voit jamais un
état intermédiaire, et un `pg_restore` qui échoue ne laisse rien derrière lui. Tout ce que porte
le schéma `public` appartient à l'identité de l'environnement (c'est aussi celle de l'API) : le
job le supprime, y compris les tables d'une migration propre à la branche, que l'init container
`--migrate` recrée au redémarrage de l'API sur les données restaurées. C'est ce qui fait valider
les migrations de la PR sur des données de prod. Le vidage est `clear.sql` : les séquences
d'identité (`IDENTITY`) en sont exclues, PostgreSQL refusant de les supprimer seules, et elles
partent avec leur table. Le test `DbToolsClearTests` l'exécute deux fois sur une base migrée par EF.

Une table `__dbtools_restore` marque la base restaurée : les pushes suivants de la PR relancent
le job, qui rend la main aussitôt, et les données modifiées pendant la revue restent en place.

Sans `latest.dump` (avant la première nuit), le job avertit et réussit : l'environnement garde
ses données de démo.

## Variables d'environnement

Posées par la définition du job (`infrastructure/terraform/environment/dbtools.tf`).

| Variable | Obligatoire | Rôle |
|---|---|---|
| `PG_HOST` | oui | FQDN privé du serveur de l'environnement |
| `PG_USER` | oui | nom de l'identité de l'environnement, qui est aussi son rôle PostgreSQL |
| `PG_DATABASE` | oui | base de l'environnement (`houseflow_prod`, `houseflow_pr_<n>`) — `restore` refuse `houseflow_prod` |
| `AZURE_CLIENT_ID` | oui | client id de l'identité de l'environnement |
| `DUMPS_CLIENT_ID` | oui | client id d'`id-houseflow-dumps-writer` ou d'`id-houseflow-dumps-reader` |
| `DUMPS_STORAGE_ACCOUNT` | oui | storage account qui porte `db-dumps` (celui des states de la production) |
| `PRESERVED_EMAILS` | `dump` | comptes laissés intacts, séparés par des virgules |
| `FORCE` | non | `restore` : `true` pour restaurer une base déjà restaurée |
| `PG_PASSWORD` | non | **previews du homelab uniquement** : authentification par mot de passe et `PGSSLMODE=disable` (PostgreSQL privé du projet compose). Fourni, il remplace Entra : `AZURE_CLIENT_ID`, `IDENTITY_*` ne sont alors plus requis. Jamais journalisé. Absent : Entra, comme avant |
| `DUMP_FILE` | non | **previews du homelab uniquement** : `restore` lit ce fichier local (monté) au lieu du blob : aucun appel au Storage, ni `DUMPS_*`. Le fichier est supprimé à la sortie, succès ou échec. Absent ou vide : avertissement, la base garde ses données de démo — sauf avec `FORCE=true` (staging, `preview.sh up --reset`) : échec explicite |
| `IDENTITY_ENDPOINT`, `IDENTITY_HEADER` | oui | injectés par Container Apps |

La sous-commande est un **argument** (`args` du job), pas une variable : l'image n'a pas de
`CMD`, pour qu'un job mal défini échoue sur l'usage plutôt que d'agir au hasard.

## Previews du homelab (docker compose)

Seconde topologie de `restore` (issue #351) : les previews de PR du homelab sont des projets docker
compose (`deploy/preview/`, `scripts/preview/preview.sh`) qui n'ont ni Container Apps Job, ni
identité managée, ni blob. Le service `restore` du projet lance la même image avec
`PG_PASSWORD` + `DUMP_FILE` : même marqueur `__dbtools_restore` (une seule restauration par base),
même transaction unique, même `clear.sql` — seuls la source du dump et l'authentification changent.
Sans ces deux variables, rien ne change pour Azure.

## Opérations

Les commandes `az containerapp job` demandent l'extension `containerapp`
(`az extension add --name containerapp`).

**Lancer un dump hors du cron** — par exemple juste après le premier déploiement, pour ne pas
attendre la nuit :

    az containerapp job start -n job-dbtools-dump -g rg-houseflow-prod

**Restaurer à nouveau une preview** : voir `deploy/preview/README.md` (un `preview.sh up` ne re-restaure
jamais : marqueur `__dbtools_restore`). Il n'y a plus de preview Azure par PR (#353) ; la procédure `job-dbtools-restore` +
`scripts/ci/run-dbtools-job.sh` est rétabli par la preprod (#350) : il lance `job-dbtools-restore` et attend la fin de son exécution.

**Lire les logs d'une exécution** :

    az containerapp job execution list -n job-dbtools-dump -g rg-houseflow-prod \
      --query "[].{nom:name, statut:properties.status, début:properties.startTime}" -o table
    az containerapp job logs show -n job-dbtools-dump -g rg-houseflow-prod --execution <nom>

**Dump rejeté par la vérification** : les logs listent chaque contrôle en échec et son nombre de
lignes. La base `houseflow_dumpwork` est laissée sur le serveur de prod pour l'enquête (via le
bastion, arrêté par défaut : le démarrer d'abord, `docs/azure-setup-guide.md` § 10) ; elle ne contient rien que la prod n'ait déjà, et le dump suivant la recrée.

## Limites

- **Version PostgreSQL** : l'image est en `postgres:16` et `pg_dump` refuse un serveur plus
  récent que lui. Monter le serveur de prod de version majeure impose de monter l'image avec.
- **Un seul dump** : `latest.dump` est remplacé chaque nuit (un PUT de blob est atomique). Il n'y
  a pas d'historique — ce n'est pas une sauvegarde, le PITR du serveur en est une.
