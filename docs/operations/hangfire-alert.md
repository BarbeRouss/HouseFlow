# Alerte « prod en échec » (`/health`, Hangfire) — #505

Filet de sécurité de #504 : prévenir BarbeRouss sur Discord (#houseflow, avec mention) quand l'API de prod est en échec
sur plus de la moitié des sondes d'une heure, afin de ne plus découvrir après coup un arrêt de Hangfire comme celui de
#502 (~35 h sans purge RGPD). Coût : 0 € (VM `houseflow-dev` existante, aucune ressource Azure ni service payant).

> Cette alerte est le niveau 1 de la supervision de la prod. Les deux autres niveaux (sonde externe, battement de cœur
> de la sonde) sont décrits dans [monitoring.md](./monitoring.md).

## Depuis #595 : `/health/jobs` et plus de redémarrage automatique

L'API ne redémarre plus quand Hangfire a un souci (`/alive` ne contrôle que le processus, ADR-006). Trois sondes d'API :

| Route | Veut dire |
|---|---|
| `/alive` | le processus répond (sondes de Container Apps) |
| `/health` | la base répond (c'est la sonde de ce document) |
| `/health/jobs` | la dernière purge RGPD **entièrement réussie** date de moins de 36 h (200 hors production) |

`/health` n'oscille donc plus à cause de Hangfire : il ne voit plus Hangfire du tout. La purge est surveillée par une 4ᵉ sonde
HTTP(s) UptimeRobot, `houseflow-jobs` vers `https://api.houseflow.cloud/health/jobs` (5 min, mêmes contacts que les autres).

Une alerte `/health/jobs` veut dire « pas de passe entièrement réussie depuis 36 h » : purge arrêtée **ou** au moins une règle
en échec (la passe est alors rejouée par Hangfire, puis reste en échec). Si `/health` alerte en même temps, la base est
injoignable : la traiter d'abord. Marche à suivre :

1. PostHog Logs : `Data retention` (le message `Data retention: <règle> failed` nomme la règle ; `Data retention completed` donne
   le nombre d'échecs) et `BackgroundServerProcess is still in the Failed state` (serveur Hangfire arrêté) ;
2. si le serveur Hangfire est arrêté : redémarrer la révision (`az containerapp revision restart`), puis vérifier
   `curl -i https://api.houseflow.cloud/health/jobs` après la passe suivante de 3 h (la purge est idempotente, une nuit manquée
   est rattrapée) ;
3. si une règle échoue : corriger la cause (la passe est rejouée la même nuit).

Compromis assumé : une panne que seul un redémarrage guérit attend cette action manuelle.

## Principe

```
cron Hermes (profil dev, toutes les 5 min)
  └─ sonde hangfire_probe.py (aucun modèle)  ->  GET https://api.houseflow.cloud/health
        ├─ journal   ~/.local/state/houseflow/health-probe.jsonl   (un échantillon par sonde, 2 h conservées)
        ├─ état      ~/.local/state/houseflow/health-probe.state   (OK | INCIDENT, since, last_incident)
        └─ imprime   STATE=OK  ou  STATE=INCIDENT
  └─ sortie inchangée  -> rien (aucun agent, aucun coût de quota Claude)
  └─ sortie changée    -> un agent court : confirme, lit les logs, poste UN message Discord
```

Tant que tout va bien, aucun modèle n'est appelé. Le mode « monitor » de Hermes compare la sortie de la sonde à celle de la
fois précédente et ne réveille l'agent que si elle change : une alerte par incident (`OK` -> `INCIDENT`), un message
« rétabli » au retour (`INCIDENT` -> `OK`), jamais de répétition entre les deux.

## Règle et seuils

La règle porte sur `/health` (la base) dans son ensemble : `/health` répond en texte brut `Healthy` / `Unhealthy`, sans détail par
check (c'est voulu : un endpoint public n'expose pas le détail). Le détail (base, réseau) vient des logs.

Un échantillon est :

- `ok` : HTTP 200 et corps `Healthy` ;
- `fail` : 503, tout autre code ou corps, ou API injoignable (DNS, TLS, délai de 10 s) alors que la VM a Internet ;
- `unknown` : API injoignable **et** `https://api.github.com` injoignable aussi (la VM est hors ligne) : ignoré par la
  règle, pour ne jamais créer une fausse alerte « prod en panne ».

| Transition | Condition |
|---|---|
| `OK` -> `INCIDENT` | au moins **6** échantillons connus sur les **60** dernières minutes **et** plus de la moitié en `fail` |
| `INCIDENT` -> `OK` | **30** dernières minutes sans aucun `fail`, avec au moins **3** échantillons `ok` |

« Plus de la moitié » plutôt que « en continu » : une base qui rebondit fait osciller `/health`. Le retour à `OK` exige une
demi-heure propre pour que ces rebonds ne ferment pas l'incident. Avec une sonde toutes les 5 min, une panne continue est donc signalée
environ 35 min après son début (7 échecs sur 12 échantillons).

Les seuils se changent par variables d'environnement de la sonde (`HF_PROBE_WINDOW_MIN`, `HF_PROBE_MIN_SAMPLES`,
`HF_PROBE_RECOVERY_MIN`, `HF_PROBE_RECOVERY_SAMPLES`), utilisées par la tâche d'essai ; la tâche nominale garde les valeurs
ci-dessus.

## Où vit quoi

| Quoi | Où |
|---|---|
| Sonde (source versionnée) | `scripts/ops/hangfire_probe.py` |
| Copie exécutée par Hermes | `~/.hermes/profiles/dev/scripts/hangfire_probe.py` (copie, pas un lien : la tâche ne dépend pas de la branche du clone) |
| Prompt de l'agent | `scripts/ops/hangfire-alert-prompt.md` (copié dans la tâche à l'installation) |
| Installation | `scripts/ops/install-hangfire-alert.sh` (idempotent) |
| Tâche | `houseflow-health-alert`, profil Hermes `dev`, `hermes --profile dev cron list` |
| Journal et état | `~/.local/state/houseflow/` (`health-probe.jsonl`, `health-probe.state`) |
| Canal | #houseflow (`DISCORD_HOME_CHANNEL` du profil `dev`), mention `<@359048186423279619>` |

