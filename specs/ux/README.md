# Handoff : Refonte UI HouseFlow (hi-fi)

## Vue d'ensemble
Cette refonte **visuelle** complète la refonte UX déjà implémentée (spec v2). Elle vise des écrans plus chaleureux et plus lisibles, en clair et en sombre, du mobile au desktop. Le parcours, les règles métier et les routes **ne changent pas**, sauf les points listés dans la section « Écarts avec la spec v2 ».

## Les fichiers de design
Les fichiers HTML de ce dossier sont des **références de design** : ils montrent le rendu et le comportement attendus, ce n'est pas du code à copier. Le travail consiste à **recréer ces écrans dans le code existant** : Blazor (`src/HouseFlow.Web`), Tailwind avec des tokens sémantiques dans `Styles/app.input.css`, et les composants partagés C1 à C8 de la spec v2.

Les fichiers s'ouvrent directement dans un navigateur, hors ligne :

| Fichier | Contenu |
|---|---|
| `ecrans-houseflow.html` | **Référence principale.** Les 15 pages, chacune en mobile 390 / tablette 768 / desktop 1280, clair et sombre. Sommaire en tête. |
| `popups-houseflow.html` | Section 4 : les modales M1 à M7, le toast C5 et le panneau mobile. Les autres sections de ce fichier sont des étapes intermédiaires : **en cas de doute, `ecrans-houseflow.html` fait foi.** |
| `spec-refonte-v2.html` | Spec fonctionnelle (règles R1 à R7, composants C1 à C8, états, rôles). Elle reste la source de vérité pour le **comportement**. |
| `assets/` | Icône de l'app (8 SVG). |

**Ordre de priorité en cas de conflit :** ce README, puis `ecrans-houseflow.html`, puis `popups-houseflow.html`, puis `spec-refonte-v2.html`.

