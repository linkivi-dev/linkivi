# État du projet

Mis à jour à chaque brique terminée (skill `linkivi-clore-brique`). Une ligne par brique, la plus récente en haut de sa section.

## En cours
| Brique | Branche / PR | Ce qui reste |
|---|---|---|
| Membres et zones, PR 1/3 (menu, zones, réglages) | branche `claude/project-thread-kjko7o` (base : PR #4 brouillon) | Code commencé, **non compilé ni testé** ; voir « Point de reprise 1/3 » ci-dessous |
| Specs des domaines | — | Règles et parcours à rédiger domaine par domaine (inventaire fait) |

## Reprise du travail (point au 2026-11-30)
À lire en premier par une nouvelle session : ce paragraphe dit où on en est sans l'historique des conversations.

**Fait** : socle du dépôt (#1), squelette applicatif (#2), comptes et organisation (#3 : inscription, confirmation par e-mail, connexion, verrouillage, mot de passe oublié, Mon compte, choix de l'organisation, super-administrateur). Specs `comptes.md` et `organisations.md` validées ; maquette `maquettes/comptes-connexion.html` validée.

**ADR acceptées** : 0001 pile, 0002 travail avec l'IA, 0003 langues, 0004 modules et base, 0005 comptes et e-mails.

**Décisions de l'utilisateur à respecter** : une personne peut appartenir à plusieurs organisations dès la V1 ; langue toujours en liste déroulante, en haut à droite des cartes de connexion ; pas de fuseau à l'inscription (pris du navigateur) ; adresse e-mail non modifiable en V1 ; pages de connexion sobres ; passkeys après la V1 ; l'utilisateur merge lui-même les PR.

**Vérifications réelles ouvertes** (détail dans `verifications-reelles.md`) :
- E-mails par SMTP Infomaniak ou Brevo ; en attendant, expéditeur sur le domaine personnel `lok-izy.fr`. Identifiants SMTP en variables d'environnement du serveur uniquement.
- Super-administrateur créé au démarrage sur le serveur (`Platform__SuperAdmin__*`).
- Staging sur SRVWEB01 : PostgreSQL 19 installé, bases `linkivi_staging` et `linkivi_prod` créées ; déploiement automatique non encore branché. Variables à poser : `ConnectionStrings__Linkivi`, `Platform__PublicUrl`, `Email__Provider=Smtp`, `Email__Smtp__*`, `Platform__SuperAdmin__*`.
- Sessions conservées après un redémarrage du serveur.

**Prochaine étape exacte** :
1. PR « Membres et zones » : règles 4 à 23 de `organisations.md` (invitations, rôles Propriétaire/Administrateur/Éditeur/Lecteur, portée par zones, zones, transfert de propriété, réglages de l'organisation). Commencer par les maquettes (skill `linkivi-maquette`), code seulement après « oui ». Y traiter aussi les points mineurs laissés par la relecture de #3 (listés dans la PR #3).
2. Puis la tranche verticale : appairer un écran Android TV et lui faire afficher une image, du back-office au player, en staging.

## Point de reprise 1/3 (2026-11-30, 15 h 30)
Commit « travail en cours » sur `claude/project-thread-kjko7o`, partie de la branche de la PR #4 (maquettes et spec validées).
- **Écrit** : `MemberRoles.ManagesOrganization` ; `IAccountDirectory` (noms d'affichage) et `AccountDirectory` ; marqueur `WithoutSignedInPerson` (fichiers statiques et /health ne lisent plus la session) ; filtre global sur la table des organisations ; module Organizations passé en Razor SDK ; `Management/` (OrganizationAccess, ZoneService, OrganizationSettings, TimeZones) ; pages `/organization` (redirige vers zones), `/organization/zones` (fenêtres par `?new`, `?rename=`, `?delete=`), `/organization/settings` ; `ManagersOnly` (page « réservée aux administrateurs » pour Éditeur et Lecteur) ; textes EN et FR `Resources/Pages/OrganizationText`.
- **Reste à faire, dans l'ordre** : compiler et corriger ; menu à gauche dans `MainLayout` (entrée « Organisation » pour propriétaire et administrateurs ; bouton « Menu » sur téléphone) ; CSS des maquettes (`.app`, `.side-nav`, `.tabs`, `.list`, `.zone-row`, `.tag`, `.overlay`, `.modal`, `.btn-danger`, `.meta`, `.counter`, `.input-suffix`, `.empty`) ; petit script de compteur de caractères (`data-counter`) ; vérifier que « UTC » (fuseau par défaut de l'inscription) est dans `TimeZones.All` ; sélecteur de langue en POST (le jeton de réinitialisation ne doit plus passer dans l'URL de /culture) et tests de langue à adapter ; ADR 0006 courte pour `Linkivi.Ui` (proposée) ; tests d'intégration (règles 19 à 21, réglages, isolation de la table des organisations, page réservée, POST refusé à un Éditeur) ; E2E P5 et réglages avec captures ; relecture ; PR qui remplace la #4.
- Point de relecture laissé tel quel, à justifier dans la PR : `AccessDeniedPath` vers le choix d'organisation reste juste, le seul refus restant étant « aucune organisation choisie ».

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
