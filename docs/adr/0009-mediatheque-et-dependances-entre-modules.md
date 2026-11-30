# ADR 0009 — Médiathèque : fichiers, images et dépendances entre modules

- **Statut** : acceptée
- **Date** : 2026-11-30
- **Décidé par** : Ludovic Prieur, le 2026-11-30

## Contexte
La tranche verticale ajoute trois modules : Médias, Listes, puis Écrans. L'ADR 0001 a fixé les médias sur le disque du serveur, derrière une interface de stockage. Il reste à choisir comment lire les images (orientation, dimensions, vignette), comment servir les fichiers sans les rendre publics, et comment un module apprend qu'un autre utilise ses données (on ne supprime pas un média utilisé par une liste, ni une liste diffusée par un écran) sans lire ses tables (ADR 0004).

## Décision
- **Modules** : `Linkivi.Media`, `Linkivi.Playlists`, `Linkivi.Screens`, chacun avec son schéma et ses `Contracts`, comme `Organizations`. Chaque table porte `organization_id` et a son test d'isolation.
- **Contenus d'une liste** : une ligne par contenu, avec l'application (`image` dans la tranche), sa position, sa durée et ses réglages en `jsonb` (pour Image : l'identifiant du média). Les médias qu'un contenu utilise sont aussi notés dans une table de liens, pour que `IMediaUsage` réponde par une requête simple, quelle que soit l'application. Le socle des applications ajoutera d'autres applications sans changer ces tables.
- **Stockage** : interface `IMediaStorage` (écrire, lire, effacer un fichier). Première version : le disque, sous le dossier donné par la configuration `Media:Root`, rangé en `<organisation>/<média>.<ext>` et `<organisation>/<média>.thumb.jpg`. Un fichier n'est jamais réécrit : renommer un média ne touche que la base.
- **Images** : bibliothèque **SkiaSharp** (licence MIT), avec ses binaires Linux sans dépendance. Elle reconnaît le type au contenu, lit les dimensions et l'orientation EXIF, et fait la vignette (400 px de large, JPEG). Une photo dont l'orientation n'est pas « normale » est réenregistrée redressée, parce que Chromium 80 n'applique pas l'EXIF tout seul. Les autres sont gardées telles quelles.
- **Servir les fichiers** : jamais par un dossier statique.
  - Le back-office lit `/media/{id}` et `/media/{id}/thumbnail` avec la session et le filtre d'organisation.
  - Le player lit les images par son jeton (ADR 0010), et seulement celles de la liste qu'il diffuse.
  - Réponses `Cache-Control: private, no-cache` avec un `ETag` : le navigateur garde le fichier mais redemande à chaque affichage, et le serveur revérifie la session ou le jeton avant de répondre « inchangé » (304). Un membre retiré ou un écran supprimé ne lit donc plus rien, même depuis son cache. Le cache hors ligne du player (4e PR) est géré par le player lui-même et vidé quand son jeton est refusé.
- **Dépendances entre modules, toujours dans un seul sens** :
  - Listes dépend de `Media.Contracts` : pour lire les médias.
  - Écrans dépend de `Playlists.Contracts` : pour lire la version publiée d'une liste.
  - Pour l'autre sens, le module qui possède la donnée publie une interface d'**usage**, implémentée par le module qui l'utilise :
    - `IMediaUsage` (dans `Media.Contracts`), implémentée par Listes, répond « quelles listes utilisent ce média ? ».
    - `IPlaylistUsage` (dans `Playlists.Contracts`), implémentée par Écrans, répond « quels écrans diffusent cette liste ? ».
  - Avant le module Écrans, `IPlaylistUsage` n'a pas d'implémentation et vaut « aucun écran ».

## Options écartées
- ImageSharp — licence commerciale au-delà d'un certain chiffre d'affaires.
- Magick.NET — plus lourd, et il apporte des formats dangereux (PostScript, SVG) qu'il faudrait désactiver.
- Fichiers servis depuis `wwwroot` avec une adresse difficile à deviner — une adresse qui circule reste lisible par n'importe qui, sans organisation ni jeton.
- Listes et Écrans qui lisent les tables de Médias et de Listes pour vérifier les usages — interdit par l'ADR 0004.
- Un seul module « Contenus » pour médias et listes — il grossirait avec chaque type de contenu.

## Conséquences
- Le dossier `Media:Root` doit être sauvegardé avec la base (ADR 0001). En staging et en prod, il est hors du dossier de l'application.
- Passer à un stockage objet (S3) ne touche que l'implémentation d'`IMediaStorage`.
- Les vidéos (après la tranche) ajouteront ffmpeg derrière une interface, et une vignette tirée de la vidéo.
- Les tests d'intégration utilisent un dossier temporaire par test ; aucun fichier n'est laissé sur le disque.
