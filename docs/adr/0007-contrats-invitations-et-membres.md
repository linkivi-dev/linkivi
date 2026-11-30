# ADR 0007 — Contrats entre comptes et organisations pour les invitations

- **Statut** : proposée
- **Date** : 2026-11-30
- **Décidé par** : l'utilisateur (une décision n'est « acceptée » qu'avec son accord)

## Contexte
Une invitation touche deux modules. Le module Organisations décide qui est invité, avec quel rôle et quelles zones, et crée le membre. Le module Comptes possède les adresses e-mail, les mots de passe, la connexion et l'envoi des e-mails. ADR 0004 interdit à un module de lire les tables ou les classes internes d'un autre : il faut des contrats publics dans les deux sens.

## Décision
- **Organisations possède l'invitation** : table `organizations.invitations` (adresse, rôle, zones, empreinte SHA-256 du code, statut, échéance). Le code en clair n'est jamais stocké ; il n'existe que dans le lien envoyé.
- **Comptes possède la page `/invitation`** : création de compte, connexion puis adhésion, ou adhésion directe si la bonne adresse est déjà connectée. Le lien prouve l'adresse : aucun e-mail de vérification ne suit.
- Contrats ajoutés :
  - `Linkivi.Organizations.Contracts.IInvitations` : `FindAsync(id, code)` (ce que la page montre, et l'état : valable, expirée, annulée, déjà utilisée) et `AcceptAsync(id, code, compte)` (crée le membre, une seule fois).
  - `Linkivi.Accounts.Contracts.IInvitationMailer` : envoie l'e-mail d'invitation, dans la langue de la personne qui invite, avec le lien construit par Comptes.
  - `Linkivi.Accounts.Contracts.IAccountDirectory` : nom et adresse de plusieurs comptes d'un coup (`FindAsync(ids)`), et recherche par adresse (`FindByEmailAsync`) pour refuser d'inviter un membre existant.
  - `MembershipSummary` porte désormais l'état actif et le périmètre (toutes les zones, ou la liste des zones) ; `ISignedInPerson.Suspended` dit quand l'organisation choisie a désactivé la personne.
- Accepter une invitation se fait hors de toute organisation courante : `Invitations` ouvre sa propre portée de services et entre dans l'organisation de l'invitation, pour que le filtre global reste actif.
- Les modifications d'un membre sont protégées par la version de ligne PostgreSQL (`xmin`) : la seconde de deux modifications simultanées est refusée.

## Options écartées
- Tout mettre dans Comptes (invitation et membre) — Comptes devrait connaître les zones et les rôles, et lire les tables d'Organisations.
- Tout mettre dans Organisations (y compris la page et le mot de passe) — Organisations devrait créer des comptes et connecter des personnes, ce qui appartient à Comptes.
- Stocker le code de l'invitation en clair — une fuite de la base donnerait des liens utilisables.
- Un bus d'événements entre modules — trop lourd pour deux appels directs et synchrones.

## Conséquences
- Les tests d'architecture continuent de vérifier qu'aucun module ne voit l'intérieur d'un autre.
- Renvoyer une invitation crée un nouveau code : l'ancien lien devient « non valable ».
- Quand le journal arrivera (PR 3/3), Organisations journalisera l'invitation et l'acceptation sans toucher à Comptes.
