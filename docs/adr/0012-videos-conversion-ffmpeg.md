# ADR 0012 — Vidéos : conversion par ffmpeg en arrière-plan, lecture par le player

- **Statut** : acceptée
- **Date** : 2026-12-01
- **Décidé par** : Ludovic Prieur, le 2026-12-01

## Contexte
La médiathèque accepte les vidéos (spec `medias.md`, règle 11). Les écrans (navigateur, Android, Windows, Raspberry Pi) ne lisent tous qu'un format : MP4 H.264, son AAC. Les fichiers envoyés arrivent dans tous les formats, jusqu'à 2 Go et 2 heures. Une conversion prend de quelques secondes à plusieurs minutes et ne peut pas se faire pendant la requête d'import.

## Décision
- **Outil** : ffmpeg et ffprobe, lancés comme programmes du serveur (paquet `ffmpeg` de Debian sur SRVWEB01). Ils sont derrière l'interface `IVideoConverter` du module Médias, avec deux implémentations choisies par `Media:Converter` :
  - `Ffmpeg` (par défaut), avec les chemins `Media:Ffmpeg` et `Media:Ffprobe` ;
  - `Fake`, pour les tests d'intégration et E2E : pas de ffmpeg, le fichier se décrit lui-même.
  Le vrai convertisseur a ses propres tests sur des vidéos fabriquées par ffmpeg (`FfmpegVideoConverterTests`) : ffmpeg est donc requis en CI et sur le poste qui lance `verifier.ps1`.
- **Format produit** : MP4, H.264 (yuv420p, CRF 23, préréglage « veryfast »), son AAC stéréo 128 kb/s, 1920 × 1080 au plus (1080 × 1920 pour une vidéo debout), 30 images par seconde au plus, orientation appliquée, index en tête du fichier (`+faststart`). Images et son sont jugés séparément : ce qui est déjà dans ce format est copié sans réencodage (`-c:v copy`, `-c:a copy`), même si le fichier est un MOV ou un MKV ; le reste est encodé (précisé le 2026-12-22).
- **Import** : le type est reconnu aux premiers octets (MP4, MOV, M4V, WebM, MKV, AVI). Le fichier va dans `Media:Root/.work`, ffprobe le lit tout de suite : illisible ou plus de 2 heures, il est refusé avec sa raison. Sinon le média est créé à l'état « en conversion », avec les dimensions et la durée lues.
- **Arrière-plan** : un service hébergé (`VideoWorker`) prend les vidéos une à une dans une file en mémoire. Il enregistre l'avancement à chaque 1 % (la plus grande part entre le temps et le nombre d'images donnés par ffmpeg : depuis ffmpeg 7, le temps reste à « N/A » si la piste son est vide, et se fige si elle finit avant l'image), prend la vignette à la première seconde, relit le résultat (dimensions, durée), range le fichier converti et efface l'original (décision 8 de la maquette). Au redémarrage, il reprend les vidéos encore « en conversion » dont l'original est là ; les autres passent « en échec ». Supprimer une vidéo en conversion arrête sa conversion.
- **Lecture** : `/media/{id}` répond par morceaux (`Range`) pour l'aperçu dans le navigateur. Le contrat du player gagne un champ facultatif `video` (faux par défaut) sur chaque élément de `images` : un ancien player qui ne le connaît pas saute la vidéo comme une image illisible. Le player télécharge la vidéo entière (avec son jeton), la garde dans le cache comme les images (hors ligne, règle 10 de `players.md`) et la joue sans son, depuis le début, pendant la durée du contenu.

## Options écartées
- Convertir pendant la requête d'import — une vidéo de 2 Go bloquerait la requête plusieurs minutes et le navigateur abandonnerait.
- Un service de conversion externe (cloud) — coût, envoi des fichiers du client chez un tiers, et une dépendance de plus pour une tâche que ffmpeg fait bien sur le serveur.
- Une bibliothèque .NET qui embarque ffmpeg — mêmes binaires, plus lourds à livrer, et moins faciles à mettre à jour que le paquet Debian.
- Une file persistante (table ou Hangfire) — l'état « en conversion » en base suffit pour reprendre après un redémarrage ; une seule instance du serveur pour l'instant.
- Un nouveau tableau `videos` dans le contrat (v2) — casserait les players existants ; le champ facultatif garde la v1.

## Conséquences
- Le serveur a besoin de ffmpeg (`apt install ffmpeg`) et de place disque pour l'original pendant la conversion (2 Go au plus par vidéo).
- Le proxy HTTPS de SRVWEB01 doit accepter des requêtes de 2 Go (par exemple `client_max_body_size` de nginx) et ne pas couper un envoi long.
- Une seule conversion à la fois : si beaucoup de clients importent en même temps, l'attente s'allonge. À revoir avec plusieurs instances du serveur (file partagée) ou un quota par organisation.
- Le navigateur des tests E2E (Chromium de Playwright) ne lit pas le H.264 : l'E2E joue une vidéo WebM gardée telle quelle par le faux convertisseur. La lecture d'un vrai MP4 se vérifie sur un vrai écran (`verifications-reelles.md`).
