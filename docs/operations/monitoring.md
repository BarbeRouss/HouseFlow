# Supervision de la prod : trois niveaux (#592)

Objectif : être prévenu si la prod tombe **même quand la VM `houseflow-dev` est arrêtée**. La supervision ne doit pas
dépendre d'une seule machine. Coût : **0 €** (offres gratuites, aucune ressource Azure).

## Les trois niveaux

| Niveau | Qui surveille | Quoi | Qui alerte, sur quel canal | Détail |
|---|---|---|---|---|
| 1. Sonde de la VM | cron Hermes du profil `dev` (VM `houseflow-dev`) | `GET https://api.houseflow.cloud/health` toutes les 5 min, règle à hystérésis (> la moitié d'échecs sur 1 h) | un agent court poste dans Discord #houseflow, avec mention de BarbeRouss | [hangfire-alert.md](./hangfire-alert.md) |
| 2. Sonde externe | **UptimeRobot** (offre Free), hors VM et hors homelab | `https://api.houseflow.cloud/health` et `https://www.houseflow.cloud/`, séparément, toutes les 5 min | UptimeRobot directement : Discord #houseflow (webhook) et e-mail. Aucun agent, aucun quota Claude | ci-dessous |
| 3. Battement de cœur | **Healthchecks.io** (offre Hobbyist), hors VM | un ping à chaque passage de la sonde de la VM ; alerte si aucun ping pendant 20 min | Healthchecks.io directement : Discord #houseflow (webhook) et e-mail | ci-dessous |

Chaque niveau couvre une panne que les autres ne voient pas :

- la prod tombe, la VM tourne : niveaux 1 et 2 alertent ;
- la VM, Hermes ou leur accès Internet tombent, la prod va bien : le niveau 3 alerte « sonde muette » ;
- la VM tombe **et** la prod tombe : les niveaux 2 et 3 alertent, sans la VM.

Le niveau 3 dit « la sonde de la VM tourne », pas « la prod va bien ».

## Choix des services (conditions vérifiées le 2026-12-23)

| Besoin | Service | Pourquoi |
|---|---|---|
| Battement de cœur | **Healthchecks.io**, offre Hobbyist (0 €, 20 checks, 1 utilisé) | Fait exactement le *dead man's switch* (période + délai de tolérance), alerte de retour native, e-mail et Discord. Les conditions d'utilisation ne restreignent pas l'usage commercial. |
| Sonde HTTP externe | **UptimeRobot**, offre Free (0 €, intervalle 5 min) | Conditions d'utilisation (`uptimerobot.com/terms`) : « *available for any use, including commercial and business use* » ; page de prix : « *Good for personal and commercial projects* ». Discord et e-mail inclus dans le Free. HouseFlow est édité par une société : ce point était la réserve de la spec. |
| Écartés | UptimeRobot heartbeat (payant), Better Stack Free (présenté comme « personal projects »), Healthchecks pour le HTTP (il ne sonde pas), GitHub Actions `schedule` (retards de 10 à 30 min sans garantie), Application Insights (payant, même cloud que la prod) | |

Deux fournisseurs plutôt qu'un : aucun service gratuit qui autorise l'usage commercial ne fait les deux. La sonde externe et
le battement ne partagent ainsi aucun point de défaillance.

**Écart assumé avec « alerte après 2 échecs consécutifs ».** L'offre Free d'UptimeRobot ne permet pas de régler un seuil
(« alerter après x minutes » est payant). En échange, chaque échec est **revérifié aussitôt depuis d'autres centres de
données** avant l'alerte, ce qui est inclus dans le Free. Un échec isolé ne déclenche donc pas d'alerte, et la panne est
signalée au plus ~5 à 6 min après son début (limite visée : ~10 min). Si UptimeRobot change ses conditions (il l'a déjà fait),
relire les conditions ; s'il redevient non commercial, poser la question à BarbeRouss avec le coût mensuel du plan payant
relevé ce jour-là.

Les deux services reçoivent seulement deux adresses publiques et des pings sans contenu : aucune donnée personnelle
d'utilisateur. Ils figurent dans [`docs/gdpr/subprocessors.md`](../gdpr/subprocessors.md) comme destinataires techniques non
sous-traitants.

## Le battement de cœur côté VM

`scripts/ops/hangfire_probe.py` pingue l'URL de battement **à chaque passage où le script est allé jusqu'au bout**, quel que
soit le verdict sur la prod (`ok`, `fail`, `unknown`, état `OK` ou `INCIDENT`).

- L'URL est lue dans la variable `HF_PROBE_HEARTBEAT_URL`, sinon dans la première ligne de
  `~/.config/houseflow/heartbeat-url` (compte `hf-agents`, **hors dépôt**, `chmod 600`). Le fichier évite de dépendre de la
  façon dont Hermes transmet (ou non) le `.env` du profil aux scripts de `cron`. Une variable définie mais vide désactive le
  battement (c'est ce que fait la tâche d'essai `--test`, qui ne pingue jamais le vrai check).
- Sans URL : comportement identique à avant (aucun ping, aucune erreur).
- Un ping raté (service injoignable, délai de 5 s, HTTP 5xx) ne fait **jamais** échouer la sonde ni ne change son état : au
  plus une ligne sur stderr, sans l'URL (c'est un secret). La sortie reste exactement `STATE=OK` ou `STATE=INCIDENT`.
- Si la sonde plante (exception, disque plein) : pas de ping. Une sonde qui plante en boucle finit donc par déclencher
  « sonde muette ». C'est voulu.

## Mise en place (une fois, à la main par BarbeRouss)

Les comptes et la configuration côté services se font à la main, avec l'adresse de la société. Aucune URL ni aucun webhook
ne va dans le dépôt.

### 1. Webhook Discord

Discord, salon #houseflow : Paramètres du salon, Intégrations, Webhooks, Nouveau webhook `HouseFlow monitoring`, copier
l'URL. Elle ne va que dans les deux services ci-dessous, jamais dans le dépôt ni sur la VM.

### 2. Healthchecks.io (battement de cœur)

1. Créer le compte, puis un check `houseflow-vm-probe`, type *Simple*, **Period = 5 minutes**, **Grace = 15 minutes**
   (alerte à 20 min sans ping).
2. Integrations : e-mail (présent par défaut) et **Discord** (ou *Webhook* : méthode POST vers l'URL du webhook Discord,
   en-tête `Content-Type: application/json`, corps `{"content": "Sonde de la VM houseflow-dev : $STATUS ($NAME)"}`).
   Cocher *down* **et** *up* (l'alerte « rétablie » part au premier ping qui suit).
3. Copier l'URL de ping (`https://hc-ping.com/<uuid>`) et la poser sur la VM, compte `hf-agents` :

   ```bash
   mkdir -p ~/.config/houseflow && umask 077 && echo '<url>' > ~/.config/houseflow/heartbeat-url
   scripts/ops/install-hangfire-alert.sh     # recopie la nouvelle sonde dans le profil Hermes
   ```

### 3. UptimeRobot (sonde externe)

1. Alert contacts : e-mail et **Discord** (URL du webhook).
2. Monitor *HTTP(s)* `houseflow-api-health`, URL `https://api.houseflow.cloud/health`, intervalle **5 min**, contacts
   ci-dessus.
3. Monitor *HTTP(s)* `houseflow-www`, URL `https://www.houseflow.cloud/`, intervalle **5 min**, mêmes contacts.
4. Garder le délai par défaut (30 s) et la règle « hors 2xx/3xx = DOWN ». UptimeRobot suit les redirections : une 3xx vers
   une page 200 compte comme UP. Une alerte nomme le monitor en échec ; l'alerte de retour part quand il répond de nouveau.

## Tester

### Tests unitaires de la sonde (sans réseau)

```bash
python3 -m unittest discover -s scripts/ops
```

Ils couvrent la résolution de l'URL (variable, fichier, priorité, désactivation), le ping pour `OK` et `INCIDENT`, les
erreurs de ping (délai, `URLError`, HTTP 500 : code de sortie 0 et sortie inchangée) et l'absence de ping si la sonde plante.
La CI ne les lance pas aujourd'hui.

### Sonde muette (par BarbeRouss, de bout en bout)

1. `hermes --profile dev cron list`, puis `hermes --profile dev cron pause <id de houseflow-health-alert>`.
2. Attendre ~20 min : Healthchecks.io alerte (Discord et e-mail) que `houseflow-vm-probe` est *down*.
3. `hermes --profile dev cron resume <id>` : au passage suivant (5 min au plus), l'alerte de retour arrive.

### Sonde externe (par BarbeRouss, de bout en bout)

1. Dans UptimeRobot, éditer le monitor `houseflow-api-health` vers `https://api.houseflow.cloud/n-existe-pas` (renvoie 404 ;
   ne pas utiliser `www`, le front renvoie 200 pour toute adresse inconnue). Une alerte qui nomme le monitor arrive en moins
   de ~6 min.
2. Remettre `https://api.houseflow.cloud/health` : l'alerte de retour arrive.

## Limites

- Les niveaux 2 et 3 ne disent pas **pourquoi** la prod est en échec : seul le niveau 1 lit les logs. Ils disent « c'est
  tombé » (niveau 2) ou « la sonde de la VM est muette » (niveau 3).
- Le battement passe par Internet depuis la VM : si la VM perd son accès, il se tait et l'alerte « sonde muette » part. C'est
  juste : la sonde de la VM ne voit alors plus rien.
- Si les deux services gratuits changent de conditions, la décision revient à BarbeRouss (coût mensuel à relever ce jour-là).
