# ADR 0018 — Bande d'images des vidéos

- **Statut** : acceptée
- **Date** : 2026-12-03
- **Décidé par** : Ludovic Prieur (« oui tu peux coder », maquette `applications-video-scenes.html`, décisions 1, 2 et 7)

## Contexte
La barre de l'extrait d'un contenu Vidéo doit montrer les scènes de la vidéo pour qu'on voie où couper. La médiathèque ne garde de chaque vidéo que le fichier converti et une vignette (ADR 0009, ADR 0012).

## Décision
- **Un fichier dérivé de plus** par vidéo, `{organisation}/{média}.film.jpg` : 10 images prises au milieu de dix tranches égales de la vidéo, recadrées au centre en 3:5, de 60 × 100 pixels, posées côte à côte (600 × 100, JPEG, environ 30 Ko).
- **Fait par le serveur** à la conversion, après la vignette, avec la même méthode `FrameAsync` du convertisseur (ffmpeg, ou le faux convertisseur des tests) ; l'assemblage se fait avec SkiaSharp, déjà utilisé pour les images. Un échec est journalisé et ne fait pas échouer la conversion.
- **Rattrapage** : au démarrage, un service de fond fait la bande des vidéos prêtes qui n'en ont pas, une à la fois.
- **Adresse** `/media/{id}/film`, avec les mêmes droits que la vignette ; 404 tant que la bande n'existe pas. La page dessine alors le dégradé.
- `IMediaStorage.LocalFile` donne le chemin d'un fichier stocké pour qu'ffmpeg le lise sans copie ; un stockage objet futur le téléchargera dans le dossier de travail.

## Options écartées
- Images tirées par le navigateur à chaque ouverture : la vidéo entière se télécharge, lent sur une longue vidéo et sur téléphone.
- Dix fichiers séparés : dix requêtes par fenêtre, dix fichiers de plus à effacer.
- Images entières en 16:9 : 4 seulement tiendraient dans la barre.

## Conséquences
- Supprimer un média efface aussi sa bande.
- Les players ne changent pas : la bande ne sert qu'au back-office.
