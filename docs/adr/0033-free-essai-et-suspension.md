# ADR 0033 — Free devient un essai, suspension d'une entreprise

- **Statut** : acceptée (2026-12-12)
- **Date** : 2026-12-12
- **Décidé par** : Ludovic Prieur (« Free est limité dans le temps… Free contient toutes les fonctionnalités de Pro durant la période d'essai », puis « à la fin le compte est suspendu… données conservées 30 jours… par défaut la version d'essai est de 7 jours », maquettes `reglages-offre.html` et `admin-console-clients.html` validées le 2026-12-12) ; mise en œuvre proposée par Claude
- **Remplace** : ADR 0029 (limites de Free)

## Contexte
L'ADR 0029 faisait de Free une offre sans fin, limitée en quantités et en fonctions. Free devient un essai de 7 jours avec tout, suivi d'une suspension (`facturation.md`, règles 1 à 5). La console de la plateforme (`administration.md`) prolonge Free, change l'offre, suspend et réactive. Il faut savoir, à chaque requête et pour chaque écran, si une entreprise est suspendue, et rendre le back-office en lecture seule sans réécrire chaque page.

## Décision
- **Où** : trois colonnes de plus dans `organizations.organizations` : `free_ends_at` (fin de Free, vide pour une offre payante), `suspension` (`None`, `FreeEnded`, `Team`), `suspended_at`, et `suspension_reason` (motif facultatif de l'équipe). L'offre `OnPremise` rejoint `Free`, `Essential` et `Pro` dans la colonne `plan`.
- **Contrat** : `Linkivi.Organizations.Contracts` expose `OfferStatus` (offre, fin de Free, suspension, date de suppression des données) et `IOffers.CurrentAsync`. `PlanLimits` et `IPlanLimits` disparaissent avec toutes les limites de Free.
- **Lecture seule** : `MembershipSummary` porte `ReadOnly`, calculé quand l'entreprise est suspendue. Le middleware de session laisse entrer le propriétaire et les administrateurs ; les éditeurs et lecteurs vont vers la page « Accès suspendu ». Les classes d'accès de chaque module (`MediaAccess`, `PlaylistAccess`, `ScreenAccess`, `OrganizationAccess`, dossiers) refusent toute modification quand `ReadOnly` est vrai : les pages, qui les lisent déjà, se comportent comme pour un lecteur.
- **Fin de Free** : une tâche de fond, toutes les 5 minutes, suspend les entreprises dont `free_ends_at` est passé, envoie les rappels avant suppression (J-7 et J-1) et supprime les données au bout de 30 jours. Pas de tâche planifiée externe.
- **Suppression** : chaque module qui garde des données d'entreprise implémente `IOrganizationDataEraser` (contrat de `Linkivi.Modularity`) ; la tâche les appelle tous, puis supprime l'entreprise et les comptes de ses membres. Une suspension par l'équipe ne supprime jamais rien.
- **Écrans** : l'état du player (`player-v1`) gagne un champ facultatif `suspended` ; le player affiche alors « Compte suspendu » au lieu du contenu. Ajout compatible.
- **Nouveaux comptes** : Free avec `free_ends_at` = création + 7 jours, sauf si `Plans__NewAccounts` dit autre chose (les tests démarrent toujours en Essential).
- **Comptes existants** : la migration laisse leur offre ; les entreprises en Free reçoivent une fin de Free à 7 jours après la mise en ligne.

## Options écartées
- Lecture seule par un refus général dans `SaveChanges` — trop large : le journal, les signaux des écrans et la session écrivent aussi ; les pages proposeraient des boutons qui échouent.
- Boutons grisés page par page (maquette) — vingt pages à reprendre ; le comportement « lecteur » existe déjà partout. Écart signalé à l'utilisateur.
- Suspension portée par chaque membre (désactivation en masse) — mélange la décision de l'entreprise et celle d'un administrateur ; la réactivation devrait deviner qui l'était avant.

## Conséquences
- Toute nouvelle action de modification passe par une classe d'accès : c'est déjà la règle, elle couvre maintenant la suspension.
- Toute table d'entreprise d'un module (`IOrganizationOwned` dans un `ModuleDbContext`) est effacée sans rien écrire : `AddModuleDbContext` inscrit l'effaceur du module. Ce qui vit hors de la base (fichiers des médias) a son propre `IOrganizationDataEraser`.
- La console de la plateforme change l'offre en attendant Stripe ; Stripe remplacera ce geste, pas les colonnes.
