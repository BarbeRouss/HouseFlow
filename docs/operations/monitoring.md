# Supervision de la production (#592)

Objectif : être prévenu si la prod tombe par un service **externe**, indépendant de la VM `houseflow-dev`, du homelab et
d'Azure, pour que l'alerte ne repose pas sur une seule machine. Coût : **0 €** (offre gratuite, aucune ressource Azure).

## Le service : UptimeRobot (offre Free)

| Point | Valeur |
|---|---|
| Service | UptimeRobot, offre **Free** (0 €), configuré à la main par BarbeRouss avec l'adresse de la société |
| Intervalle | 5 minutes |
| Contacts d'alerte | webhook Discord de #houseflow et e-mail de BarbeRouss, sur chaque sonde |
| Secret | le webhook Discord n'est stocké que dans UptimeRobot : **jamais dans le dépôt** |

Conditions vérifiées le **2026-12-23** : les conditions d'utilisation d'UptimeRobot (`uptimerobot.com/terms`) disent « *available
for any use, including commercial and business use* » et la page de prix « *Good for personal and commercial projects* ».
Discord et e-mail sont inclus dans l'offre Free. HouseFlow est édité par une société : c'était la réserve de la spec. Si les
conditions changent (elles l'ont déjà fait), les relire ; si l'offre gratuite ne convient plus, la question revient à
BarbeRouss avec le coût mensuel du plan payant relevé ce jour-là.

## Les sondes

| Sonde (nom suggéré) | URL | Veut dire quand elle alerte |
|---|---|---|
| `houseflow-api-health` | `https://api.houseflow.cloud/health` | l'API ne répond pas ou la base est injoignable (503) |
| `houseflow-www` | `https://www.houseflow.cloud/` | le front ne répond pas |
| `houseflow-apex` | `https://houseflow.cloud/` | la redirection vers `www` est cassée (DNS, certificat, redirection) |
| `houseflow-jobs` | `https://api.houseflow.cloud/health/jobs` | pas de purge RGPD entièrement réussie depuis 36 h |

La 4ᵉ sonde se crée **après le déploiement en prod de #595** : avant, la route répond 404 et la sonde alerterait à tort.

### Les routes de santé de l'API (#595, ADR-006)

| Route | Veut dire |
|---|---|
| `/alive` | le processus répond (sondes de Container Apps) |
| `/health` | la base répond |
| `/health/jobs` | la dernière purge RGPD **entièrement réussie** date de moins de 36 h (toujours 200 hors production) |

L'API ne redémarre plus quand Hangfire a un souci : `/health` ne voit plus Hangfire, c'est le rôle de `/health/jobs`.

### Que faire d'une alerte

- **`/health`** : la base ou l'API est tombée. Regarder PostHog Logs et l'état de la révision Container Apps. Si
  `/health/jobs` alerte en même temps, la base est injoignable : la traiter d'abord.
- **`www`** : le front ne répond pas. Vérifier l'hébergement du front et le DNS.
- **`houseflow.cloud`** : vérifier la redirection vers `www`, le DNS et le certificat de l'apex.
- **`/health/jobs`** : purge arrêtée **ou** au moins une règle en échec (la passe est alors rejouée par Hangfire, puis reste en
  échec). Marche à suivre :
  1. PostHog Logs : `Data retention` (le message `Data retention: <règle> failed` nomme la règle ; `Data retention completed`
     donne le nombre d'échecs) et `BackgroundServerProcess is still in the Failed state` (serveur Hangfire arrêté) ;
  2. si le serveur Hangfire est arrêté : redémarrer la révision (`az containerapp revision restart`), puis vérifier
     `curl -i https://api.houseflow.cloud/health/jobs` après la passe suivante de 3 h (la purge est idempotente, une nuit
     manquée est rattrapée) ;
  3. si une règle échoue : corriger la cause (la passe est rejouée la même nuit).

  Compromis assumé : une panne que seul un redémarrage guérit attend cette action manuelle.

## Limites connues, assumées

- **Pas de seuil « 2 échecs consécutifs »** : il n'est pas réglable dans l'offre Free. En échange, UptimeRobot **revérifie chaque
  échec depuis d'autres sites** avant d'alerter : un échec isolé ne déclenche pas d'alerte.
- **Message Discord fixe**, sans mention possible : il nomme la sonde en échec, sans dire pourquoi (seuls les logs le disent).
- **UptimeRobot suit les redirections** : la sonde de `houseflow.cloud` vérifie la chaîne 308 puis 200, pas le code 308 lui-même.
- Le service dit « c'est tombé », jamais pourquoi.

## Mise en place (une fois, à la main par BarbeRouss)

1. Discord, salon #houseflow : Paramètres du salon, Intégrations, Webhooks, nouveau webhook `HouseFlow monitoring`, copier
   l'URL. Elle ne va que dans UptimeRobot.
2. UptimeRobot, *Integrations & API* : contacts d'alerte e-mail et Discord (URL du webhook).
3. Trois monitors *HTTP(s)* (`houseflow-api-health`, `houseflow-www`, `houseflow-apex`), intervalle **5 min**, avec les deux
   contacts. Garder le délai par défaut (30 s) et la règle « hors 2xx/3xx = DOWN ».
4. Après le déploiement de #595 en prod : le 4ᵉ monitor `houseflow-jobs`, mêmes réglages.

## Tester

Test en 404 (par BarbeRouss) :

1. Créer un monitor temporaire vers `https://api.houseflow.cloud/n-existe-pas` (renvoie 404). **Ne pas utiliser `www`** : le
   front répond 200 pour toute adresse inconnue (repli SPA).
2. Vérifier qu'une alerte arrive **sur Discord et par e-mail** (en moins de ~6 min), puis supprimer le monitor.
3. Confirmer le résultat en commentaire de l'issue #592.

## Ancienne sonde de la VM (retirée du dépôt)

Une sonde sur la VM `houseflow-dev` (tâche Hermes `houseflow-health-alert`, profil `dev`, toutes les 5 min sur `/health`) a
précédé UptimeRobot (#505, #570). Son code a été retiré du dépôt (#592). **La tâche de la VM exécute une copie indépendante du
dépôt et tourne encore** : elle ne s'arrête qu'après la confirmation de BarbeRouss, sur l'issue #592, que le test en 404 a
bien alerté (Discord et e-mail). Ensuite, sur la VM, compte `hf-agents` :

```bash
hermes --profile dev cron list                     # trouver l'id de houseflow-health-alert
hermes --profile dev cron remove <id>              # supprimer la tâche (ou : cron pause <id> pour couper provisoirement)
rm -f ~/.hermes/profiles/dev/scripts/*probe*.py   # la copie de la sonde exécutée par la tâche
rm -rf ~/.local/state/houseflow ~/.local/state/houseflow-test
```
