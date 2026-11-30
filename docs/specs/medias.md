# Médias, médiathèque, dossiers, partage

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert
- **Maquettes** : à reprendre du POC : `mediatheque-*.html`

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
1. Quota de stockage par plan : à fixer avant la V1 ?

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Administrateur et utilisateur : gèrent toute la médiathèque de l'organisation en V1 (règle commune de `organisations.md`). Le partage fin par élément vient après la V1.

## Dépendances
Dépend de : `organisations`. Expose : médias prêts (adresse, type, dimensions, durée) à `listes`, `applications`, `compositions`.

## Hors périmètre
- Documents (PDF, présentations)
- Dossiers
- Partage fin
- Analyse IA

## Vérifications réelles
- Conversion vidéo sur le serveur de prod (ffmpeg installé, durée de conversion d'un gros fichier)
