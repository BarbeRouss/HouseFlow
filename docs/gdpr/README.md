# Dossier de conformité RGPD — HouseFlow

**Documentation d'accountability au sens de l'article 5(2) du RGPD**

> L'article 5(2) impose que le responsable du traitement soit non seulement **responsable du respect** des principes de protection des données, mais aussi **en mesure de le démontrer**. Les documents réunis ici constituent cette démonstration. Ils sont versionnés dans le dépôt : leur historique Git fait foi de leur date d'établissement et de leurs évolutions successives.

---

## 1. Identification

| Élément | Valeur |
|---|---|
| **Responsable de traitement** | **Rouss Consulting SRL** (société de droit belge), éditrice du service HouseFlow |
| **Numéro d'entreprise (BCE)** | 0805.984.579 |
| **Numéro de TVA** | BE 0805 984 579 |
| **Adresse postale** | **Non publiée** — décision de l'éditeur : le contact se fait par e-mail. Le siège social reste consultable à la Banque-Carrefour des Entreprises. À réexaminer à l'ouverture de la vente, le commerce électronique imposant alors une adresse géographique accessible. |
| **Contact vie privée / exercice des droits** | `privacy@houseflow.cloud` |
| **Contact sécurité / signalement de vulnérabilité** | `security@houseflow.cloud` |
| **Délégué à la protection des données (DPO)** | **Aucun** — désignation non obligatoire au titre de l'Art. 37(1) ([analyse documentée](./processing-register.md#annexe-a--analyse-de-la-nécessité-de-désigner-un-dpo-art-37)) |
| **Référent vie privée** | Désigné au sein de l'éditeur, joignable à `privacy@houseflow.cloud`. Il tient le registre, suit le journal des demandes, pilote la procédure de violation et conduit la revue annuelle. |
| **Autorité de contrôle chef de file** | **Autorité de protection des données (APD/GBA), Belgique** — l'établissement principal du responsable est en Belgique. Toute personne conserve le droit de saisir l'autorité de son propre État membre de résidence (Art. 77(1)). |
| **Hébergement** | Microsoft Azure, région **West Europe** (Pays-Bas) |
| **Date d'établissement du dossier** | **2026-09-11** |
| **Version** | 1.0 |

---

## 2. Documents du dossier

### Conformité RGPD — `docs/gdpr/`

| Document | Objet | Fondement |
|---|---|---|
| **[processing-register.md](./processing-register.md)** | **Registre des activités de traitement** — 10 fiches de traitement au format du modèle simplifié CNIL, analyse DPO, analyse AIPD, description générale des mesures de sécurité, procédure de mise à jour. | Art. 30 |
| **[legitimate-interest-assessment.md](./legitimate-interest-assessment.md)** | **Test de mise en balance (LIA)** en trois étapes pour les trois traitements fondés sur l'intérêt légitime : journaux d'audit, refresh tokens et adresses IP, invitations. | Art. 6(1)(f), 5(2) |
| **[data-retention-policy.md](./data-retention-policy.md)** | **Politique de conservation** — trois phases du cycle de vie, tableau des durées avec justification et mécanisme de purge, sauvegardes, comptes inactifs, journaux applicatifs, arbitrages documentés, requêtes de contrôle. | Art. 5(1)(e), 5(2), 17 |
| **[subprocessors.md](./subprocessors.md)** | **Sous-traitants et destinataires** — Microsoft Azure, PostHog (mesure d'audience avec consentement ; événements MCP côté serveur, anonymes, et journaux de l'API, sans consentement, en production), GitHub ; localisation, mécanismes de transfert, couverture des huit obligations de l'Art. 28(3) ; procédure d'ajout d'un sous-traitant. | Art. 28, 44-49 |
| **[rights-requests-log.md](./rights-requests-log.md)** | **Journal des demandes d'exercice de droits** — règles de délai et de gratuité, traitement par droit, procédure en huit étapes, tableau de suivi, modèles de réponse. | Art. 12-22, 5(2) |

### Sécurité — `docs/security/`

