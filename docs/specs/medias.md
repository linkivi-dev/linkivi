# Médias, médiathèque, dossiers, partage

- **Statut** : validée le 2026-11-30 (images)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert
- **Maquettes** : `maquettes/medias-mediatheque.html` (validée le 2026-11-30), `maquettes/medias-visionneuse-retouche.html` (validée le 2026-12-02)

## But
Importer ses images et vidéos une fois, les retrouver facilement et les utiliser dans toutes ses listes.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Import d'images (jpg, png, gif, webp, svg) par bouton ou glisser-déposer, progression par fichier | garder | Tranche verticale n° 1 : l'image. |
| Vidéos de presque tous formats converties en MP4 H.264, 1080p maximum | garder | ffmpeg seulement. |
| Vignettes des vidéos, dimensions et format affichés | garder |  |
| Import par adresse web, téléchargé par le serveur (2 Go max, jamais le réseau interne) | garder | Derrière la protection des appels sortants. |
| Fichiers rangés par organisation et par membre | garder | Sur le disque du serveur (ADR 0001), derrière une interface de stockage pour pouvoir changer plus tard. |
| Filtre par type et recherche | garder |  |
| Dossiers, sous-dossiers, déplacer, glisser-déposer | abandonner | Hors V1 (décision du 2026-11-30). Médiathèque à plat, recherche et filtre par type. |
| Propriétaire de chaque élément ; partage à des personnes ou à toute l'organisation, « peut utiliser / peut modifier », lien vivant | abandonner | Hors V1 (décision du 2026-11-30). Tout est à l'organisation. |
| Racine de la médiathèque réservée aux administrateurs | abandonner | Hors V1, suit le partage fin. |
| Le média importé « rebondit » là où il est rangé | abandonner | Définitif : effet de confort. |
| Pack d'exemples et images de démonstration | simplifier | Quelques images libres de droits, neutres, pour les premiers pas. |
| Présentations (PowerPoint, Google Slides, Docs) converties en images | abandonner | Hors V1 ; jamais essayé sur de vrais fichiers. |
| PDF affiché page par page | abandonner | Hors V1 ; premier candidat au retour parmi les documents. |
| Import de documents depuis l'ordinateur (LibreOffice) | abandonner | Hors V1. |
| Orientation des photos corrigée (EXIF) | garder | Petit et utile. |
| Analyse des images par l'IA (description, mots-clés) | abandonner | Hors V1, voir `ia.md`. |
| Origine d'un média synchronisé (Drive, Canva) et dossier « nom_médias » | abandonner | Hors V1, voir `connexions.md`. |

## Questions ouvertes
1. Quota de stockage par plan : à fixer avant la V1 (pas dans la tranche).

## Règles
Première PR de la tranche verticale (découpage dans `players.md`) : règles 1 à 10, images seulement. Les vidéos (règle 11) sont codées depuis le 2026-12-01 (ADR 0012) ; l'import par adresse web (règle 12) viendra plus tard.

### Import
1. On importe des images JPEG, PNG, GIF et WebP depuis son ordinateur, jusqu'à 20 fichiers à la fois, 25 Mo au plus par fichier.
2. Le type est reconnu au contenu du fichier, pas à son extension. Un fichier refusé n'empêche pas les autres : la page dit, pour chacun, « importé » ou la raison du refus (« type non pris en charge », « fichier trop lourd », « fichier illisible », « vidéo de plus de 2 heures »).
3. Les SVG sont refusés en V1 : ils peuvent contenir du code.
4. À l'import, l'orientation de la photo est corrigée (EXIF), les dimensions sont relevées et une vignette est créée.
5. Le nom d'un média est le nom du fichier sans son extension, 100 caractères au plus. On peut le renommer. Deux médias peuvent avoir le même nom ; importer deux fois le même fichier crée deux médias.

