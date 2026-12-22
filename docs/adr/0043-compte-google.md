# ADR 0043 — Le compte Google de l'entreprise et la copie des présentations

- **Statut** : acceptée (2026-12-22)
- **Date** : 2026-12-22
- **Décidé par** : Ludovic Prieur (maquette `applications-google.html` validée le 2026-12-22 avec les 13 recommandations) ; schéma proposé par Claude

## Contexte
Quatre applications (Google Slides, Sheets, Docs, Drive) montreront des fichiers Google sur les écrans (`applications.md`, règles 120 à 130). Google classe ses accès : lire tout un Drive (`drive.readonly`) est un accès « restreint », avec un audit de sécurité payant chaque année ; lire seulement les fichiers que la personne choisit dans la fenêtre de Google (`drive.file`) ne l'est pas.

## Décision
- **Accès `drive.file` seulement**, avec `openid email` pour nommer le compte. Un fichier entre dans Linkivi uniquement par la **fenêtre de Google** (Google Picker). Linkivi ne parcourt donc aucun dossier de Drive.
- Un module **`Linkivi.Google`**, schéma **`google`**, commun aux quatre applications. Tables : **`accounts`** (une ligne par organisation au plus ; jeton durable **chiffré** par ASP.NET Data Protection, identifiant et adresse du compte, date et auteur de la connexion, date où Google a refusé l'accès), **`preferences`** (« Mise à jour automatique », activée sans ligne), **`files`** (fichiers choisis, avec ce que Google en a dit la dernière fois : nom, date, diapositives, supprimé), **`copies`** (reprises : état, images déjà prises, diapositives ignorées, problème). Filtre global par organisation.
- **Contrats** `IGoogleAccount` et `IGoogleFiles` : les listes ne connaissent ni jeton ni adresse de Google.
- **Connexion** : OAuth 2 avec code, état lié au navigateur et à l'entreprise, PKCE, accès durable. La clé est celle de Google dans Console › Intégrations, la même que pour la connexion des personnes, avec une **deuxième adresse de retour** (`/google/callback`). Case d'accès aux fichiers non cochée : refusé, avec l'explication. Déconnecter révoque le jeton chez Google, sauf si une autre entreprise utilise le même compte Google : Google retirerait alors tous les accès de ce compte à la fois.
- **Fenêtre de Google dans le navigateur** : `/google/picker` donne à un éditeur (ou plus) un **jeton d'une heure au plus**, l'adresse du script de Google et le numéro du projet. C'est le fonctionnement prévu par Google. Ce jeton ne lit et n'écrit que les fichiers déjà choisis pour Linkivi ; il n'est jamais mis en cache ni envoyé aux écrans, et le jeton durable ne quitte pas le serveur. Il n'y a pas de clé d'API à saisir : le numéro du projet vient du début de l'identifiant client.
- **Copie de Google Slides** : lecture de la présentation (format, ordre, diapositives ignorées), puis une image de 1600 px de large par diapositive (`pages.getThumbnail`), en arrière-plan, avec l'identifiant Google de chaque diapositive pour retrouver celles qui sont choisies, téléchargée depuis `google.com` ou `googleusercontent.com` en https seulement, chaque redirection vérifiée. Les images deviennent des médias rattachés au contenu (`IAttachedMedia`), hors de la médiathèque. Google qui ralentit les demandes : attente puis reprise.
- **Mise à jour automatique** : `GoogleAutoUpdater`, sur le modèle de `CanvaAutoUpdater` (ADR 0037) : toutes les minutes, un fichier relu au plus toutes les 10 minutes, une reprise échouée retentée 30 minutes après ; jamais de republication.
- **Faux fournisseur** (`Google:Source` = `Web` par défaut, ou `Fake`) pour les tests et la démo : page d'autorisation, fenêtre de choix et cinq présentations. `Fake` est refusé au démarrage en `Production`.
- **Écran inchangé** : le player reçoit des images, comme pour un diaporama ; le contrat du player ne change pas.

## Options écartées
- Accès à tout le Drive : audit annuel, et bien plus que ce dont Linkivi a besoin.
- Lien « Publier sur le Web » de Google : public, impossible hors ligne, et l'écran dépendrait de Google.
- Export en PDF ou PowerPoint : 10 Mo au plus par fichier chez Google, et une conversion à maintenir.
- Un compte Google par personne : les contenus s'arrêteraient quand une personne part.

## Conséquences
- Une migration `CreateGoogle` ; aucune donnée existante ne change.
- Chez Google, l'application de Linkivi doit déclarer la deuxième adresse de retour et activer trois API (Google Drive, Google Slides, Google Picker). Une clé Google **déjà branchée** pour la connexion des personnes propose tout de suite Google Slides dans le Store : faire ces réglages d'abord, ou couper « Applications » pour Google dans la console.
- Les animations, vidéos et transitions d'une présentation ne passent pas.
- Un dossier Drive suivi n'est pas possible avec cet accès (choisir un dossier ne donne pas ses fichiers) : à revoir après une réponse écrite de Google.
- **Google Drive** (4e livraison) suit la même copie : chaque fichier choisi a la sienne, téléchargée telle quelle (`alt=media`), puis importée comme un média du contenu ; un PDF passe par PDFtoImage (ADR 0045). Le player reçoit des images et des vidéos ordinaires : son contrat ne change pas.
- **Onglet « Google » de Médias** (`medias.md`, règle 25) : il lit les fichiers déjà choisis, sans rien importer. « Copier dans la médiathèque » est la même copie, marquée `to_library` : ses images deviennent des médias ordinaires. « Retirer de Linkivi » marque le fichier `removed` sans l'effacer : les contenus qui le montrent continuent de le suivre. Migration `AddGoogleLibraryCopies`.
- Jamais essayé avec un vrai compte Google (`verifications-reelles.md`).