| Document | Objet | Fondement |
|---|---|---|
| **[breach-notification-procedure.md](../security/breach-notification-procedure.md)** | **Procédure de notification de violation** — définition, rôles, détection, arbre de décision, délais, commandes de confinement réelles, grille de qualification du risque, modèles de notification à l'autorité et de communication aux personnes (FR/EN), exercice de simulation annuel. | Art. 33, 34 |
| **[breach-register.md](../security/breach-register.md)** | **Registre des violations** — tableau de synthèse et modèle de fiche détaillée. Obligatoire même en l'absence de violation, et couvrant celles qui ne sont pas notifiées. | Art. 33(5) |
| **[backup-restore-drill.md](../security/backup-restore-drill.md)** | **Test de restauration de sauvegarde** — mode opératoire complet : relevé de la fenêtre réelle, restauration PITR sur serveur temporaire, requêtes de vérification d'intégrité, destruction vérifiée, fiche de preuve et historique. Porte la limite documentée des suppressions non rejouables. | Art. 32(1)(c), 32(1)(d) |

### Documents liés hors de ce dossier

| Document | Objet |
|---|---|
| [`SECURITY.md`](../../SECURITY.md) | Mesures de sécurité applicatives et procédure de signalement de vulnérabilité |
| [`specs/openapi.yaml`](../../specs/openapi.yaml) | Contrat d'API, section *USER ACCOUNT & RGPD* — endpoints d'export, de rectification et de suppression |
| Pages `/{fr,en}/privacy` et `/{fr,en}/terms` | Politique de confidentialité (Art. 13) et conditions générales d'utilisation, publiées dans l'application |
| `infrastructure/terraform/environment/` | Configuration d'infrastructure : région, réseau privé, sauvegardes, rétention des journaux |
| `dbtools/pseudonymize.sql` + `dbtools/verify.sql` | Pseudonymisation obligatoire, et sa vérification bloquante, avant toute copie de production vers un environnement non productif |

---

## 3. Comment lire ce dossier