**Maquettes HTML non redessinées (#489) :** elles montrent encore « C'est fait », « Fait à une autre date » et « Ajouter des détails ». Le bouton de ligne est désormais « Ajouter une intervention » (voir C3, C5, M3 et les décisions 6 et 7 ci-dessous) : le README prime.

Les arbitrages pris en implémentant cette maquette (textes légaux figés, footer partout, couleur du badge de nav, badge « Partagée »…) sont listés dans [`docs/design/01-refonte-ux.md`](../../docs/design/01-refonte-ux.md) § 6 ; ils l'emportent sur les maquettes.

## Fidélité
**Hi-fi.** Couleurs, typographie, espacements, rayons et textes sont définitifs. Seules les données sont fictives (Marc Renard, Maison de Namur…).

---

## Écarts avec la spec v2 (à implémenter)
1. **Pas de photo de maison.** Chaque maison reçoit une **couleur** à la création, prise en rotation dans la palette « Couleurs de maison » ci-dessous. Elle est stockée côté API (`House.colorKey`) et s'affiche en bandeau de carte, en bandeau de page (P09) et dans l'invitation (P04).
2. **P06 : chaque équipement coché affiche 3 champs**, dans cet ordre :
   - **Nom de l'entretien** : pré-rempli depuis le catalogue, modifiable, requis, 100 caractères maximum. S'il est vidé, il reprend la valeur par défaut quand on quitte le champ.
   - **Fréquence** : liste 3 mois / 6 mois / 1 an / 2 ans, pré-remplie depuis le catalogue.
   - **Date de la dernière intervention** (facultatif, #478) : un champ date natif (`data-testid` `setup-last-{id}-date`, cible tactile 44 px), vide par défaut ; vide = aucune intervention, l'application ne devine pas de date (l'entretien est « À renseigner »). Enregistrer est bloqué si la date est dans le futur (« La date ne peut pas être dans le futur ») ou avant 1900. Plus de choix « Je ne sais pas » / « Date précise ».
3. **P11 Compte : une seule colonne de 720 px, sans menu latéral.** Les ancres `#profil`, `#preferences`, etc. restent dans l'URL.
4. **Icône de l'app : maison-calendrier dont une case prend la couleur du statut** (détails dans la section Assets).
5. **Mode sombre** complet, piloté par la préférence Thème de P11 (Clair / Sombre / Système, « Système » par défaut).
6. **P07 n'a plus de menu ⋯** (#489) : son seul contenu était « Fait à une autre date… », remplacé par le bouton de ligne. Sur P10, le menu ⋯ (modifier / supprimer l'entretien) reste visible à toutes les largeurs.
7. **« Ajouter une intervention » remplace « C'est fait »** (#489) : icône `plus` + libellé sur toutes les largeurs, le libellé court « Intervention » sous 640 px, l'icône seule (44 × 44, `aria-label` conservé) sous 360 px. Le bouton ouvre M3 ; rien n'est enregistré par le tap seul.
8. **M2 ne crée plus d'entretien** (#461) : plus de « Dernière intervention » ; P10 propose l'entretien suggéré (voir Pages et Popups).

---

## Design tokens

### Typographie
- **Titres :** Bricolage Grotesque, graisses 600 et 700, **auto-hébergée** (`wwwroot/fonts`, jamais chargée depuis Google Fonts : ce serait transmettre l'IP du visiteur à un tiers). Réglages : letter-spacing −0,02 à −0,028 em, `text-wrap: balance`.
- **Texte et interface :** Instrument Sans, graisses 400, 500, 600 et 700, auto-hébergée elle aussi.
- **Icônes :** Lucide, déjà utilisé dans le code.

| Rôle | Mobile | Tablette | Desktop | Style |
|---|---|---|---|---|
| Titre du hero P01 | 38 | 52 | 56 | Bricolage 700, line-height 1.02 |
| H1 d'une page de l'app | 30 | 38 | 44 | Bricolage 700, line-height 1.05 |
| H1 d'un formulaire (auth, setup) | 28 | 32 | 34 | Bricolage 700, line-height 1.1 |
| H2 d'une section | 22 | 22 | 22 | Bricolage 600 |
| Corps de texte | 16 | 16 | 16 | Instrument 400, line-height 1.5 |
| Titre d'une ligne | 16 | 16 | 16 | Instrument 600 |
| Méta, sous-titre | 14 | 14 | 14 | Instrument 400, couleur `muted` |
| Libellé de section (EN RETARD…) | 13 | 13 | 13 | 700, majuscules, letter-spacing .06em |
| Pastille, badge | 12–13 | | | 600–700 |

**Règle mobile :** les champs de saisie sont en **16 px minimum**, pour éviter le zoom automatique d'iOS.

### Couleurs : clair / sombre
| Token | Clair | Sombre | Usage |
|---|---|---|---|
| `background` | `#f7f5f1` | `#121117` | Fond de page (beige chaud, pas de gris froid) |
| `card` | `#ffffff` | `#1c1b22` | Cartes, listes, header |
| `foreground` | `#18171f` | `#f2f0f6` | Texte |
| `muted-foreground` | `#57545f` | `#a9a5b3` | Texte secondaire |
| `border` | `#e9e5de` | `#2c2a34` | Bordure des cartes, piste de l'anneau |
| `input` | `#d9d3c9` | `#3d3a47` | Bordure des champs et des boutons secondaires |
| `divider` | `#f0ece6` | `#26242d` | Séparateur entre les lignes |
| `surface-soft` | `#fbfaf7` | `#18171d` | En-tête de tableau |
| `input-bg` | `#ffffff` | `#16151b` | Fond des champs |
| `segment` | `#f0ede7` | `#26242d` | Fond des contrôles segmentés, barre de navigateur |
| `primary` | `#6366f1` | `#6366f1` | Fond des boutons principaux, anneau, cases cochées |
| `primary-text` | `#4338ca` | `#a5b4fc` | Liens, onglet actif, bouton « Ajouter une intervention » en contour |
| `primary-soft` | `#eef0ff` | `#27274f` | Fond de l'onglet actif, badge ADMIN |
| `brand-panel` | `#6366f1` | `#4f46e5` | Panneau de P02 |
| `late` / `late-soft` | `#b91c1c` / `#fef2f2` | `#f87171` / `#3b1a1e` | En retard (R1) |
| `due` / `due-soft` | `#a35200` / `#fff7ed` | `#fbbf24` / `#352710` | À faire (R1) |
| `ok` / `ok-soft` | `#15803d` / `#f0fdf4` | `#4ade80` / `#12301d` | À jour (R1) |
| `destructive` | `#dc2626` | `#dc2626` | Boutons de suppression, badge de la nav |
| `destructive-border` | `#fecaca` | `#5b2328` | Bordure de la section « Supprimer mon compte » |

Le texte sur `primary` est toujours `#ffffff`.

### Couleurs par type d'appareil (tuile d'icône)
Une teinte par type. La tuile et l'icône en sont dérivées :

| Type | Teinte | Icône Lucide |
|---|---|---|
| Chaudière / chauffage | `#ea580c` | `flame` |
| Poêle à bois | `#dc2626` | `flame-kindling` |
| VMC | `#0284c7` | `wind` |
| Chauffe-eau | `#2563eb` | `droplets` |
| Détecteur de fumée | `#ca8a04` | `alarm-smoke` |
| Pompe à chaleur | `#16a34a` | `fan` |
| Autre | `muted` | `wrench` |

- **Clair :** fond = 14 % teinte + 86 % blanc ; icône = 84 % teinte + 16 % noir.
- **Sombre :** fond = 26 % teinte + 74 % `card` ; icône = 60 % teinte + 40 % blanc.
- En CSS : `color-mix(in srgb, <teinte> 14%, white)`, etc.

### Couleurs de maison (bandeau)
Palette en rotation : `#6366f1`, `#ea580c`, `#16a34a`, `#0284c7`, `#ca8a04`, `#db2777`.
- **Clair :** fond = 20 % teinte + blanc ; texte et icônes = 62 % teinte + noir.
- **Sombre :** fond = 34 % teinte + `card` ; texte et icônes = 50 % teinte + blanc.
- **Pastilles posées sur le bandeau :** `rgba(255,255,255,.78)` en clair, `rgba(0,0,0,.28)` en sombre.
- **Décor :** icône `house` à 22 % d'opacité, en haut à droite.

### Rayons
- Pastilles et badges : 99 px
- Champs : 10 px (9 px pour les listes déroulantes compactes)
- Boutons : 10 px (44 px de haut) ; boutons pleine largeur : 12 px (≈ 50 px de haut)
- Tuile d'icône : 12–13 px (44–46 px) ; 20 px pour la tuile de 72 px (P10)
- Cartes et listes : 16 px ; bandeau de maison : 18 px
- Modales : 20 px ; panneau mobile : 22 px en haut

### Ombres
- Cartes : **aucune**, seulement une bordure `border` de 1 px.
- Aperçu de P01 : `0 34px 70px -30px rgba(40,30,20,.45)` en clair, `rgba(0,0,0,.8)` en sombre, plus un anneau de 1 px en `border`.
- Bouton principal du hero : `0 8px 18px -8px rgba(99,102,241,.7)`.
- Modales : `0 30px 60px -20px rgba(0,0,0,.4)`. Fond assombri : `rgba(24,23,31,.45)`.
- Toast : `0 18px 40px -12px rgba(0,0,0,.45)`, fond `#18171f` dans les deux thèmes.

### Espacement
- **Marge horizontale de page :** 20 px (mobile), 32 px (tablette), 40 px (desktop).
- **Largeur de contenu :**
  - pages de l'app : max 1000 px ;
  - P11 et pages légales : 720 px ;
  - auth et setup : 520 px (connexion : 400 px) ;
  - P06 : 1160 px.
- Espacement entre blocs : 26 px. Dans une liste : lignes avec un padding de 14 px × 16 px, séparateur `divider` de 1 px.
- **Zones tactiles : 44 px minimum partout.**

---

## Points de rupture (R7)
| Largeur | Changements |
|---|---|
| < 640 px | Header réduit (logo seul, 56 px) et **barre d'onglets en bas** (Accueil · Maisons · Compte, 64 px). Une colonne. Boutons des formulaires empilés, action principale en haut. Échéance sous le titre dans les lignes. Fil d'Ariane remplacé par un lien « ‹ Parent ». Colonnes secondaires masquées (pastille de statut, prestataire, date de l'historique), leur contenu passant dans la ligne de méta. |
| 640–1023 px | Header complet (64 px). Cartes de maisons sur 2 colonnes. Hero P01 centré, aperçu incliné vers l'arrière (`perspective(1800px) rotateX(9deg) scale(.97)`). P02 sans panneau indigo. P06 sur une colonne, échéancier sous la liste. |
| ≥ 1024 px | Cartes sur 3 colonnes. Hero P01 sur 2 colonnes (440 px + reste), aperçu `perspective(2200px) rotateY(-9deg) rotateX(3deg)`. P02 avec panneau indigo de 520 px. P06 avec l'échéancier à droite (340 px). |

---

## Composants (mise à jour visuelle de C1 à C8)

**C1 Header (≥ 640 px).** Hauteur 64 px, fond `card`, bordure basse `border`.
- Logo (icône de statut 28 px + « HouseFlow » en Bricolage 700 19 px).
- Entrées : icône Lucide 17 px + libellé 15/600, padding 8 px × 14 px, rayon 9 px.
- Entrée active : fond `primary-soft`, texte `primary-text`. Inactive : texte `muted`.
- Badge sur Accueil : `destructive`, texte blanc 12/700.
- Avatar de 36 px à droite, initiales 13/700.

**C2 Barre d'onglets (< 640 px).** Hauteur 64 px. 3 entrées égales : icône 21 px + libellé 12/600. Entrée active en `primary-text`. Badge 11/700 décalé en haut à droite de l'icône.

**C3 Ligne d'entretien.**
- Tuile 44 px (couleur du type) ; titre 16/600 ; méta « appareil · maison » 14 `muted`, sur une ligne avec ellipse.
- Échéance 15/600 dans la couleur du statut : colonne à droite au-dessus de 640 px, ligne sous le titre en dessous (13/600).
- **Bouton « Ajouter une intervention »** (`data-testid="add-intervention"`) : 44 px de haut, icône `plus` + libellé 14/600 (EN « Add an intervention ») ; sous 640 px le libellé court « Intervention » (même icône), sous 360 px l'icône seule 44 × 44 (`aria-label` conservé) pour laisser lisibles le statut et le nom. Il **ouvre M3** pour cet entretien, sans rien enregistrer. Un lecteur n'a pas de bouton.
  - En retard : **plein**, fond `primary`, texte blanc.
  - Sinon : **contour**, fond `card`, bordure `input`, texte `primary-text`.
- Menu `ellipsis` de 32 × 44 px, **sur P10 seulement** (modifier / supprimer l'entretien) : P07 n'en a pas.
- Sur P10, la tuile est remplacée par un point de 10 px dans la couleur du statut, et la méta affiche la fréquence.
- **Entretien sans période** (P10 seulement : P07 ne liste que ce qui est à traiter) : point `input` (neutre) et, à la place de la
  fréquence, une pastille neutre « Sans période » (point de 7 px + libellé 12/600, fond `muted`) ; la colonne d'échéance affiche
  « Dernier : 8 oct. 2026 » ou « Jamais enregistré » en 15/600 `muted-foreground`. Jamais d'échéance, de « dans n j » ni de
  « en retard ». « Ajouter une intervention » reste en contour. Dans M4, « Sans période » est la dernière option de la liste de fréquence
  (EN « No period ») ; elle masque la planification, l'ancrage et « Prochaine échéance ».
- **Entretien « À renseigner »** (#478 : une période en « Après la dernière fois », aucune intervention, donc aucune échéance) : la fréquence reste affichée et la
  colonne d'échéance affiche le badge neutre « À renseigner » (EN « To fill in ») en 15/600 `muted-foreground`, point `input` ; ni statut, ni « dans n j », ni « en retard ».
  Il passe après les entretiens avec échéance dans la liste d'un appareil.
- Sur la ligne d'un appareil (P09) sans aucun statut (ni en retard, ni à faire, ni à jour), en `muted-foreground` à la place de
  la pastille de statut et de la fraction (sur mobile, à la place de « {statut} · x/y à jour ») : « À renseigner » (EN « To fill in »)
  dès qu'un entretien est « À renseigner » (même texte que les listes d'entretiens, sans nombre ni complément), sinon « Sans période »
  quand il n'a que des entretiens sans période, sinon « Aucun entretien ». Avec au moins un statut, rien ne change : pire statut et
  « x/y à jour », les entretiens « À renseigner » n'entrent pas dans la fraction. Les données viennent de `toFillCount`.

**C4 Carte de maison.**
- Bandeau de 104 px à la couleur de la maison, avec les icônes de ses appareils (pastilles de 32 px) et le badge « Partagée » (`users`) si la maison est partagée.
- Dessous : nom 17/600, « ville · n appareils », pastille de statut (point de 7 px + libellé 13/600 sur fond `*-soft`) et fraction « x/y à jour ».
- Maison sans aucun statut : pastille neutre « À renseigner » (EN « To fill in ») si au moins un de ses entretiens est « À renseigner »
  (`toFillCount` > 0), sinon « Aucun entretien » (y compris quand elle n'a que des entretiens « Sans période »). Sans nombre ni complément.

**C4 Ligne d'appareil (P09).** Tuile 46 px, nom, méta, pastille de statut, fraction, chevron.

**Anneau de score.**
- SVG, rayon 44 dans une boîte de 104, trait de 12 : piste `border`, progression `primary`, extrémités arrondies, départ à −90°.
- Fraction au centre en Bricolage 700.
- Tailles : 64 px (P07), 56 px (P09), 104 px (aperçu).

**C5 Toast.**
- Fond `#18171f` (identique en sombre), rayon 14, pastille de succès de 26 px (`#22c55e`, icône `check`).
- Titre 15/600 et sous-titre « Prochaine échéance : … » 13 en `#c9c6d0`.
- Après l'enregistrement d'une intervention (M3) : « Intervention enregistrée » (+ « Prochaine échéance : … »), sans action — la fenêtre était l'étape de confirmation. « Annuler » n'existe que pour une suppression d'enregistrement.
- Position : en bas au centre sur desktop ; sur mobile, 12 px au-dessus de la barre d'onglets.

**C6 États asynchrones.** Aucune valeur par défaut affichée avant la réponse (spec C6).
- Squelettes : fond `border`, pulsation d'opacité 1 → 0,5 sur 1,2 s.
- Squelette en ligne (#488), variante `Inline` (un `span` `inline-block`, à placer dans une ligne de texte) : « Prochaine échéance » de **M4** (`type-next-due`) et échéancier de **P06** (`setup-preview-due`, une ligne par entretien). Pendant l'appel d'aperçu (`POST /maintenances/preview`, y compris les 300 ms d'attente), le libellé reste affiché et un squelette de 7 rem de large remplace seulement la valeur : « Prochaine échéance : ▒▒▒▒▒ ». Il est un peu moins haut que la ligne de texte (hauteur de ligne conservée), donc la ligne ne change pas de hauteur à l'arrivée de la valeur. La zone porte `aria-busy="true"` et `aria-live="polite"` (la valeur arrivée est annoncée), le squelette est `aria-hidden`, l'animation s'arrête avec `prefers-reduced-motion`. Seule la dernière requête met à jour l'affichage. En erreur ou hors ligne, le squelette disparaît et la ligne n'est pas affichée (saisie et enregistrement restent possibles). Aucun appel (« Sans période », « Après la dernière intervention », formulaire incomplet) : pas de squelette. En P06 un seul appel groupé sert tous les entretiens : ils passent tous en squelette ensemble.
- **Règle (#517) : toute donnée issue de l'API a un squelette ; jamais de valeur par défaut avant la réponse.** Badge et étiquette d'état d'un entretien / appareil / maison (« À renseigner », « Sans période », « Aucun entretien », statut), fraction « x/y à jour », compteurs, échéance et « dans n j » / « en retard de n j », score, titres de sections « À renseigner (n) » : rendus **uniquement** après la réponse ; avant, un squelette. Une zone chargée passe par `AsyncSection` (aperçus M4 / P06 : leur mécanisme `Inline`), sans composant de chargement parallèle.
- **Tailles** (composant `Skeleton`, paramètre `Size`, hauteur de la vraie valeur ; `Width` / `Height` explicites restent prioritaires) :

  | Valeur | Largeur | Hauteur | Forme |
  | --- | --- | --- | --- |
  | Badge d'état (`SkeletonSize.Badge`) | 5 rem | 24 px | pilule |
  | Jours / échéance (`Days`) | 4 rem | 15 px | ligne |
  | Fraction « x/y à jour » (`Fraction`) | 3 rem | 13 px | ligne |
  | Titre de section avec compteur (`SectionTitle`) | 8 rem | 13 px | ligne |
  | Ligne de liste (`SkeletonRows`) | 100 % | 72 px mini (padding 14 × 16) | ligne C3 / C4, tuile 44 px en option |

- **Nombre de lignes** : celui du dernier chargement réussi de la même liste dans la session (`SkeletonCountCache`, mémoire de l'onglet, rien en stockage persistant), 3 la première fois, de 1 à 12 (une liste vide donne 1 ligne : pas de saut quand le bloc « vide » arrive).
- **Rechargement** (retour sur la page, action de l'utilisateur, recalcul après l'enregistrement d'une intervention) : les valeurs connues restent affichées, la ligne n'est jamais vidée, pas de second squelette (`AsyncSection.ReloadAsync`). **Erreur** : le squelette est remplacé par « Impossible de charger cette page. » + « Réessayer », jamais de squelette infini.
- **Accessibilité** : `AsyncSection` porte `aria-busy="true"` pendant le premier chargement (`false` à l'arrivée et en erreur) ; les squelettes sont `aria-hidden` ; une courte région `aria-live="polite"` réservée aux lecteurs d'écran dit « Chargement… » puis « Contenu chargé » (la liste n'est jamais lue en entier, un rechargement n'annonce rien) ; l'animation s'arrête sous `prefers-reduced-motion`.
- Pendant le chargement, l'icône de l'app est en variante `none`.

**C7 Footer.** Liens 13 px `muted` centrés : Confidentialité · Conditions d'utilisation · privacy@houseflow.cloud · © 2026 HouseFlow. Bordure haute `border`.

**C8 Bandeau CGU.** Fond `#fffbeb`, bordure basse `#fde68a`, texte `#78350f` (voir `popups-houseflow.html`, écran 3f). Il ne se ferme pas : seul « J'accepte » le retire.

**Champs.**
- 50 px de haut (44 px en compact), bordure 1 px `input`, fond `input-bg`, rayon 10, texte 16.
- Focus : bordure 2 px `primary`.
- Libellé 15/600 au-dessus ; mention « · facultatif » en 400 `muted`.

**Contrôle segmenté.** Fond `segment`, padding 3 px, rayon 10. Option active : fond `card`, texte `foreground`, ombre `0 1px 3px rgba(0,0,0,.14)`.

**Sélecteur de langue (`LocaleSwitcher`).** Contrôle segmenté `radiogroup`, un seul composant à deux rendus. Complet (P11 Préférences) : « Français » / « English » avec icône et libellé visible « Langue », enregistré sur le compte. Compact (P01, P02, P03, visiteurs) : segments « FR » / « EN » sans icône ni libellé visible (`aria-label` « Langue »), `aria-checked` sur le segment actif, `lang` sur chaque segment, 44 px de haut sous 640 px. Pour un visiteur, la langue est l'URL : le choix remplace le préfixe `/fr` / `/en` (ou l'ajoute depuis `/`), conserve la query string (`?invitation=…`, `?returnUrl=…`), n'appelle aucune API et ne stocke rien (ni cookie ni localStorage) ; le choix n'est donc pas retenu au retour sur `/`.

**Étapes (P03, P05, P06).**
- 3 barres de 4 px (`primary` jusqu'à l'étape en cours, `border` ensuite), espacées de 8 px.
- Libellés « n · Compte / Maison / Équipements » au-dessus de 640 px ; « Étape n sur 3 » à droite du logo en dessous.

---

## Pages (voir `ecrans-houseflow.html` pour chaque page, format et thème)
| ID | Route | Points visuels clés |
|---|---|---|
| P01 | `/{locale}` | Hero + aperçu du dashboard dans une **fenêtre de navigateur** (3 points, barre d'adresse `houseflow.cloud/fr/dashboard`), fondu vers `background` sur les 110 derniers px. L'aperçu est rendu avec **les vrais composants de P07 et des données de démo** (pas de capture d'écran). Au-dessus de 640 px : dashboard desktop à l'échelle 0,7. En dessous : version mobile, à plat. En-tête public : sélecteur de langue compact FR / EN dans le groupe de droite, avant « Se connecter » (« Créer un compte » reste masqué sous 640 px ; pas de débordement à 320 px). |
| P02 | `/login` | Formulaire de 400 px. Erreur en bandeau `late-soft`. Panneau indigo ≥ 1024 px : 3 lignes d'entretien en décor atténué (translucides, sans ombre, atténuées, coupées par le bord du panneau, non interactives, `aria-hidden`) puis une phrase d'accroche lisible (blanc sur `brand-panel`, AA texte large). Sélecteur de langue compact FR / EN à droite de la ligne de logo (la query `returnUrl` est conservée). |
| P03 | `/register` | Étapes. Prénom et nom sur 2 colonnes. Case CGU (24 px, cochée = `primary`). Sélecteur de langue compact FR / EN à droite de la ligne de logo (la query `invitation` est conservée) ; sous 640 px, « Étape 1 sur 3 » passe sur sa propre ligne au-dessus du stepper. |
| P04 | `/invitations/{token}` | Bandeau de la maison (150 px), « {invitant} vous invite à rejoindre », carte de rôle, boutons Rejoindre (2/3) et Refuser (1/3). |
| P05 | `/setup/house` | Tuile de 64 px à la couleur de la future maison, 2 champs, « Continuer » et « Passer ». |
| P06 | `/setup/devices` | Catalogue en cartes (bordure 2 px `primary` si coché), 3 champs par équipement coché (voir les écarts), échéancier en direct. Mobile : barre fixe en bas « n entretiens · Voir l'échéancier » + bouton « Créer ». |
| P07 | `/dashboard` | « Bonjour {prénom} », H1 « n entretiens à traiter », « dont r en retard » avec un point `late`, carte de l'anneau. Groupes EN RETARD et DANS LES 30 JOURS. Section « Mes maisons » + « Tout voir ». |
| P08 | `/houses` | H1 + lien secondaire « Voir les collaborateurs » (icône `users`, propriétaires seulement, vers P14) + « Ajouter une maison » (icône `plus`), grille de cartes. |
| P09 | `/houses/{id}` | Fil d'Ariane, bandeau de 130 px, H1 + adresse (`map-pin`), menu ⋯ (44 px), anneau + avatars des membres, liste des appareils + « Ajouter » ; sous la liste, section repliée « Appareils archivés (n) » (`<details>`, masquée si n = 0) : lignes sans état avec « Archivé le {date} », lien vers P10. |
| P10 | `/devices/{id}` | Tuile de 72 px + H1 + méta, entretiens, historique en tableau (4 colonnes ≥ 640 px) + « Total : x € ». Menu ⋯ : Modifier, **Archiver l'appareil** (confirmation non destructive, icône `archive`, « Archiver » / « Annuler »), Supprimer. Appareil archivé : bandeau « Archivé le {date} » + « Réactiver » (propriétaire et RW), fiche en lecture seule (ni modifier, ni entretien, ni intervention ; « Supprimer » reste), lignes d'entretien sans point d'état ni badge : « Dernière intervention : {date} » ou « Jamais enregistré ». |
| P11 | `/settings` | Sections empilées : Profil, Préférences (Langue, Thème), Mes données (JSON, CSV), Clés API (création : nom, portée, **expiration** 30 jours / 90 jours / 1 an (par défaut) / jamais ; ligne : « Expire le … » ou « N'expire jamais », badge « Expirée » (couleur `late`, avec la date) et « Révoquer » pour une clé expirée ; la limite de 5 ne compte pas les clés expirées ; le bloc « clé créée » rappelle l'expiration), Applications connectées (`#applications` : une ligne par application autorisée via OAuth — nom, droits, date — et « Révoquer » → M6 ; au-dessus de la liste, bloc « Connecter Claude » : URL du serveur MCP en lecture seule + « Copier » + étapes côté Claude, toujours affiché), Supprimer mon compte (bordure `destructive-border`, titre `late`). |
| P12 | `/admin` | 4 statistiques (2 × 2 sur mobile), recherche avec icône, liste d'utilisateurs + badge ADMIN. |
| P13 | toute URL | Illustration : tuile maison inclinée de −6° + pastille « ? » (cadenas pour la variante 403). « Retour à l'accueil ». |
| P14 | `/collaborators` | H1 + phrase d'intro, un bloc par maison possédée (titre vers P09, lignes membre : avatar 38 · nom + e-mail · rôle + date d'ajout, invitations en attente avec avatar pointillé). Lecture seule ; hors navigation (lien depuis P08). État vide, erreur + « Réessayer » ; sans maison possédée → P13 (403). |
| P14 / P15 | `/privacy`, `/terms` | Colonne de lecture de 720 px, H2 par section, texte 16/1.65, encart contact. **Garder les textes actuels** : ceux des maquettes sont provisoires. |
| P16 | `/oauth/authorize`, `/oauth/consent` | Connexion d'une application tierce (OAuth, ex. Claude). Session requise, sans C1/C2/C8 : logo + colonne de 520 px (comme P04/P05). `/oauth/authorize` n'affiche que « Connexion à {hôte}… ». Consentement : tuile 72 px, H1 = nom de l'application, « souhaite accéder à votre compte HouseFlow », compte connecté, droits demandés en cases cochées, hôte de retour, avertissement anti-hameçonnage (`warning-soft`), Autoriser (primary) / Refuser (outline). Lien invalide ou application inconnue : carte d'erreur, sans redirection. |

## Popups (voir `popups-houseflow.html`, section 4)
- **Structure commune :** largeur 520 px ; en-tête avec titre (Bricolage 600, 22–24) et bouton fermer (`x`) ; contenu en padding 24 ; pied de modale en fond `surface-soft` avec « Annuler » à gauche de l'action principale.
- **Sous 640 px :** panneau ancré en bas, poignée de 40 × 5 px, boutons pleine largeur.
- **Suppressions (M6, M7) :** bouton `destructive`, focus initial sur « Annuler ».
- **M7 :** bouton désactivé tant que la case n'est pas cochée et le mot de passe saisi.
- **M4 (variante B, #471) :** Nom → une **phrase à compléter** → « Prochaine échéance : … » (une ligne) → lien « + Ajouter un mémo ». La phrase est faite de deux
  `<select>` natifs stylés (accessibles, sélecteur natif sur mobile ; `aria-label` « Fréquence » et « Planification », 44 px de haut, retour à la ligne entre les deux à 320 px) :
  **« Tous les 1 an ▾ »** (`type-freq` : Tous les 1 mois, 3 mois, 6 mois, 1 an (défaut), 2 ans, Autre…, Sans période) et **« après la dernière intervention ▾ »**
  (`type-mode` : après la dernière intervention / à date fixe), masqué pour « Sans période ». « Autre… » ouvre
  « Tous les [n] [mois|ans] » sous la phrase, **prérempli à 1 mois** : la planification est affichée aussitôt et les boutons sont actifs sans saisie (vider n les désactive). Pas de phrase d'aide. En « à date fixe » : le champ Jour du mois seul pour 1 mois ; pour toutes les
  autres fréquences un seul `<input type="date">` natif (`type-anchor-date`, `aria-label`, 44 px, vide à l'ouverture, de 2000-01-01 à +10 ans, « Choisissez la date » tant
  qu'il est vide) qui remplace jour, mois et année (3 mois, 6 mois, 1 an : jour et mois comptent ; 2 ans, Autre : l'année compte aussi), ; aucune phrase de résumé sous le champ (#499 : tout vient d'être choisi au-dessus). À l'édition il s'ouvre sur la prochaine occurrence de la grille
  (3 mois, 6 mois, 1 an) ou sur la date de référence enregistrée (2 ans, Autre) ; erreurs sous le champ à l'enregistrement. Le sous-titre d'une ligne d'entretien dit « Tous les 2 ans, à partir du 1er octobre 2027 ».
  **Pas de date de dernière intervention dans M4** (elle reste dans P06) : « Prochaine échéance » n'existe qu'en « À date fixe » (#492) : première date de la grille à partir
  d'aujourd'hui, calculée par l'API (aperçu). En « Après la dernière intervention » (aucune intervention, donc aucune échéance, aucune date devinée) la ligne n'est pas affichée : ni
  squelette, ni appel d'aperçu ; elle apparaît et disparaît avec le mode « À date fixe » quand on change de planification. « À renseigner » reste le badge des listes et de P06, jamais la valeur de cette ligne. Le mémo et l'avertissement « données sensibles » n'existent que derrière « + Ajouter un mémo » (`type-memo-add`, le focus passe au champ) ;
  déplié d'emblée en modification quand l'entretien a un mémo. Pied en création : **deux boutons** « Ajouter l'entretien » (`type-save`) et « Ajouter l'entretien et encoder une
  intervention » (`type-save-intervention`) empilés (principal en haut) ; en modification un seul « Enregistrer ». Pendant l'enregistrement les deux sont désactivés (le
  spinner est sur celui qui a été cliqué) ; nom vide : les deux désactivés. Le second bouton crée l'entretien, ferme M4 puis ouvre **M3** (date du jour) pour lui,
  le focus y est rendu ; annuler M3 laisse l'entretien créé, une erreur d'enregistrement de l'intervention s'affiche dans M3.
- **M2 :** grille de 4 types (tuiles) ; **pas de « Dernière intervention »** : créer un appareil ne crée aucun entretien (#461). Le champ facultatif « Date de la dernière intervention » n'existe que dans P06.
- **P10, appareil sans entretien :** l'état vide affiche une carte « Entretien suggéré » (nom du catalogue, fréquence « tous les ans », bouton « Ajouter ») au-dessus du bouton « Ajouter un entretien » (alors secondaire). « Ajouter » ouvre M4 prérempli (nom, fréquence, « Après la dernière fois ») ; rien n'est créé avant son enregistrement. Pas de suggestion pour « Autre », pour un type hors catalogue, ni pour un lecteur ; elle disparaît dès qu'un entretien existe.
- **M3 :** suggestions de prestataires en liste déroulante sous le champ. **En création, la date est préremplie à aujourd'hui** (date du navigateur), modifiable, obligatoire, jamais dans le futur : « Enregistrer » est actif tout de suite (#489). Après « Enregistrer » : la fenêtre se ferme et le toast C5 s'affiche ; une erreur reste dans la fenêtre, qui reste ouverte ; « Annuler » ne crée rien.
- **Archivage (#598) :** « Archiver l'appareil » ouvre une confirmation courte (« L'appareil et son historique sont conservés. Ses entretiens ne sont plus suivis. Vous pourrez le réactiver. ») ; une erreur reste dans la fenêtre. « Réactiver » n'a pas de confirmation (réversible, sans perte) : erreur dans le bandeau. Écriture sur un appareil archivé ailleurs (409 `device_archived`) : message « Cet appareil est archivé : réactivez-le pour le modifier. » dans la fenêtre concernée.
- **M5 :** invitation en attente affichée avec un avatar à bordure pointillée et le lien « Renvoyer ».

---

## Assets : icône de l'app
Maison-calendrier sur une tuile `#6366f1` (rayon 28/120). Une case du calendrier prend la couleur du statut global, le plus urgent de toutes les maisons visibles (même donnée que le badge R3).

| Fichier | Quand |
|---|---|
| `assets/icon-ok.svg` / `favicon-ok.svg` | Tout est à jour. **C'est aussi l'icône fixe** : pages publiques, PWA, e-mails. |
| `icon-due.svg` / `favicon-due.svg` | Au moins 1 entretien à faire, aucun en retard. |
| `icon-late.svg` / `favicon-late.svg` | Au moins 1 entretien en retard. |
| `icon-none.svg` / `favicon-none.svg` | Statut en chargement, aucun entretien, ou onboarding. Jamais de vert avant d'avoir la donnée. |

- `icon-*` : logo du header (28 px) et tailles ≥ 32 px.
- `favicon-*` : version simplifiée (une seule case) pour le `<link rel="icon">` et les tailles < 32 px. Mettre à jour le lien à chaque changement de statut.
- À générer : PNG PWA 192 et 512 à partir de `icon-ok.svg`. Remplacer l'actuel `wwwroot/favicon.svg`.
- La couleur n'est jamais la seule information : le badge chiffré et les libellés restent affichés.

## État et données
Pas de nouvel état par rapport à la spec v2, sauf :
- `House.colorKey` (enum de 6 valeurs, attribué à la création en rotation, modifiable plus tard si besoin) ;
- `User.theme` (`light` | `dark` | `system`), appliqué via une classe `.dark` sur `<html>`, avant le premier rendu pour éviter un flash de thème ;
- le statut global exposé à C1, C2 et au favicon (même source que le badge).

**Le backend seul décide des états, des ordres et des nombres de jours ; le frontend formate et traduit** (ADR-004, #514). Les listes
(maisons, appareils, entretiens, tâches de P07) s'affichent dans l'ordre reçu ; une seule étiquette par état de l'API : `overdue`
« En retard », `pending` « À faire », `up_to_date` « À jour », `to_fill` « À renseigner », `no_period` « Sans période », `none`
« Aucun entretien » (état agrégé seulement) ; « aujourd'hui », « dans n j » et « en retard de n j » viennent de `daysUntilDue`.
Un état inconnu n'affiche aucun badge.

## Vérification (définition de « terminé »)
- [ ] Chaque page correspond à `ecrans-houseflow.html` dans les 6 combinaisons (3 largeurs × 2 thèmes).
- [ ] Aucune couleur écrite en dur dans `Features/` : uniquement les tokens ci-dessus.
- [ ] Contraste de texte ≥ 4,5:1 dans les deux thèmes (les tokens proposés le respectent).
- [ ] Zones tactiles ≥ 44 px ; champs en 16 px sur mobile.
- [ ] Le favicon change de couleur selon le statut ; icône neutre pendant le chargement.
