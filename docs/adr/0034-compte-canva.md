# ADR 0034 — Le compte Canva de l'entreprise

- **Statut** : proposée (2026-12-12)
- **Date** : 2026-12-12
- **Décidé par** : Ludovic Prieur (maquette `applications-canva.html` validée le 2026-12-12 avec les 19 recommandations, dont « un compte Canva par entreprise » ; « code d'abord ») ; schéma proposé par Claude

## Contexte
L'application Canva (`applications.md`, règles 85 à 97 ; `connexions.md`, compte Canva) lit les designs du compte Canva de l'entreprise. C'est le premier service externe qui demande un compte du client : il faut une connexion (Canva Connect, OAuth 2.0 avec PKCE), un jeton gardé côté serveur, et un faux fournisseur pour les tests et la démo. La 1re PR livre le Store, la connexion et le compte dans Réglages ; l'ajout de designs et l'export viennent ensuite.

## Décision
- Un module **`Linkivi.Canva`**, schéma **`canva`**, table **`accounts`** : une ligne par organisation au plus (clé : organisation), avec l'identifiant Canva de la personne et de son équipe, le nom affiché, le **jeton de renouvellement chiffré** par ASP.NET Data Protection (clés déjà gardées en base, ADR des comptes), la date et l'auteur de la connexion. Filtre global par organisation comme toute table.
- **Connexion** : `GET /canva/connect` (propriétaire et administrateurs) crée l'état et le vérificateur PKCE, les garde dans un cookie chiffré de 10 minutes (Data Protection, `HttpOnly`, `SameSite=Lax`) et renvoie vers Canva ; `GET /canva/callback` vérifie l'état, échange le code, lit le profil et enregistre le compte. Le retour se fait toujours vers Réglages › Applications, avec un message (`connected`, `refused`, `failed`).
- **Déconnecter** efface la ligne puis demande à Canva de révoquer le jeton ; un échec (Canva injoignable) est seulement noté dans le journal. **Reconnecter** remplace le compte et révoque l'ancien accès de la même façon. Rien d'autre n'est effacé.
- `/canva/connect` n'est ouvert qu'au propriétaire et aux administrateurs, et seulement si Canva est installée et activée (`IInstalledApplications`). Deux retours de Canva au même moment pour la même entreprise : le second est refusé (« failed »).
- Les 10 minutes du cookie sont comptées par Data Protection, avec l'horloge du système : elles ne sont pas testées.
- **Fournisseur** derrière `ICanvaProvider` (interne au module) : `Canva:Source` vaut `Web` (Canva Connect : `www.canva.com/api/oauth/authorize`, `api.canva.com/rest/v1/oauth/token`, `…/users/me`, `…/users/me/profile`, `…/oauth/revoke` ; droits `design:meta:read design:content:read profile:read`, demandés dès la connexion pour ne pas reconnecter à la 2e PR) ou `Fake` (une page locale « Autoriser » / « Refuser », sans réseau). Identifiant et secret lus par `IIntegrations.GetAsync("canva")` (ADR 0035) : branchés dans Console › Intégrations, ou en secours `Canva__ClientId` et `Canva__ClientSecret` sur le serveur, qui l'emportent ; jamais dans le dépôt. Canva débranchée est verrouillée (`applications.md`, règle 98) et `/canva/connect` renvoie « unavailable ».
- Les autres modules le lisent par **`ICanvaAccount`** (`Linkivi.Canva.Contracts`) : le compte de l'organisation courante, et « déconnecter ».
- L'application `canva` rejoint `ApplicationSettings.ToInstall` (ADR 0031) ; elle n'entre dans la colonne des listes qu'avec la 2e PR.

## Options écartées
- Un module « Comptes connectés » générique tout de suite : un seul fournisseur aujourd'hui ; on le généralisera avec le deuxième (Microsoft ou Google), sans changer ce que voit le client.
- Garder l'état OAuth en base : une table pour 10 minutes de vie ; le cookie chiffré suffit et ne survit pas au navigateur.
- Le jeton en clair ou chiffré par une clé maison : Data Protection est déjà en place, avec rotation des clés.

## Conséquences
- Une migration (`CreateCanva`) ; aucune donnée existante ne change.
- Une vraie application doit être déclarée dans le portail développeurs de Canva, avec l'adresse de retour `https://<domaine>/canva/callback`, puis validée par Canva avant la mise en vente (`verifications-reelles.md`).
- Quand les données d'une entreprise sont effacées (ADR 0033), la ligne du compte part avec elles, sans révocation chez Canva : l'accès expire de lui-même côté Canva ou se retire depuis le compte Canva. À revoir si un client le demande.
- Le jeton d'accès n'est pas gardé : la 2e PR le redemandera avec le jeton de renouvellement, et marquera le compte « à reconnecter » si Canva le refuse.

## Dossiers Canva (2026-12-14)
Décidé par Ludovic Prieur (maquette `applications-canva-suivre.html`, section 4) : `applications.md`, règle 100. Linkivi demande en plus le droit `folder:read` ; `canva.accounts.reads_folders` dit si Canva l’a donné (champ `scope` de la réponse ; faux pour les comptes connectés avant, qui reconnectent une fois). La fenêtre d’ajout lit `GET /folders/{id}/items` (`root` pour le haut, designs et dossiers, 100 au plus) et `GET /folders/{id}` pour le nom de chaque étape du chemin. Le dernier dossier ouvert est gardé par personne dans `canva.folder_places` (ids du chemin séparés par « / »). Canva refusant le haut des projets fait passer `reads_folders` à faux.
