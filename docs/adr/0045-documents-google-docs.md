# ADR 0045 — Les documents Google Docs : des pages en images, mises en mouvement par l'écran

- **Statut** : proposée (2026-12-22)
- **Date** : 2026-12-22
- **Décidé par** : à valider par Ludovic Prieur avec la PR ; suit la maquette `applications-google.html` et sa recommandation 8, validées le 2026-12-22

## Contexte
Une page A4 entière est illisible de loin sur un écran en paysage : par défaut, un document doit défiler, en grand (`applications.md`, règles 129 à 129 quater). Google ne donne pas d'image des pages d'un document, seulement un PDF. La maquette proposait de fabriquer une vidéo du défilement avec ffmpeg.

## Décision
- **Même copie que Google Slides** (ADR 0043) : une ligne de `google.copies` par reprise, des images gardées avec le contenu, la même mise à jour automatique, le même « Publier ». Google donne le document en PDF (`files/{id}/export`, accès `drive.file` déjà accordé, 10 Mo au plus).
- **PDFtoImage** (PDFium, licences MIT et BSD/Apache) transforme chaque page en PNG de 2 000 px de large. Tout se passe dans le processus, sans programme à installer sur le serveur. Il servira aussi aux PDF de Google Drive.
- Pour chaque page, la copie note sa forme et **la place de ce qui est écrit** : couper les marges est un simple cadrage, sans refaire les images.
- **C'est l'écran qui fait défiler**, pas une vidéo. Contrat du player (ajout, version inchangée) : `PlayerImage.document` (pages avec leur cadrage, présentation, durée, fond) ; les adresses des pages sont aussi dans `media`, gardées pour passer hors ligne. Un player qui ne connaît pas `document` saute le contenu.
- **Un seul dessin** (`src/document`), le même sur l'écran et dans l'aperçu de la fenêtre. Le mouvement est une animation du navigateur, confiée à la carte graphique.
- La durée est calculée par le serveur d'après la hauteur de ce qui est montré : une dernière page à moitié vide prend moitié moins de temps.

## Options écartées
- **Une vidéo faite par ffmpeg** : floue sur le texte, une nouvelle vidéo de plusieurs minutes à chaque changement de vitesse, de marge ou d'écran, un fichier par format d'écran, et de la charge sur le serveur. Reste possible si le défilement saccade sur les téléviseurs les plus faibles.
- Le document en HTML : la mise en page, les polices et les tableaux ne sont pas ceux de Google Docs.
- Poppler ou Ghostscript : un programme de plus à installer et à tenir à jour sur le serveur (et licence AGPL pour Ghostscript).

## Conséquences
- Une migration `AddGoogleDocs` : deux colonnes dans `google.copies` ; les copies existantes restent des présentations.
- Aucun réglage de plus chez Google : l'export passe par Google Drive API.
- SkiaSharp passe à la version demandée par PDFtoImage.
- Au-delà de 10 Mo en PDF ou de 100 pages, le document n'est pas repris et la liste le dit.
- La fluidité sur un vrai téléviseur est à vérifier (`verifications-reelles.md`).
