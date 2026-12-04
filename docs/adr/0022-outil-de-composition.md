# ADR 0022 — Outil de composition

- **Statut** : acceptée
- **Date** : 2026-12-04
- **Décidé par** : Ludovic Prieur (« ok », 2026-12-04)

## Contexte
Une composition est une affiche faite dans Linkivi (`compositions.md`). Elle se dessine dans un outil plein écran, se montre dans l'aperçu de la liste et sur les écrans. Le POC a tenu deux règles : un seul moteur de rendu, et un document nettoyé par le serveur.

## Décision
- **Contenu d'une liste** : application `composition` du module Listes. Ses réglages (colonne JSON `settings` du contenu, comme Image et Vidéo) portent `name` et `doc`, le document : `{ v: 1, w, h, bg, bgMedia?, guides, els: [...] }`, chaque élément avec `id`, `type` (`text`, `shape`, `image`, `video`, `qr`, `icon`), sa boîte (`x`, `y`, `w`, `h`, `rot`), `opacity`, `locked`, `hidden` et les réglages de son type. Pas de table à part : une composition vit et meurt avec sa ligne.
- **« Mes modèles »** : table `playlists.composition_templates` (nom, document, entreprise, auteur, date). Les huit modèles de Linkivi sont écrits dans le code de l'outil.
- **Nettoyage au serveur** (`CompositionDocument.Clean`) à chaque enregistrement : types et valeurs en liste fermée, nombres bornés, couleurs `#RRGGBB`, liens http(s), médias vérifiés dans la médiathèque de l'entreprise, 200 éléments et 256 Ko au plus. Le navigateur n'est jamais cru.
- **Un seul moteur de rendu** en TypeScript, `src/Linkivi.Player/src/composition/` : il dessine une page en éléments HTML absolus à la taille réelle (1920 × 1080…), mise à l'échelle par une transformation. Le player, l'outil et les aperçus du back-office l'utilisent.
- **L'outil** est écrit en TypeScript dans le même paquet que le player (`src/Linkivi.Player/src/composer/`), compilé par esbuild en `wwwroot/composer/composer.js` avec le player : un seul `npm ci`, un seul moteur, les mêmes tests `node --test`. La page Blazor `/playlists/{id}/compositions/{contentId}` ne fait que l'accueillir (données de départ et textes traduits dans la page).
- **Enregistrement** : `PUT /playlists/{id}/compositions/{contentId}` en JSON, avec le jeton antiforgery en en-tête et la version de la liste (refus si elle a changé, règle 20). PUT plutôt que POST : la limite de 30 envois de formulaires par minute vise les formulaires, pas l'enregistrement automatique. Import : `POST /playlists/compositions/media` (multipart, mêmes règles que la médiathèque).
- **QR codes** : bibliothèque `qrcode-generator` (MIT, sans dépendance, 2.0.4), embarquée dans le moteur : le QR code est dessiné sur l'écran lui-même, hors ligne, sans service externe.
- **Polices** : IBM Plex Sans (déjà là), Montserrat, Merriweather, Bebas Neue, JetBrains Mono, en woff2 (licence SIL OFL) tirées des paquets `@fontsource` et servies par Linkivi au back-office et au player.
- **Contrat `player-v1` étendu, compatible** : `PlayerImage.composition` (chaîne JSON du document, médias remplacés par leur adresse `/api/player/v1/media/{id}`) et `PlayerImage.media` (ces adresses, pour les garder hors ligne). L'`url` d'une composition est vide : un player ancien la saute comme un fichier illisible.

## Amendement du 2026-12-04 : bibliothèque de compositions
L'utilisateur veut créer et faire évoluer les compositions hors des listes, et une même composition dans plusieurs listes (maquette `compositions-bibliotheque.html` validée).
- **Table `playlists.compositions`** (nom, document `jsonb`, créée par / le, modifiée le, `xmin` pour refuser un enregistrement sur une version dépassée). Le contenu `composition` d'une liste ne garde plus que `compositionId` dans ses réglages ; son nom et sa page sont lus dans la table.
- **Publier fige la page** : la liste publiée garde le nom et le document au moment de « Publier » (avec `compositionId`), comme avant ; le player et le contrat `player-v1` ne changent pas.
- **Modifier une composition** lève la révision du brouillon de chaque liste qui l'utilise : ses écrans passent « À publier ».
- **Médias** : les compositions de la bibliothèque déclarent leurs médias par un second `IMediaUsage` du module (« Composition « … » », lien vers l'outil) ; les listes ne comptent plus que les médias de leur version publiée pour les compositions.
- **Reprise** : une migration copie chaque composition des listes dans la table (même identifiant) et ne laisse que `compositionId` dans le contenu.
- L'outil s'ouvre à `/compositions/{id}` (ou `/compositions/new`, avec `?playlist=` et `?at=` depuis une liste) et enregistre par `PUT /compositions/{id|new}`.

## Options écartées
- Rendre une image PNG au serveur à la publication : un second moteur (navigateur sans tête au serveur), du texte flou en 4K, pas de vidéo.
- Outil en Blazor interactif : le back-office est rendu au serveur sans circuit ; le glisser-déposer fin demande du JavaScript de toute façon.
- Une table `compositions` à part : écartée au départ (une composition par liste), retenue par l'amendement du 2026-12-04.
- Fabriquer les QR codes au serveur : le player devrait télécharger une image de plus et le QR ne suivrait pas la couleur choisie sans aller-retour.

## Conséquences
- Les coquilles Android TV, Raspberry Pi et Windows affichent les compositions sans rien de plus : elles embarquent le player web.
- Le retour de « Dynamique » et « Données » ajoutera des types d'éléments au document (`v` reste 1 tant que l'ajout est compatible).