### Médiathèque
6. La page Médias montre les médias de l'organisation en cartes de la même taille que celles des listes (240 px de large au moins ; deux par ligne sur téléphone), les plus récents d'abord, avec le nom, les dimensions et le poids, 60 à la fois puis « Afficher plus ». On cherche par nom et on filtre avec le panneau « Filtres » (`interface.md`, règles 6 à 11) : Type (Images, Vidéos), État (Prêt, En conversion, Échec), Utilisation (Dans une liste, Dans aucune liste), Format (Paysage, Portrait, Carré), Ajouté (7 derniers jours, 30 derniers jours) ; Trier par : Plus récents (par défaut), Nom, Taille. Cliquer une vignette ouvre la fenêtre du média : nom et informations à gauche (dont les listes qui l'utilisent), aperçu à droite.
7. Les fichiers sont rangés par organisation sur le disque du serveur, derrière une interface de stockage. Ils ne sont jamais publics : le back-office les sert à un membre connecté de l'organisation, le player à un écran de l'organisation par son jeton.

### Supprimer
8. Supprimer un média demande une confirmation et efface le fichier.
9. Un média utilisé dans une liste (brouillon ou version publiée) ne peut pas être supprimé : la fenêtre nomme les listes qui l'utilisent.
10. La médiathèque compte dans le quota de stockage de l'organisation : sans quota dans la tranche (question ouverte 1).

### Vidéos
11. Vidéos (maquette `maquettes/listes-applications-videos.html`, validée le 2026-12-01) : on importe images et vidéos dans la même fenêtre. Formats MP4, MOV, WebM, AVI, MKV, M4V, reconnus au contenu ; 2 Go et 2 heures au plus par vidéo. Le serveur convertit chaque vidéo en MP4 (H.264, son AAC, 1080p et 30 images par seconde au plus, orientation corrigée), derrière une interface avec un faux convertisseur pour les tests ; une vidéo déjà dans ce format est seulement vérifiée. Seule la version convertie est gardée. La vignette est prise à la première seconde ; la durée et les dimensions sont relevées. La conversion se fait en arrière-plan : la fenêtre d'import et la vignette montrent son avancement, la vidéo n'est utilisable qu'une fois prête ; si elle échoue, la vignette le dit et propose de supprimer. Sur les écrans, les vidéos sont jouées sans son (réglage par écran plus tard).
### Plus tard
12. Import par adresse web, téléchargé par le serveur (2 Go au plus, jamais vers le réseau interne).

## Parcours
### P1 — Importer des images
Éditeur : Médiathèque → Importer → choisir deux photos et un PDF → les deux photos apparaissent en tête de la médiathèque ; le PDF est refusé avec sa raison.

### P2 — Renommer puis supprimer un média
Éditeur : Médiathèque → « IMG_2041 » → Renommer « Façade » → Supprimer → confirmer → le média disparaît.

### P3 — Média utilisé par une liste
Éditeur : supprimer « Façade », utilisée par la liste « Bienvenue » → la fenêtre dit « Utilisé par : Bienvenue » et ne propose pas de supprimer.

## Cas limites et erreurs
- Fichier coupé pendant l'envoi ou image corrompue : refusée, « image illisible ».
- Image très grande (plus de 8 000 px de côté) : refusée, « image trop grande ».
- GIF animé : importé ; l'animation est jouée par le player.
- Disque du serveur plein : l'import est refusé avec « Import impossible pour le moment », les médias existants ne bougent pas, une erreur est journalisée côté serveur.
- Deux personnes renomment le même média en même temps : la seconde voit « Ce média a changé, rechargez la page ».

## Écarts avec la maquette (V1)
- La règle 9 (« Utilisée par ») compte la version publiée d'une liste autant que son brouillon : une image retirée du brouillon reste utilisée tant que la liste n'est pas republiée.
- Le parcours P3 est couvert par des tests d'intégration avec de vraies listes ; il n'a pas de test E2E propre.
- Vidéos (règle 11) : la fenêtre d'import montre une seule barre « Envoi… 38 % » pour l'ensemble des fichiers, pas une ligne par fichier ; dès l'envoi fini, elle se ferme et c'est la vignette de chaque vidéo qui montre « Conversion… 64 % ». Si un fichier est refusé, la fenêtre reste ouverte avec la raison.
- La fenêtre d'une vidéo dit « son conservé » ou « sans son » ; le poids rappelle le format et le poids du fichier d'origine, qui n'est pas gardé.

## Droits
Propriétaire, Administrateur, Éditeur : gèrent toute la médiathèque de l'organisation en V1. Lecteur : voit seulement. Le partage fin par élément vient après la V1.

## Dépendances
Dépend de : `organisations`. Expose : médias prêts (adresse, type, dimensions, durée) à `listes`, `applications`, `compositions`.

## Hors périmètre
- Documents (PDF, présentations)
- Dossiers
- Partage fin
- Analyse IA

## Vérifications réelles
- Conversion vidéo sur le serveur de prod (ffmpeg installé, durée de conversion d'un gros fichier)