Le journal ne contient que l'heure, le résultat et le code HTTP : aucune donnée personnelle. Le message d'alerte n'en
contient pas non plus (le prompt impose de retirer e-mail, IP, token et identifiant d'utilisateur des extraits de logs) :
aucun traitement nouveau, pas de mise à jour du registre RGPD.

## Ce que fait l'agent (et ce qu'il ne fait pas)

Sur `OK` -> `INCIDENT` : il refait un `curl` de `/health`, lit le journal de la sonde, cherche dans PostHog Logs le message
`BackgroundServerProcess is still in the Failed state` si un outil PostHog est disponible, puis poste un message court
(depuis quand, symptôme, extrait de logs). Sur `INCIDENT` -> `OK` : « rétablie » avec la durée. Au premier tick de
référence en `OK` : `[SILENT]`.

Il constate et prévient seulement : il ne redémarre rien, ne touche ni à Azure ni à GitHub, ne déclenche aucun déploiement
(la prod ne se touche qu'avec `approve-prod`).

## Installer, mettre à jour, couper

```bash
scripts/ops/install-hangfire-alert.sh              # installe ou met à jour (aucun doublon)
hermes --profile dev cron list                     # la tâche et son prochain passage
hermes --profile dev cron runs                     # historique des exécutions (sonde en échec comprise)
hermes --profile dev cron pause <id>               # couper provisoirement   (resume pour reprendre)
scripts/ops/install-hangfire-alert.sh --uninstall  # supprimer la tâche (le journal reste)
```

Après un changement de `hangfire_probe.py` ou du prompt dans le dépôt, relancer l'installation : sinon Hermes continue à
exécuter l'ancienne copie.

## Tester

Règle (sans réseau, séries simulées saine / oscillante / en échec continu / API injoignable / VM hors ligne) :

```bash
python3 -m unittest discover -s scripts/ops
```

De bout en bout, sans jamais dégrader la prod : une tâche d'essai sonde une URL locale en échec, toutes les minutes, avec des
fenêtres courtes et un état séparé (`~/.local/state/houseflow-test/`).

```bash
# 1. un petit serveur local qui répond 503
python3 -c "import http.server as h; h.HTTPServer(('127.0.0.1',18505),type('H',(h.BaseHTTPRequestHandler,),{'do_GET':lambda s:(s.send_response(503),s.send_header('Content-Length','0'),s.end_headers())})).serve_forever()" &
# 2. la tâche d'essai : le message d'alerte arrive dans #houseflow après quelques minutes
scripts/ops/install-hangfire-alert.sh --test http://127.0.0.1:18505/health
# 3. rétablissement : pointer l'essai vers la prod (saine) -> message « rétablie »
scripts/ops/install-hangfire-alert.sh --test https://api.houseflow.cloud/health
# 4. nettoyage
scripts/ops/install-hangfire-alert.sh --uninstall --test; kill %1; rm -rf ~/.local/state/houseflow-test
```

Si la sonde elle-même plante (disque plein, exception inattendue), elle sort en code ≠ 0 sans rien imprimer : Hermes
l'enregistre comme un échec de la sonde (visible dans `hermes cron runs`), la sortie mémorisée n'est pas touchée et rien
n'est posté sur Discord (`--failure-deliver local`) : pas de fausse alerte « prod en panne ».

## Limites connues

- **Surveillance de la surveillance** : si la VM `houseflow-dev` ou le gateway Hermes est arrêté, cette alerte se tait.
  Deux filets indépendants de la VM la complètent depuis #592 (battement de cœur et sonde externe) : voir
  [monitoring.md](./monitoring.md). Une VM sans Internet n'est pas confondue avec une panne de la prod (échantillons
  `unknown`).
- `/health` ne contrôle que la base : cette sonde ne voit plus Hangfire (c'est le rôle de `/health/jobs`, #595). Le message
  dit « prod en échec » et ne nomme la cause que si les logs la montrent.
- L'agent lit les logs de PostHog avec un outil MCP PostHog. Il est configuré dans les profils Hermes `architect` et
  `product`, **pas** dans `dev` (la clé API PostHog n'est pas copiée d'un profil à l'autre). Sans cet outil, le message
  indique « logs PostHog non consultés » et l'alerte reste valable (depuis quand, code HTTP, nombre d'échecs). Pour avoir
  les logs dans le message : ajouter le serveur MCP `posthog` (et sa clé) au profil `dev`, ou installer la tâche dans le
  profil qui l'a (`HF_ALERT_PROFILE=architect scripts/ops/install-hangfire-alert.sh`).
- La restriction « constater et prévenir seulement » est portée par le prompt : Hermes n'offre pas de liste d'outils par
  tâche en ligne de commande.