| Situation | Par où commencer |
|---|---|
| **Contrôle d'une autorité** | [Registre des traitements](./processing-register.md) — c'est le document exigé par l'Art. 30(4), et sa **date de dernière mise à jour** est le premier élément examiné. |
| **Ajout d'une fonctionnalité** | [Definition of done](./processing-register.md#definition-of-done-dune-fonctionnalité-touchant-des-données-personnelles) — les cinq points à satisfaire avant la mise en production. |
| **Demande d'un utilisateur** | [Journal des demandes](./rights-requests-log.md) — délais, procédure, modèles de réponse. |
| **Incident de sécurité** | [Procédure de violation](../security/breach-notification-procedure.md) — **§ 6 en premier** : confiner avant de qualifier. |
| **Ajout d'un service tiers** | [Procédure d'ajout d'un sous-traitant](./subprocessors.md#5-procédure-dajout-dun-sous-traitant) — les cinq étapes à franchir avant toute mise en production. |
| **Question sur une durée de conservation** | [Politique de conservation](./data-retention-policy.md#2-tableau-des-durées-de-conservation) — tableau source unique. |

---

## 4. Principes retenus

Quatre choix structurent l'ensemble du dossier et méritent d'être connus avant toute lecture.

| Principe | Conséquence |
|---|---|
| **Un seul consentement est collecté : la mesure d'audience** | Les traitements reposent sur l'**exécution du contrat** (Art. 6(1)(b)) et l'**intérêt légitime** (Art. 6(1)(f)) ; seule la mesure d'audience PostHog du navigateur (TR-10) repose sur le **consentement** (Art. 6(1)(a)), recueilli par le bandeau décrit ci-dessous. Les événements **côté serveur** de l'usage des outils MCP (TR-11, #451) sont **anonymes par construction** (identifiant aléatoire par appel, ni IP ni valeur) : intérêt légitime ([LIA § 4](./legitimate-interest-assessment.md#4--mesure-dusage-du-serveur-mcp)), sans traceur sur l'appareil, donc sans bandeau. La case cochée à l'inscription est une **acceptation des CGU** doublée d'une **information** au titre de l'Art. 13 — jamais un consentement au sens de l'Art. 7. Les champs `consentAccepted`, `ConsentGivenAt` et `ConsentPolicyVersion` conservent ce nom pour des raisons historiques, sans que cela n'emporte de qualification juridique. |
| **Un seul traceur non exempté, sur consentement, en production** | Le cookie `refreshToken` et les clés de stockage local `houseflow_session` et `houseflow_theme` sont **strictement nécessaires au service expressément demandé** et exemptés de consentement (art. 82 de la loi Informatique et Libertés). Depuis le 2026-12-11 (#439), **PostHog** (mesure d'audience et replay, [TR-10](./processing-register.md)) est le seul traceur non exempté (les événements MCP côté serveur n'en sont pas un : rien n'est déposé ni lu sur l'appareil) : il n'existe **qu'en production** (la clé n'y est écrite que par le déploiement) et ne démarre **qu'après consentement**, recueilli par un bandeau conforme (Accepter / Refuser au même niveau, aucun dépôt avant le choix, choix valable 6 mois, retrait par « Gérer mes cookies »). **Hors production, sans clé, il n'y a ni traceur ni bandeau.** |
| **Chaque durée est appliquée par un mécanisme automatique** | Une durée écrite sans purge effective est requalifiée en manquement à l'Art. 5(1)(e). Chaque ligne du [tableau des durées](./data-retention-policy.md#2-tableau-des-durées-de-conservation) est associée à un job, une cascade de suppression ou une procédure manuelle datée. |
| **Aucune donnée réelle hors production** | Le dump nocturne est pseudonymisé puis vérifié avant de quitter la production ; `verify.sql` bloque la publication au moindre écart. Seuls les comptes de `preserved_emails` restent intacts : à ce jour le compte du mainteneur et un compte de démonstration fictif, aucune donnée de tiers. |

---

## 5. Arbitrages documentés

L'article 5(2) impose de pouvoir **démontrer** ses choix. Les quatre décisions suivantes ont été arrêtées le **2026-09-11** et sont motivées en détail dans les documents indiqués.

### 5.1 — Décret n° 2021-1362 : non retenu

Le décret du 20 octobre 2021 impose aux **hébergeurs de contenus destinés au public** la conservation pendant un an des données d'identification des contributeurs. **HouseFlow ne publie aucun contenu au public** : les données ne sont accessibles qu'aux membres d'une maison.

**Décision : ne pas se prévaloir de ce décret.** La durée d'un an appliquée aux journaux d'audit est retenue au titre de l'**intérêt légitime de sécurité** (Art. 6(1)(f)), dans la fourchette de 6 mois à 1 an recommandée par la CNIL.

**Conséquence** : les personnes conservent un **droit d'opposition** (Art. 21), traité par une réponse motivée. Invoquer une obligation légale inexistante les en aurait privées.

→ [Motivation complète](./data-retention-policy.md#61--décret-n-2021-1362--non-retenu) · [LIA](./legitimate-interest-assessment.md#1--journaux-daudit)

### 5.2 — Autorité de contrôle chef de file : APD (Belgique)

Le guichet unique (Art. 56) désigne l'autorité de l'**établissement principal** du responsable — ni le lieu de résidence des utilisateurs, ni celui de l'hébergement.

**Décision (2026-09-23) : l'Autorité de protection des données (APD/GBA)**, le responsable Rouss Consulting SRL étant établi en Belgique. Toute personne conserve le droit de saisir l'autorité de **son** État membre de résidence (Art. 77(1)) ; la politique de confidentialité mentionne l'APD et la CNIL à ce titre.

**Le canal de notification en cas de violation est donc celui de l'APD.**

→ [Motivation complète](./data-retention-policy.md#62--autorité-de-contrôle-chef-de-file--apd-belgique)

### 5.3 — Pas de période de grâce : suppression immédiate

Une période de grâce de 30 jours serait licite, mais elle maintiendrait les données après que la personne en a demandé l'effacement, et supposerait un email d'annulation — fonctionnalité qui n'existe pas.

**Décision : suppression immédiate et définitive**, sans période de grâce. Les garde-fous sont d'une autre nature : confirmation explicite dans l'interface, et invitation à exporter ses données au préalable.

**Réserves annoncées** : rotation des sauvegardes (7 jours) et fenêtre résiduelle du JWT d'accès (15 minutes au plus).

→ [Motivation complète](./data-retention-policy.md#63--absence-de-période-de-grâce) · [Effets détaillés](./data-retention-policy.md#4-suppression-de-compte)

### 5.4 — Maisons partagées : transfert au collaborateur le plus ancien

Une maison partagée constitue aussi l'historique des autres membres : la détruire effacerait les données de tiers. La conserver sans propriétaire produirait un enregistrement orphelin, inadministrable.

**Décision** : à la suppression du compte propriétaire, la propriété est **transférée au membre non-locataire le plus ancien** (`CollaboratorRW` prioritaire sur `CollaboratorRO`) ; **à défaut, la maison est supprimée** avec tout son contenu. Les **locataires** sont exclus de la dévolution : leur rôle traduit un accès restreint à un logement qu'ils occupent sans l'administrer.

→ [Motivation complète](./data-retention-policy.md#64--maisons-partagées--transfert-au-collaborateur-le-plus-ancien)

---

## 6. Procédure de mise à jour

### 6.1 Règle fondamentale

> **Le registre des traitements doit être mis à jour à chaque nouveau traitement, à chaque nouvelle catégorie de données et à chaque nouveau sous-traitant — *avant* la mise en production.**

Une fonctionnalité manipulant des données personnelles n'est **pas terminée** tant que les cinq points suivants ne sont pas satisfaits. Ce bloc constitue la **definition of done** de ces fonctionnalités.

- [ ] La fiche concernée du [registre des traitements](./processing-register.md) est créée ou mise à jour.
- [ ] La **date de dernière mise à jour** et la **version** de l'en-tête du registre sont incrémentées.
- [ ] La [politique de conservation](./data-retention-policy.md) est alignée, et la purge correspondante est **implémentée et testée**.
- [ ] La **politique de confidentialité** publiée (`/{fr,en}/privacy`) est mise à jour et sa version incrémentée si l'information des personnes est affectée.
- [ ] Si la base retenue est l'**intérêt légitime**, une section est ajoutée au [LIA](./legitimate-interest-assessment.md) ; si un **sous-traitant** est ajouté, sa fiche est créée dans [subprocessors.md](./subprocessors.md) et son DPA archivé.

### 6.2 Événements déclencheurs

| Événement | Documents à mettre à jour |
|---|---|
| Nouvelle finalité ou nouveau traitement | Registre, politique de confidentialité |
| Nouvelle colonne ou table contenant une donnée personnelle | Registre, politique de conservation, politique de confidentialité |
| Nouveau sous-traitant ou outil SaaS | Sous-traitants, registre, politique de confidentialité |
| Changement de base légale | Registre, LIA, politique de confidentialité |
| Changement de durée de conservation | Politique de conservation, registre, `appsettings.json`, politique de confidentialité |
| Nouveau transfert hors EEE | Sous-traitants, registre, politique de confidentialité |
| Ajout d'un traceur non exempté | Politique de confidentialité **et mise en place d'un CMP conforme** (fait pour PostHog le 2026-12-11 : `CookieBanner`, [ADR-001](../architecture/adr-001-product-analytics-posthog.md)) |
| Évolution des mesures de sécurité | Registre (annexe C), `SECURITY.md` |
| Violation de données | Registre des violations, et procédure de violation après post-mortem |

### 6.3 Revue annuelle

Conduite par le référent vie privée, **même en l'absence d'évolution fonctionnelle**.

| Contrôle | Document |
|---|---|
| Concordance entre le registre, le schéma de base réel et les durées effectivement appliquées | [Registre](./processing-register.md), [requêtes de contrôle](./data-retention-policy.md#8-contrôle-de-conformité) |
| Revue des tests de mise en balance | [LIA](./legitimate-interest-assessment.md) |
| Validité des DPA et des certifications de transfert | [Sous-traitants](./subprocessors.md) |
| Purge des demandes de plus de 3 ans | [Journal des demandes](./rights-requests-log.md) |
| Test de restauration de sauvegarde, daté | [Mode opératoire et fiche de preuve](../security/backup-restore-drill.md) |
| Exercice de simulation de violation | [Procédure § 13](../security/breach-notification-procedure.md#13--exercice-de-simulation-annuel) — préparation et déroulé au § 13.0 |
| Campagne de suppression des comptes inactifs | [Politique de conservation § 5](./data-retention-policy.md#5-comptes-inactifs) |

**Déclenchement.** La revue est ouverte par le workflow [`gdpr-annual-review.yml`](../../.github/workflows/gdpr-annual-review.yml) : il crée la milestone `Revue RGPD <année>` et **une issue par contrôle** (labels `type:tech-debt`, `security`, `priority:medium`), dont le corps vient de [`.github/gdpr-controls/`](../../.github/gdpr-controls/) — un gabarit par ligne du tableau ci-dessus. La logique est dans [`scripts/ci/gdpr-annual-review.sh`](../../scripts/ci/gdpr-annual-review.sh), lançable en local avec `--dry-run`.

- **Le cron annuel (début septembre) ne se teste pas : il est conseillé d'exécuter le workflow à la main chaque année, sans attendre le cron** (Actions → *GDPR annual review* → *Run workflow*, `dry_run` décoché). L'exécution manuelle accepte `year` et `control` (un seul contrôle).
- **Idempotence.** Si la milestone de l'année existe, rien n'est créé : un déclenchement accidentel ne duplique aucune issue. Après un cycle interrompu, relancer avec `control` pour ouvrir le contrôle manquant.
- **Clôturer une issue ne suffit pas.** Chaque issue demande la ligne exacte à écrire dans le tableau d'historique de la procédure concernée **et** dans le tableau ci-dessous ; une issue fermée sans cette ligne n'est pas une preuve. La milestone se ferme quand ses sept issues le sont.
- **La veille du DPA Microsoft et de la liste de ses sous-traitants est continue** ([#335](https://github.com/BarbeRouss/HouseFlow/issues/335)), indépendante de cette revue : le contrôle « validité des DPA » ne fait que constater l'état au moment de la revue.
- Ajouter ou retirer un contrôle : une ligne du tableau ci-dessus **et** le gabarit correspondant (le workflow ouvre un contrôle par fichier de `.github/gdpr-controls/`).

| Date de revue | Opérateur | Constats | Actions |
|---|---|---|---|
| *(aucune revue à ce jour)* | | | |

---

## 7. Points à compléter par le responsable

**Tranchés le 2026-09-26** — **relecture juridique des quatre pages légales conduite et corrections appliquées**, sans validation par un
conseil externe (décision de l'éditeur, risque résiduel assumé — voir le point 1 du tableau) ; **affirmation d'authentification multifacteur
retirée des pages** : la MFA est bien en place sur le tenant Entra ID, donc sur les accès à l'hébergement et à la base, mais pas sur GitHub, et
une mesure annoncée aux utilisateurs doit être démontrable — l'état réel est consigné à l'[annexe C du registre](./processing-register.md) ;
**édition du DPA Microsoft relevée** (mai 2026, effet au 22/05/2026) dans le document lui-même ; **relevé renouvelé le 2026-11-11** sur l'édition de novembre 2026 (effet au 01/11/2026), voir le point 2 du tableau.

**Tranchés le 2026-09-23** — identité du responsable (**Rouss Consulting SRL**, BCE 0805.984.579,
TVA BE 0805 984 579), autorité de contrôle chef de file (**APD/GBA**, Belgique), contact
(**e-mail uniquement**, `privacy@houseflow.cloud`), droit applicable des CGU (**droit belge**, sans
priver un consommateur des règles impératives de son pays de résidence), **absence de suppléant**
assumée avec la notification par phases comme mesure compensatoire, **conservation des données du
mainteneur** dans les environnements de prévisualisation avec pseudonymisation des champs nommant un
tiers, **qualification d'OVH et d'Anthropic** (ni l'un ni l'autre sous-traitant), et **tenue du
journal des demandes hors dépôt**, et **qualification de GitHub** — non sous-traitant, faute de détenir
la moindre donnée personnelle d'utilisateur : aucun contrat Art. 28 n'est donc requis. **Azure, lui, en
reste un** : la conservation est un traitement au sens de l'Art. 4(2), même sans accès au contenu.
Ces valeurs sont propagées dans les six documents du dossier et dans les quatre pages légales.

| # | Point | Où | Bloquant pour |
|---|---|---|---|
| 1 | ~~**Relecture juridique** des pages `/privacy` et `/terms`~~ — **relecture conduite le 2026-09-26**, avec vérification de chaque affirmation dans le code : 4 constats bloquants, 11 importants et 18 mineurs, tous corrigés (voir l'historique des versions en pied des pages, et l'entrée 1.1 du [registre](./processing-register.md#6-historique-des-versions)). **Décision de l'éditeur du 2026-09-26 : pas de validation par un conseil juridique externe.** Le risque résiduel est assumé — il porte sur l'appréciation de clauses de droit belge de la consommation (responsabilité, modification des conditions, juridiction) et sur la qualification de points qu'aucune lecture du code ne tranche. À réexaminer à l'ouverture de la vente, qui fait entrer les CGV et le droit de rétractation dans le périmètre | [Pages légales](../../src/HouseFlow.Web/Features/Legal/) | clos |
| 2 | **DPA Microsoft** : archiver le fichier hors dépôt, et consigner **où** il est rangé, puis le contrat de rattachement | [Sous-traitants § 2.5](./subprocessors.md#25-contrat-de-sous-traitance-art-283) — l'édition (**novembre 2026**, relevé du 2026-11-11 ; mai 2026 précédemment) et la couverture des huit obligations de l'Art. 28(3) sont relevées dans le document lui-même. Restent deux choses que le document public ne dit pas : le contrat auquel il se rattache ([méthode du § 2.5.1](./subprocessors.md#251-comment-établir-la-date-du-contrat)) et l'emplacement de la copie archivée | ouverture à des tiers |
| 3 | **Vérification annuelle de la certification** de Microsoft sur la *Data Privacy Framework List* — deux minutes dans un navigateur, une fois par an, à dater. L'engagement contractuel est relevé au 2026-09-26 ; la liste officielle, qui fait foi, reste à consulter | [Sous-traitants § 2.4](./subprocessors.md#24-transferts-hors-eee) | — (récurrent) |
| 4 | **Test de restauration** de sauvegarde : réaliser et dater | [Mode opératoire pas à pas](../security/backup-restore-drill.md) — commandes, requêtes de vérification et fiche de preuve à remplir pendant le test | — (annuel) |
| 5 | **Exercice de simulation de violation** : réaliser et dater | [Procédure de violation § 13](../security/breach-notification-procedure.md#13--exercice-de-simulation-annuel) — scénario, checklist, et [préparation et déroulé minuté d'une demi-journée au § 13.0](../security/breach-notification-procedure.md#130-préparation-et-déroulé) | — (annuel) |
| 6 | **Adresse géographique** dans les mentions légales — non publiée aujourd'hui, le commerce électronique l'imposera | Pages légales | ouverture de la vente |
| 7 | **Conditions générales de vente**, droit de rétractation, prestataire de paiement au registre, conservation comptable de 7 ans | Registre, pages légales | ouverture de la vente |

---

## 8. Historique des versions

| Version | Date | Modifications |
|---|---|---|
| 1.0 | 2026-09-11 | Constitution du dossier — registre des traitements (Art. 30), LIA, politique de conservation, sous-traitants, journal des demandes, procédure et registre des violations (Art. 33-34). |
