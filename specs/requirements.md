# House Flow - Cahier des Charges

## Glossaire (vocabulaire de l'interface, du code et de l'API)

Référence pour tout nouveau code, outil MCP ou texte : un terme veut dire la même chose partout (#462 pour les libellés,
#465 pour le code, la base et le contrat d'API).

| Notion | FR | EN | Code, base et API | Exemple |
|---|---|---|---|---|
| La tâche récurrente attachée à un appareil | **entretien** | **maintenance** | `Maintenance` (table `Maintenances`) ; routes `/devices/{deviceId}/maintenances`, `/maintenances/{maintenanceId}` ; champ `maintenanceId` | « Ajouter un entretien », « Nom de l'entretien », « Entretiens » (fiche appareil) |
| Une réalisation enregistrée d'un entretien | **intervention** | **intervention** | `Intervention` (table `Interventions`) ; routes `/maintenances/{maintenanceId}/interventions`, `/interventions/{interventionId}`, `/devices/{deviceId}/interventions` ; champs `lastIntervention`, `lastInterventionDate`, `canLogInterventions` ; outils MCP `list_interventions`, `log_intervention`, `update_intervention` | « Dernière intervention », « Historique des interventions », « Intervention enregistrée » |
| Le nombre de mois entre deux échéances d'un entretien | **intervalle** (affiché comme une **fréquence** : « 1 mois », « 1 an », « Autre : 7 mois ») | **interval** (**frequency**) | `Maintenance.IntervalMonths` (colonne `IntervalMonths`, entier nullable) ; champ `intervalMonths` (1 à 120, `null` = « Sans période ») ; les libellés de fréquence ne sont pas stockés, l'interface les déduit du nombre de mois | « Tous les 6 mois », « Tous les 2 ans », « Sans période » |
| La date à laquelle l'entretien doit être refait | **échéance** | **due date** | `DueDate` ; champ `tasks` de `GET /dashboard` ; champ `nextDueDate` ; outil MCP `list_due_dates` | « Prochaine échéance : 12 oct. 2027 » |
| Un appareil décommissionné (vendu, remplacé, démonté) dont on garde l'historique | **archiver** (réversible : **réactiver**) | **archive** (**reactivate**) | `Device.ArchivedAt` (nul = actif) ; routes `POST /devices/{deviceId}/archive` et `/unarchive` ; champ `archivedAt` ; paramètre `includeArchived` ; code d'erreur `device_archived` (409) | « Archiver l'appareil », « Archivé le 12 oct. 2026 », « Appareils archivés (2) » |
| Un entretien avec période (« après la dernière fois ») qui n'a encore aucune intervention : pas d'échéance, pas de statut | **À renseigner** | **To fill in** | `nextDueDate` nul et statut `none` ; `MaintenanceSnapshot.NeedsFirstIntervention` ; clé i18n `status.toFill` | Badge neutre « À renseigner » |

Règle : on ne dit plus « dernier entretien » ni « prochain entretien » ; « intervention » ne désigne que ce qui a été fait
(jamais ce qui est à venir). Les anciens termes techniques (`MaintenanceType`, `MaintenanceInstance`, `maintenance-types`,
`maintenance-instances`, `upcoming-tasks`, `list_upcoming_tasks`) n'existent plus que dans les migrations historiques. Les clés
i18n et les `data-testid` gardent leurs noms. Les pages légales suivent le même vocabulaire (politique en version 2026-12-18, #468).

## Vision

**House Flow** est une application web permettant de suivre l'entretien de ses maisons et équipements.

**Domaine** : `houseflow.cloud` (frontend `www.houseflow.cloud`, API `api.houseflow.cloud`)

---

## MVP

### Utilisateurs

- Inscription par email + mot de passe
- Connexion / déconnexion
- Un utilisateur possède ses maisons (le partage fait l'objet de la Phase 2)
- Onboarding guidé après l'inscription, chaque étape pouvant être passée :
  1. **Maison** : nom (pré-rempli « Ma maison ») et adresse facultative. L'inscription ne crée
     aucune maison d'office : la première maison naît ici ;
  2. **Équipements** : catalogue d'équipements à cocher ; pour chacun, le nom de l'entretien
     (pré-rempli, modifiable, 100 caractères max), sa fréquence (3 mois / 6 mois / 1 an / 2 ans)
     et la date de la dernière intervention (champ date facultatif, vide par défaut : sans date, l'entretien est « À renseigner »), avec
     l'échéancier qui en découle affiché en direct (calculé par l'API).

### Fonctionnalités

| Entité | Actions |
|--------|---------|
| **Maison** | Créer, modifier, supprimer (illimitées) ; chaque maison a une couleur |
| **Appareil** | Créer, modifier, supprimer par maison ; archiver (décommissionner en gardant l'historique) et réactiver |
| **Entretien** | Définir les entretiens récurrents par appareil |
| **Intervention** | Enregistrer les interventions réalisées d'un entretien |

### Modèle de données

```
User
 └── House (nom, adresse, couleur)
      └── Device (nom, type, marque, modèle, date installation)
           └── Maintenance (nom, intervalle en mois, mode de planification, ancrage)
                └── Intervention (date, coût, prestataire, notes, statut)
```

### Couleur de maison

Pas de photo de maison : chaque maison reçoit à sa création une **couleur** parmi 6 (indigo,
orange, vert, bleu ciel, jaune, rose), attribuée en rotation parmi les maisons de son
propriétaire (la moins utilisée d'abord), et modifiable ensuite par le propriétaire. Elle
identifie la maison partout où elle apparaît : cartes, page de la maison, invitation.

### Types d'appareils (catalogue)

Chaque type du catalogue propose un entretien suggéré et son intervalle. Créer un appareil (M2) ne crée
aucun entretien : la fiche de l'appareil (P10), tant qu'il n'a aucun entretien, propose l'entretien suggéré
(nom et fréquence) avec un bouton « Ajouter » qui ouvre le formulaire d'entretien (M4) prérempli ; rien n'est
créé avant son enregistrement. La suggestion n'est proposée qu'à ceux qui peuvent créer un entretien
(propriétaire, collaborateur RW) et disparaît dès qu'un entretien existe. La configuration initiale (P06)
crée, elle, l'entretien des équipements cochés :

| Type | Entretien suggéré | Intervalle |
|------|---------------------|-------------|
| Chaudière gaz | Entretien annuel | 1 an |
| Détecteur de fumée | Test | 1 an |
| Poêle à bois | Ramonage | 1 an |
| VMC | Nettoyage des bouches | 6 mois |
| Pompe à chaleur | Entretien | 2 ans |
| Chauffe-eau | Détartrage | 2 ans |
| Climatisation | Entretien | 1 an |
| Alarme | Test de l'alarme | 1 an |
| Pompe hydrophore | Filtres | 6 mois |
| Autre | — (aucune suggestion) | — |

Chaque type a sa teinte et son icône, reprises partout où l'appareil apparaît.

### Intervalle et fréquence

- Un entretien a **un seul intervalle** : un nombre entier de mois calendaires entre deux échéances, de 1 à 120 (`intervalMonths`),
  ou aucun (« Sans période »). Il n'y a pas d'autre représentation : 12 mois, c'est « 1 an », et rien d'autre ne le dit.
- Les fréquences de l'interface (1 mois, 3 mois, 6 mois, 1 an, 2 ans, Autre, Aucune) ne sont qu'une **présentation** de ce nombre,
  calculée côté interface : 1, 3, 6, 12 et 24 ont leur libellé, tout autre nombre s'affiche « Autre : n mois » (ou « n ans » s'il est
  un multiple de 12).
- Dans le formulaire d'un entretien, la **Fréquence** est choisie d'abord, sur **une seule ligne** (contrôle
  segmenté de sept choix, libellés courts, sans retour à la ligne ni troncature dès 320 px) : 1 mois, 3 mois, 6 mois,
  1 an (défaut), 2 ans, Autre, Aucune (« Sans période »). Le **mode de planification** s'affiche dessous. À l'édition,
  une durée de 1, 3, 6, 12 ou 24 mois rouvre le préréglage correspondant ; toute autre durée rouvre « Autre » avec le
  nombre et l'unité.
- **Sans période** : une intervention ponctuelle, sans rythme fixe (piles, ampoule, joint). Elle n'a ni échéance, ni
  mode de planification, ni ancrage, ni état « À renseigner » ; elle ne passe jamais « En retard ».
  On la crée comme les autres et on l'enregistre avec « Ajouter une intervention » (date, notes) ; le mémo et l'historique
  restent disponibles. L'écran affiche « Sans période » (badge neutre) puis « Dernier : <date> », ou « Jamais
  enregistré ». Dans la liste d'un appareil, elle vient après les entretiens avec échéance : le dernier réalisé le
  plus récemment d'abord, puis ceux jamais enregistrés, par nom.
  - Repasser d'une période à « Sans période » efface le mode de planification, l'ancrage, l'intervalle et la
    date de départ ; l'historique est conservé.
  - Passer de « Sans période » à une période inclut l'entretien dans le calcul : échéance = dernier enregistrement
    + période ; sans enregistrement, l'entretien est « À renseigner » (« Après la dernière fois ») ou suit sa grille à
    partir d'aujourd'hui (« À date fixe ») : l'application ne devine jamais de date.

### Mode de planification (échéance)

Deux modes, au choix pour chaque entretien dont la fréquence est 1 mois, 3 mois, 6 mois, 1 an, 2 ans ou Autre
(en mois ou en ans ; seule « Sans période » n'a pas de planification) :

- **Après la dernière fois** (défaut) : échéance = date de la dernière intervention + période. Faire l'entretien
  plus tôt ou plus tard décale le suivant. Convient à un filtre, un détartrage.
- **À date fixe** : l'entretien revient toujours à la même date du calendrier (le 1er de chaque mois, le
  1er octobre de chaque année…), que l'entretien précédent ait été fait en avance ou en retard.

Règles de « À date fixe » :

- Intervalles : tout nombre de mois de 1 à 120 (1 mois, 3 mois, 6 mois, 1 an, 2 ans, « Autre : tous les n mois / ans »). Seule
  « Sans période » n'a pas de grille : la passer depuis « À date fixe » remet « Après la dernière fois »
  et efface l'ancrage. Passer d'une fréquence à une autre en restant en « À date fixe » conserve le mode (le jour du
  mois seul pour 1 mois, une date pour toutes les autres fréquences : la date saisie est gardée quand elle reste
  valable ; de mensuel vers les autres le champ date est vide, vers mensuel le jour de la date est repris).
- Ancrage : **mensuel** : le **jour du mois** (1–31) seul. **Toutes les autres fréquences** (3 mois, 6 mois, 1 an,
  2 ans, Autre) : une **date** choisie avec un sélecteur de date (champ natif, vide à l'ouverture, obligatoire :
  « Choisissez la date »), de 2000-01-01 à aujourd'hui + 10 ans (le passé est autorisé ; borne du contrat API sur
  l'année d'ancrage, 2000–2100). Cette date est l'échéance de référence. Pour 3 mois, 6 mois et 1 an seuls le jour et le
  mois comptent (le 1er octobre 2026 ou 2027 donnent la même grille ; 3 mois ancrés en janvier : janvier, avril,
  juillet, octobre) ; pour « 2 ans » et les « Autre » dont l'intervalle ne divise pas 12 (7 mois, 18 mois…) l'année compte aussi, car le mois seul ne dit pas quelle année tombe
  l'échéance (« tous les 2 ans à partir de 2027 » n'est pas « à partir de 2028 »). L'API reçoit toujours le jour, le mois
  (sauf pour 1 mois) et, quand 12 n'est pas un multiple de l'intervalle (24, 7…), l'année (`anchorDay`, `anchorMonth`,
  `anchorYear`) : le sélecteur est une présentation de l'ancrage. **L'année d'ancrage est requise si et seulement si 12 n'est
  pas un multiple de l'intervalle** ; une année envoyée pour un intervalle qui divise 12 est ignorée (non enregistrée). À l'édition, le champ s'ouvre sur la prochaine occurrence de la grille (3 mois, 6 mois, 1 an) ou sur la
  date de référence enregistrée (2 ans, Autre) ; tant que la date n'est pas modifiée, l'ancrage enregistré est renvoyé tel
  quel (un ancrage au 31 n'est pas ramené au 30). Les occurrences sont « première échéance + k × période » : tous les n
  mois (24 pour « 2 ans »). Le jour est obligatoire pour tout intervalle, le mois dès que l'intervalle dépasse 1 mois, même
  pour « Autre » de 12 mois.
- Un entretien **couvre l'occurrence de la grille la plus proche de sa date** (la prochaine à égalité) ; l'échéance
  est l'occurrence suivante. Elle ne dépend que de la date de la dernière intervention : modifier ou supprimer un
  enregistrement la recalcule. 1 mois au 1er : fait le 29/09 ou le 05/10 → échéance le 01/11. 1 an au
  1er octobre : fait le 15/06 → échéance le 01/10 de l'année suivante ; fait le 15/03 (plus de six mois avant) → il
  couvre le 1er octobre précédent, l'échéance reste le 01/10 de cette année.
  « 2 ans » à partir du 1er octobre 2027 : fait le 20/09/2027 → échéance le 01/10/2029 ; « Autre » tous les 18 mois à
  partir du 15 janvier 2026 (15/01/2026, 15/07/2027, 15/01/2029…) : fait le 01/02/2026 → échéance le 15/07/2027.
- Plusieurs occurrences manquées : un seul entretien remet à jour, aucun rattrapage n'est réclamé.
- Fin de mois : le jour est ramené au dernier jour des mois plus courts (31 → 28/29/30) sans dériver ensuite ;
  l'ancrage au 29 février est accepté (28 février les années non bissextiles), le 30 février est refusé.
- **Jamais réalisé** (aucune intervention) : l'application ne devine **jamais** de date (plus de « création + 30 jours »,
  ni de « Je ne sais pas » / « Plus ancien » / « Mois précis »).
  - « Après la dernière fois » : **pas d'échéance**. L'entretien est dans l'état neutre **« À renseigner »** (badge neutre à la
    place du statut et de l'échéance ; ni statut, ni compteur, ni score) jusqu'à sa première intervention.
  - « À date fixe » : l'échéance est la **première date de la grille à partir d'aujourd'hui** (aujourd'hui inclus). Exemple :
    tous les mois le 9, un 18 décembre → 9 janvier. Une date de référence passée saisie dans le formulaire ne fait que fixer la
    grille : elle ne rend pas l'entretien en retard.
  - Date de la dernière intervention (champ facultatif de la configuration initiale P06, et seul moyen de la donner à la création
    par l'API : `lastInterventionDate`) : un enregistrement est créé à cette date exacte, sans note, puis règle générale (une date
    ancienne rend l'entretien en retard par le calcul habituel). Ni futur, ni avant 1900. Vide = aucune intervention.
  - Le formulaire d'entretien (M4) n'a pas ce champ : un entretien créé depuis M4 n'a aucune intervention (« À renseigner », ou
    la grille à partir d'aujourd'hui), et le bouton « Ajouter l'entretien et encoder une intervention » ouvre ensuite la fenêtre
    d'intervention de l'entretien créé (annuler laisse l'entretien créé). L'aperçu « Prochaine échéance » (API) affiche
    « À renseigner » quand il n'y a pas de date.
- La fenêtre « À faire » vaut 10 % de l'écart entre l'échéance et l'occurrence suivante (73 à 74 jours pour « 2 ans »).
- On peut changer de mode à tout moment ; l'échéance se recalcule d'après l'historique. Repasser en « Après la
  dernière fois » efface l'ancrage.

### Statuts d'entretien

- **En retard** : échéance dépassée
- **À faire** : échéance dans la fenêtre « à faire », soit 10 % de la période de l'entretien (3 à 4 jours pour 1 mois, 9-10 pour 3 mois, 18 pour 6 mois, 37 pour 12 mois ; minimum 1 jour)
- **À jour** : échéance au-delà de cette fenêtre

Le statut d'un appareil ou d'une maison est celui de son entretien le plus urgent.

**Dates sans fuseau (R1).** Une date d'échéance ou d'intervention (et la date d'installation d'un appareil) est un
**jour de calendrier sans heure ni fuseau** : elle ne se décale jamais. « Aujourd'hui » est la **date locale de
l'utilisateur**, calculée par son navigateur et envoyée à l'API (paramètre `today`) : le jour change à minuit chez
l'utilisateur, pas à minuit UTC. Deux utilisateurs de fuseaux différents voient donc le même entretien passer « en
retard » à des heures différentes ; c'est assumé. Un client sans navigateur (clé API, MCP, tâches planifiées, démo)
n'envoie pas `today` : l'API prend la date UTC du jour, et refuse (400) une valeur à plus de 2 jours de cette date. Les
instants réels (création, connexion, journaux) restent en UTC, avec leur heure.

**Appareil archivé (#598).** Archiver un appareil (propriétaire et collaborateur en écriture) le sort des listes par défaut, des statuts,
des compteurs, du score, de l'état de la maison, de l'accueil et de la section « À renseigner » : c'est comme s'il n'existait pas. Son
historique, ses mémos et ses coûts sont conservés et consultables ; sa fiche est en lecture seule (aucune écriture : 409 `device_archived`),
sauf « Réactiver » et « Supprimer ». Ses entretiens n'ont ni échéance ni statut (`none`) : seule la dernière intervention est affichée. Réactiver
l'appareil le remet partout, les échéances étant toujours dérivées de l'historique (un entretien en retard au moment de l'archivage l'est
toujours s'il n'a pas été fait depuis). Les appareils archivés figurent dans les exports (`archivedAt`) ; supprimer l'appareil ou la maison les
supprime avec leur historique. La page d'une maison les liste sous les appareils actifs (section repliée « Appareils archivés (n) », masquée si n = 0).

Un entretien **sans période** ou **« À renseigner »** (période, « après la dernière fois », aucune intervention) n'a pas de
statut : il est ignoré par le statut d'un appareil, d'une maison et de l'icône de l'app, par leurs compteurs (en retard / à
faire / à jour), par l'accueil. Un appareil, une maison ou une app qui n'a que des entretiens sans statut a
un statut neutre (« pas de statut connu »), jamais « À jour ». Ces entretiens affichent un badge neutre (« Sans période »,
« À renseigner ») à la place du statut et de l'échéance.

### Interface

- Web responsive : mobile, tablette et desktop (points de rupture 640 et 1024 px) ; barre
  d'onglets en bas d'écran sur mobile
- Français et Anglais (i18n)
- Thème **Clair / Sombre / Système** (Système par défaut), choisi dans le compte et appliqué dès le
  premier affichage
- L'icône de l'app (logo du header et favicon) prend la couleur du statut global — le plus
  urgent de toutes les maisons visibles ; icône neutre tant que ce statut n'est pas connu
- Polices servies par l'application elle-même : aucune ressource chargée depuis un tiers
- Le rendu attendu de chaque écran (pages, popups, tokens, états) est décrit par
  [`specs/ux/`](ux/README.md), référence visuelle unique

### Sécurité

- Mot de passe : 8 à 72 caractères (72 octets UTF-8 au plus), majuscule, minuscule, chiffre, caractère spécial
- Token JWT d'accès conservé en mémoire seulement (aucun secret dans le stockage du navigateur ; seul un indicateur de session
  `houseflow_session` est gardé en localStorage pour savoir s'il faut tenter un refresh au démarrage)
- Refresh token en cookie HttpOnly : la session survit au rechargement ; avec « Se souvenir de moi » le cookie dure 365 jours, sinon
  c'est un cookie de session

### UX

- Accueil centré sur « ce qu'il y a à faire » : tous les entretiens en retard et à faire, toutes
  maisons confondues, avec « Ajouter une intervention » (fenêtre de l'intervention, date du jour préremplie)
- Appareils triés par priorité : en retard → à faire → à jour
- Historique des entretiens trié par date (plus récent en haut)
- Fil d'Ariane de navigation (lien « ‹ Parent » sur mobile)
- Squelettes pendant les chargements ; aucune valeur par défaut affichée avant la réponse

---

## Hors scope MVP

- Paiement / abonnement
- Partage / collaboration
- Emails / notifications
- Upload fichiers
- Application mobile native

---

## Phase 2 : Collaboration

### Système d'invitation

- Invitation par **email + rôle**, matérialisée par un **lien partageable** : aucun email n'est
  envoyé, l'invitant copie le lien
- Si la personne a déjà un compte → elle accepte l'invitation et est ajoutée à la maison
- Si la personne n'a pas de compte → le lien la redirige vers la création de compte, puis l'ajoute automatiquement à la maison
- Une invitation a une durée de validité (7 jours par défaut)
- Une invitation peut être renvoyée (nouveau lien) ou annulée par le propriétaire ; un
  collaborateur RW peut faire de même pour les invitations de locataire
- La personne invitée peut accepter ou refuser l'invitation

### Rôles et permissions

Chaque maison a un **propriétaire** (le créateur) et peut avoir des **membres** : collaborateur
en lecture/écriture, collaborateur en lecture seule, ou locataire.

La matrice détaillée des permissions fait partie de l'architecture et vit dans
[`architecture.md`](architecture.md) § *Modèle d'autorisation (RBAC)*, au plus près de son
implémentation et de ses tests. Elle n'est pas recopiée ici.

**Collaborateur RW et locataires** : un collaborateur en lecture/écriture peut inviter un
locataire — et seulement un locataire ; tout le reste de la gestion des membres (inviter un
collaborateur, changer un rôle, retirer un membre) reste réservé au propriétaire.

**Locataire configurable** : par défaut, un locataire peut enregistrer une intervention (`canLogInterventions`, que le
propriétaire peut retirer) et ne voit pas les coûts ni les prestataires (`canViewCosts`, que le propriétaire peut accorder).

### Modèle de données

```
User
 └── House (propriétaire = User.Id)
      ├── HouseMember (userId, houseId, role, canLogInterventions, canViewCosts)
      │    role: Owner | CollaboratorRW | CollaboratorRO | Tenant
      └── Invitation (houseId, email, role, token, expiresAt, createdByUserId, status)
           status: Pending | Accepted | Expired | Revoked | Declined
```

- `HouseMember` : table de jointure entre User et House, avec le rôle
- Le propriétaire a toujours un enregistrement HouseMember avec role=Owner
- `canLogInterventions`, `canViewCosts` : booléens, uniquement pertinents pour les locataires (le premier vaut vrai par défaut, le second faux)
- `Invitation` : contient un token unique (UUID) utilisé dans le lien d'invitation

### Interface

- **Gestion des membres** : depuis la page d'une maison (fenêtre « Membres ») — membres, rôles,
  invitations en attente. Un collaborateur RW l'ouvre en mode restreint (membres en lecture seule,
  invitation de locataires uniquement)
- Les cartes de maison signalent une maison **partagée avec moi** (dont je ne suis pas propriétaire)
- Le dashboard des collaborateurs/locataires montre les mêmes états que le propriétaire (sauf coûts masqués pour les locataires)
- Pas de notification in-app pour les invitations

### Hors scope Phase 2

- Envoi d'email automatique (les liens sont partagés manuellement)
- Notifications in-app
- Transfert de propriété d'une maison
- Rôles personnalisés

---

## Au-delà de la Phase 2

Le backlog ne vit pas dans ce fichier : il vit dans les
[issues GitHub](https://github.com/BarbeRouss/HouseFlow/issues). Les lots qui figuraient ici
(notifications, premium/Stripe, enrichissement) y ont chacun leurs issues, ouvertes ou fermées
selon ce qui a été décidé.

Ce document décrit le **périmètre produit** : ce que l'application est censée faire et ce qu'elle
a explicitement choisi de ne pas faire. Pas son avancement.
