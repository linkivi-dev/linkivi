# ADR 0015 — Un compte, une seule organisation

- **Statut** : acceptée
- **Date** : 2026-12-02
- **Décidé par** : Ludovic Prieur, le 2026-12-02 (maquette `medias-visionneuse-retouche.html`, décisions 3 à 8)

## Contexte
Le 2026-11-30, un compte pouvait appartenir à plusieurs organisations (page de choix après connexion, sélecteur en haut du menu, cookie de l'organisation choisie). L'utilisateur a finalement décidé qu'un compte n'appartient qu'à une seule entreprise, et que la notion d'organisation ne doit plus se voir.

## Décision
- **L'organisation reste en coulisse** : chaque donnée garde l'identifiant de son organisation, le filtre global et les tests d'isolation ne changent pas. C'est la cloison entre clients, et la base des revendeurs plus tard.
- **Une appartenance au plus par compte** : index unique sur `organizations.memberships.account_id`. La migration `OneOrganizationPerAccount` garde, pour un compte qui en avait plusieurs, celle dont il est propriétaire, sinon la plus récente.
- Le contrat `IOrganizationDirectory.MembershipAsync` rend l'appartenance du compte (ou rien) ; `ListMembershipsAsync`, la page de choix, la route `/organizations/select`, le cookie `linkivi.organization` et la colonne `accounts.accounts.last_organization_id` sont supprimés.
- **Invitation** : une adresse qui a déjà un compte n'est pas invitée. Un compte créé entre l'invitation et son acceptation, qui appartient déjà à une autre organisation, ne peut pas l'accepter (`InvitationAcceptance.OtherOrganization`).
- **Retirer un membre supprime son compte** (`IAccountDirectory.DeleteAsync`) : l'adresse redevient libre. Le journal garde le nom de la personne.
- À l'écran, « organisation » devient « entreprise » et l'entrée du menu « Réglages ».

## Options écartées
- Supprimer complètement l'organisation : plus rien ne séparerait les données de deux clients.
- Déplacer un compte d'une entreprise à l'autre à l'acceptation d'une invitation : la personne perdrait l'accès à la première sans que personne ne le décide.
- Garder la dernière organisation utilisée lors de la migration : il faudrait lire la table des comptes depuis le module Organisations (ADR 0004). Seuls des comptes de test étaient concernés.

## Conséquences
- Les tests qui faisaient entrer un compte dans une seconde organisation le font d'abord sortir de la sienne (`OrganizationSteps.AddMemberAsync`).
- Une personne qui travaille pour deux clients a deux comptes, avec deux adresses.
- Si un jour une personne doit gérer plusieurs entreprises (revendeur), ce sera un niveau au-dessus des organisations, pas un retour au sélecteur.
