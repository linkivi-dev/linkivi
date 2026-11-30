# État du projet

Mis à jour à chaque brique terminée (skill `linkivi-clore-brique`). Une ligne par brique, la plus récente en haut de sa section.

## En cours
| Brique | Branche / PR | Ce qui reste |
|---|---|---|
| Listes de lecture | `claude/project-thread-kjko7o`, PR à ouvrir après #10 | Revue et merge |
| Specs des domaines | — | Règles et parcours à rédiger domaine par domaine (inventaire fait) |

## Reprise du travail (point au 2026-11-30)
À lire en premier par une nouvelle session : ce paragraphe dit où on en est sans l'historique des conversations.

**Fait** : socle du dépôt (#1), squelette applicatif (#2), comptes et organisation (#3 : inscription, confirmation par e-mail, connexion, verrouillage, mot de passe oublié, Mon compte, choix de l'organisation, super-administrateur). Specs `comptes.md` et `organisations.md` validées ; maquette `maquettes/comptes-connexion.html` validée.

**ADR acceptées** : 0001 pile, 0002 travail avec l'IA, 0003 langues, 0004 modules et base, 0005 comptes et e-mails, 0006 composants d'interface partagés (`Linkivi.Ui`), 0007 contrats entre comptes et organisations pour les invitations, 0008 journal et transfert de propriété.

**Décisions de l'utilisateur à respecter** : une personne peut appartenir à plusieurs organisations dès la V1 ; langue toujours en liste déroulante, en haut à droite des cartes de connexion ; pas de fuseau à l'inscription (pris du navigateur) ; adresse e-mail non modifiable en V1 ; pages de connexion sobres ; passkeys après la V1 ; l'utilisateur merge lui-même les PR.

**Vérifications réelles ouvertes** (détail dans `verifications-reelles.md`) :
- E-mails par SMTP Infomaniak ou Brevo ; en attendant, expéditeur sur le domaine personnel `lok-izy.fr`. Identifiants SMTP en variables d'environnement du serveur uniquement.
- Super-administrateur créé au démarrage sur le serveur (`Platform__SuperAdmin__*`).
- Staging sur SRVWEB01 : PostgreSQL 19 installé, bases `linkivi_staging` et `linkivi_prod` créées ; déploiement automatique non encore branché. Variables à poser : `ConnectionStrings__Linkivi`, `Platform__PublicUrl`, `Email__Provider=Smtp`, `Email__Smtp__*`, `Platform__SuperAdmin__*`.
- Sessions conservées après un redémarrage du serveur.

**Prochaine étape exacte** :
1. « Membres et zones » terminé (#5, #6, #7 ; ADR 0008 acceptée).
2. Tranche verticale, dans l'ordre voulu par l'utilisateur : médiathèque (images) → listes de lecture (contenus = applications, Image seule) → écrans et player web → hors ligne. Specs validées, ADR 0009 (médiathèque, dépendances entre modules) et 0010 (contrat du player) acceptées, maquette de la médiathèque validée (#8). Médiathèque fusionnée (#9, corrections de relecture en #10). Listes de lecture codées (module `Linkivi.Playlists`, règles 1 à 12 de `listes.md`, maquette `listes-lecture.html` validée) : brouillon et version publiée, ajout d'images, durées, ordre par flèches, publication, suppression ; `IMediaUsage` implémentée, `IPlaylistUsage` attend le module Écrans. Puis écrans et player web, hors ligne, déploiement en staging.
3. Ensuite (décision du 2026-11-30, applications avant Android TV) : socle des applications (Image, Vidéo), diaporamas, applications web (page web, YouTube, RSS), petites applications ; puis coquille Android TV, Raspberry Pi et Windows.

## Feuille de route
1. **Socle du dépôt** : règles Claude, docs, CI. ✓
2. **Inventaire du POC** : une spec par domaine, statut « inventaire fait ». ✓
3. **Squelette applicatif** : solution .NET 10, modules, PostgreSQL, tests d'architecture et d'intégration, CI. ✓
4. **Socle applicatif** : comptes, organisations, rôles et zones, design system ✓ ; déploiement staging encore à brancher.
5. **Tranche verticale** : médiathèque → listes → écrans et player web → hors ligne, puis staging. ← suivant
6. Applications de base (Image, Vidéo, diaporamas, page web, YouTube, RSS, petites applications), puis coquilles Android TV, Raspberry Pi et Windows, programmations, compositions.

## Terminé
| Brique | PR | Date | Non vérifié |
|---|---|---|---|
| Médiathèque (images) | #9, #10 | 2026-11-30 | Import de vraies photos de téléphone (EXIF) sur le serveur |
| Squelette applicatif, ADR 0002 et 0004 | #2 | 2026-11-30 | `verifier.ps1` sous Windows PowerShell 5.1 ; migrations au démarrage avec un vrai module (catalogue encore vide) |
| Inventaire du POC, ADR 0001 et 0003 | #1 | 2026-11-30 | — |
