# ADR 0041 — Les médias peuvent aller dans un stockage objet compatible S3

- **Statut** : proposée (2026-12-21)
- **Date** : 2026-12-21
- **Décidé par** : Ludovic Prieur (« ok pour tes recommandations », 2026-12-21, maquette `console-stockage-medias.html`) ; schéma proposé par Claude

## Contexte
Les médias sont sur le disque du serveur (`/var/lib/linkivi/media`, ADR 0009). Avec beaucoup de clients, le disque du VPS ne suffira plus et chaque vidéo d'écran passe par le serveur. Le but à terme est un stockage objet ; Infomaniak propose un Public Cloud compatible S3, en Suisse, facturé au Go.

## Décision
- **Interface** : `IMediaStorage` (module Médias) devient asynchrone et route les fichiers : disque d'abord pour lire, stockage objet pour écrire dès qu'il est branché (`RoutedMediaStorage`). Les clés restent `entreprise/média.ext`, un seul conteneur pour tous.
- **Client S3** : bibliothèque **AWSSDK.S3** (officielle), adresses « path-style », sommes de contrôle seulement quand le service les demande et envoi sans découpage « aws-chunked » (Infomaniak repose sur OpenStack Swift), 15 s par appel. Les erreurs deviennent des `IOException`, comme celles du disque.
- **Faux fournisseur** : `Media:ObjectStore` = `Fake` (tests, démo, développement) range les fichiers dans `.fake-store` et sert ses propres liens signés ; les clés décident de la réponse de « Tester ». Défaut : `S3`.
- **Lecture** : le back-office reçoit une redirection vers un lien signé d'**1 heure** (réponse gardée 50 minutes). Le player reçoit un nouveau point du contrat, `GET /api/player/v1/media/{id}/link` → `{ url }` (null : fichier sur le disque) ; il télécharge sans jeton et revient au serveur si le lien échoue. `/media/{id}` continue de servir le fichier pour les anciens players et l'app Android TV.
- **Clés** : gardées par le module Intégrations (ligne `storage` de `providers`, colonnes `address`, `region`, `bucket` ; clé secrète chiffrée par Data Protection), lues par le module Médias via `IMediaStoreKeys` (contrat Intégrations, qui dépend du contrat Médias). `Storage:S3:*` dans la configuration du serveur l'emporte. Le module Médias garde le bucket ouvert et le relit après chaque changement dans la console.
- **Accès des navigateurs** : « Enregistrer » pose une règle CORS (GET et HEAD, toute origine) : le lien signé est le secret.
- **Déplacement** : `MediaMove` (tâche de fond) envoie les fichiers restés sur le disque, vérifie la taille dans le stockage, puis efface le fichier local ; son état est dans `.move.json` à côté des médias, pour reprendre après un redémarrage.
- **Tests** : un vrai service S3 (RustFS, conteneur `rustfs/rustfs:1.1.0`) pour le client ; le faux fournisseur pour la console, le player et le déplacement.

## Options écartées
- Tout faire passer par le serveur (proxy) : garde la bande passante des vidéos sur le VPS.
- Rediriger le player vers le lien signé : le jeton du player partirait vers le stockage sur les navigateurs anciens, et l'app Android TV ne suit pas forcément.
- Un conteneur par client : plus de réglages pour rien, l'isolation est déjà dans les clés.
- Retour vers le disque dans la console : le but est de rester sur S3.
- Image MinIO pour les tests : n'est plus publiée sur Docker Hub.

## Conséquences
- Une migration `AddMediaStore` (3 colonnes nullables) ; rien ne change tant que rien n'est branché.
- Le contrat du player gagne `/media/{id}/link` (ajout compatible).
- Sauvegardes : activer les versions ou la copie dans un second centre chez Infomaniak ; il ne reste que la base à sauvegarder.
- Non vérifié avec un vrai compte Infomaniak (adresse, CORS, ACL) : voir `verifications-reelles.md`.
