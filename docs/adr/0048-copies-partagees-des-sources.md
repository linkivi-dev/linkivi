# ADR 0048 — Une copie par fichier de source, partagée entre les contenus

- **Statut** : proposée
- **Date** : 2026-12-23
- **Décidé par** : Ludovic Prieur pour le comportement (maquette `applications-sources-medias.html`, 8 recommandations) ; choix technique à confirmer par la fusion

## Contexte
Image, Vidéo et les deux diaporamas ne connaissent que des médias prêts, repérés par leur identifiant. Ils doivent maintenant montrer une photo Immich, un fichier Google Drive ou une page Canva : copiés en arrière-plan, suivis, comptés une seule fois dans la place de l'offre, et réglables avant d'être prêts.

## Décision
- **Une table `playlists.picked_files`** : une ligne par fichier de source et par entreprise (source, identifiant, page pour Canva, image ou vidéo), avec la copie prête, celle en cours, la version de l'original et le dernier problème. Un index unique garantit la copie partagée.
- **Les réglages des contenus ne changent pas de forme.** Tant que rien n'est prêt, `MediaId` porte l'identifiant de la ligne ; il est remplacé par le vrai média dès que la copie est prête, dans tous les brouillons. L'origine d'un média se retrouve par cette table.
- **La publication laisse de côté** les éléments pas encore prêts. Le format publié et le player ne changent pas.
- **Un seul passage pour les trois sources**, toutes les 3 secondes et seulement pour les lignes en attente : il lit l'état des copies par les contrats existants, attend la conversion des vidéos, puis remplace. Il reprend seul après un redémarrage.
- **Le suivi** utilise les passages existants de Canva et de Google Drive (`ICanvaFollower`, `IGoogleFollower`).
- **Immich** apprend à copier un élément seul gardé avec un contenu (`IImmichCopies.KeepAsync`), dans la table des copies vers la médiathèque, avec une colonne `Attached`.

## Options écartées
- Écrire l'origine dans les réglages de chaque contenu : une copie par contenu, et trois formats de réglages à faire évoluer.
- Importer dans la médiathèque : elle se remplirait de fichiers que personne n'a importés, et supprimer une image casserait le suivi.
- Un écouteur par source et un autre pour la fin des conversions : cinq chemins pour le même remplacement, et des courses entre eux.

## Conséquences
- Deux migrations : `AddPickedFiles` (listes) et `AddAttachedCopies` (Immich).
- Une source de plus = une correspondance dans `PickedCopies` et un onglet.
- Le remplacement change la version de la liste. Une fenêtre ouverte avant l'arrivée d'une première copie reste valable : la liste garde les versions remplacées par ces seules copies (`copied_versions`), et les identifiants d'attente postés sont traduits. Un changement fait par quelqu'un, ou la mise à jour d'une copie déjà montrée, la rend périmée comme avant.
