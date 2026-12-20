# ADR 0039 — Le serveur Immich de l'entreprise et la copie de ses albums

- **Statut** : acceptée (2026-12-20)
- **Date** : 2026-12-20
- **Décidé par** : Ludovic Prieur (analyse du 2026-12-20 : clé d'API, mise à jour comme Canva, albums seulement, vidéos dès le début, serveur joignable depuis Internet, https obligatoire, Immich 3 et 4 ; maquette `applications-immich.html` validée le même jour avec les 13 recommandations, « Tester » et la mise à jour automatique) ; schéma proposé par Claude

## Contexte
Immich est une photothèque que chaque client héberge lui-même (`applications.md`, règles 103 à 119 ; `connexions.md`, règles 11 à 15). Contrairement à Canva, il n'y a pas d'application à déclarer chez un éditeur ni d'OAuth : chaque entreprise donne l'adresse de son serveur et une clé d'API. Linkivi appelle donc une adresse choisie par le client, avec un secret du client, et doit copier photos et vidéos pour que les écrans n'aient jamais besoin d'Immich.

## Décision
- Un module **`Linkivi.Immich`**, schéma **`immich`**. Table **`accounts`** : une ligne par organisation au plus (clé : organisation) avec l'adresse, la **clé chiffrée** par ASP.NET Data Protection (protecteur `Linkivi.Immich.ApiKey`), ses 4 derniers caractères, le nom du compte Immich, la version du serveur, la date et l'auteur de la connexion, la date où Immich a refusé la clé (`lost_at`). Table **`preferences`** : « Mise à jour automatique », activée quand il n'y a pas de ligne, remise à oui à chaque installation (comme `canva.preferences`, ADR 0037). Filtre global par organisation.
- **Contrat** `Linkivi.Immich.Contracts.IImmichAccount` : le serveur de l'organisation, « Tester » (sans rien enregistrer), « Connecter » (même essai, puis enregistre), « Déconnecter », lire et changer la mise à jour automatique. Propriétaire et administrateurs seulement pour ce qui change.
- **Essai** (`IImmichServer`, interne au module) : `GET /api/server/version` sans clé (Immich 3 au moins, sinon « trop ancien »), `GET /api/api-keys/me` avec l'en-tête `x-api-key` (401 : clé refusée ; ses `permissions`, ou `all`, disent les droits manquants parmi `album.read`, `asset.read`, `asset.view`, `asset.download`, `user.read`), `GET /api/users/me` (nom du compte), `GET /api/albums` (nombre d'albums). Ces appels existent dans Immich 3.0 et 4.0.
- **Appels gardés** : https seulement ; adresse vérifiée à la saisie (pas d'IP privée, pas de `localhost`, `.local`, `.internal`, ni de nom sans point) et à **chaque connexion** une fois le nom résolu (`ConnectCallback`, comme ADR 0024) ; aucun proxy, **aucune redirection suivie**, certificat vérifié par le système, 10 secondes et 1 Mo par réponse JSON. L'adresse est gardée sans chemin final ni `/api`.
- **Faux fournisseur** (`Immich:Source` = `Web` par défaut, ou `Fake`) pour les tests et la démo : une adresse dont l'hôte contient `down` est injoignable, `old` donne Immich 2.4 ; une clé qui commence par `refuse` est refusée, par `partial` manque de `asset.download` et `asset.view` ; sinon « Affichage Horizon », Immich 4.0, 6 albums. `Fake` est refusé au démarrage en `Production`.
- **Copie** (2e et 3e PR) : les éléments d'un album sont lus par `POST /api/search/metadata` (`albumIds`, `order`, `page`, `size`), présent dans Immich 3 et 4 (`GET /api/albums/{id}` ne donne plus les éléments en 4.0). Photos par `GET /api/assets/{id}/original` si JPEG, PNG ou WebP, sinon `thumbnail?size=fullsize` ; vidéos par `GET /api/assets/{id}/video/playback`, puis la conversion habituelle (ADR 0012). Les fichiers deviennent des médias rattachés au contenu (`IAttachedMedia`, comme les pages Canva), hors de la médiathèque. La mise à jour automatique suit le modèle de `CanvaAutoUpdater` (ADR 0037) : jamais de republication, la liste passe « À publier ».

## Options écartées
- Lien de partage d'album : plus simple pour le client, mais un album à la fois et pas d'onglet dans Médias (décision de l'utilisateur).
- Laisser les écrans lire Immich directement : la clé partirait sur chaque appareil, et un serveur éteint couperait les écrans.
- Brancher Immich dans Console › Intégrations : il n'y a rien de commun à toutes les entreprises à y mettre.
- Accepter les serveurs du réseau local depuis le nuage : impossible à joindre, et une porte vers le réseau de Linkivi ; à revoir pour l'offre On premise.

## Conséquences
- Une migration `CreateImmich` ; aucune donnée existante ne change.
- Immich change souvent d'API : le faux fournisseur suit les réponses de 3.0 et 4.0, et chaque version majeure demande un essai sur un vrai serveur (`verifications-reelles.md`).
- Quand les données d'une entreprise sont effacées (ADR 0033), sa ligne part avec elles ; la clé reste valable chez Immich jusqu'à ce que le client la supprime.
