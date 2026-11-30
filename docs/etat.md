# État du projet

Mis à jour à chaque brique terminée (skill `linkivi-clore-brique`). Une ligne par brique, la plus récente en haut de sa section.

## En cours
| Brique | Branche / PR | Ce qui reste |
|---|---|---|
| Membres et zones, PR 1/3 (menu, zones, réglages) | branche `claude/project-thread-kjko7o`, remplace la PR #4 | Codé et testé ; relecture, CI et ADR 0006 à faire accepter. Ensuite PR 2/3 (membres, invitations, rôles, périmètres) puis 3/3 (transfert de propriété, journal) |
| Specs des domaines | — | Règles et parcours à rédiger domaine par domaine (inventaire fait) |

## Reprise du travail (point au 2026-11-30)
À lire en premier par une nouvelle session : ce paragraphe dit où on en est sans l'historique des conversations.

**Fait** : socle du dépôt (#1), squelette applicatif (#2), comptes et organisation (#3 : inscription, confirmation par e-mail, connexion, verrouillage, mot de passe oublié, Mon compte, choix de l'organisation, super-administrateur). Specs `comptes.md` et `organisations.md` validées ; maquette `maquettes/comptes-connexion.html` validée.

**ADR acceptées** : 0001 pile, 0002 travail avec l'IA, 0003 langues, 0004 modules et base, 0005 comptes et e-mails.  ADR proposée : 0006 composants d'interface partagés (`Linkivi.Ui`).

**Décisions de l'utilisateur à respecter** : une personne peut appartenir à plusieurs organisations dès la V1 ; langue toujours en liste déroulante, en haut à droite des cartes de connexion ; pas de fuseau à l'inscription (pris du navigateur) ; adresse e-mail non modifiable en V1 ; pages de connexion sobres ; passkeys après la V1 ; l'utilisateur merge lui-même les PR.

**Vérifications réelles ouvertes** (détail dans `verifications-reelles.md`) :
- E-mails par SMTP Infomaniak ou Brevo ; en attendant, expéditeur sur le domaine personnel `lok-izy.fr`. Identifiants SMTP en variables d'environnement du serveur uniquement.
- Super-administrateur créé au démarrage sur le serveur (`Platform__SuperAdmin__*`).
- Staging sur SRVWEB01 : PostgreSQL 19 installé, bases `linkivi_staging` et `linkivi_prod` créées ; déploiement automatique non encore branché. Variables à poser : `ConnectionStrings__Linkivi`, `Platform__PublicUrl`, `Email__Provider=Smtp`, `Email__Smtp__*`, `Platform__SuperAdmin__*`.
- Sessions conservées après un redémarrage du serveur.

**Prochaine étape exacte** :
1. « Membres et zones » en trois PR (découpage dans `organisations.md`, maquettes validées). 1/3 menu, zones et réglages : en cours de relecture. Puis 2/3 membres, invitations, rôles et périmètres (règles 5 à 13, 17, 18, 22), qui ajoute aussi les zones du membre sur la page « réservée aux administrateurs » et l'avertissement des membres concernés dans la confirmation de suppression d'une zone ; puis 3/3 transfert de propriété et journal (14 à 16, 23).
2. Puis la tranche verticale : appairer un écran Android TV et lui faire afficher une image, du back-office au player, en staging.

## Feuille de route
1. **Socle du dépôt** : règles Claude, docs, CI. ✓
2. **Inventaire du POC** : une spec par domaine, statut « inventaire fait ». ✓
3. **Squelette applicatif** : solution .NET 10, modules, PostgreSQL, tests d'architecture et d'intégration, CI. ✓
4. **Socle applicatif** : comptes, organisations, rôles et zones, design system, déploiement staging. ← suivant
5. **Tranche verticale** : appairer un écran et lui faire afficher une image, du back-office au player web, en staging.
6. Médias → listes → programmations → compositions → applications, une brique à la fois.

## Terminé
| Brique | PR | Date | Non vérifié |
|---|---|---|---|
| Squelette applicatif, ADR 0002 et 0004 | #2 | 2026-11-30 | `verifier.ps1` sous Windows PowerShell 5.1 ; migrations au démarrage avec un vrai module (catalogue encore vide) |
| Inventaire du POC, ADR 0001 et 0003 | #1 | 2026-11-30 | — |
