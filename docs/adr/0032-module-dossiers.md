# ADR 0032 — Un module commun pour les dossiers

- **Statut** : acceptée (2026-12-11)
- **Date** : 2026-12-11
- **Décidé par** : Ludovic Prieur (« Ok pour tes recommandations », maquette des dossiers et zones, 18 recommandations, le 2026-12-11) ; schéma proposé par Claude

## Contexte
Médias, Compositions, Listes et Scènes se rangent en dossiers d'un seul niveau, avec les mêmes gestes (`interface.md`, règles 17 à 30). Ces éléments vivent dans trois modules (Médias, Listes, Écrans). Écrire les dossiers trois fois ferait trois tables, trois façons de nommer et d'annuler.

## Décision
- Un module **`Linkivi.Folders`**, schéma **`folders`** : table `folders` (organisation, sorte, nom, création, suppression, éléments à remettre pour « Annuler ») et table `items` (organisation, sorte, élément, dossier, date). Un élément est dans un dossier au plus : clé (organisation, sorte, élément). Filtre global par organisation comme toute table.
- La **sorte** (`FolderKind` : Media, Composition, Playlist, Scene) sépare les dossiers de chaque page.
- Le contrat **`IFolders`** (`Linkivi.Folders.Contracts`) crée, renomme, range, sort, supprime et rétablit ; `FolderDesk` mène les pages, `FolderLabels` range les listes déroulantes. Les composants visibles (`FolderCard`, `FolderTitle`, `NewSplit`…) sont dans `Linkivi.Ui`.
- Le module des dossiers ne connaît pas les éléments : chaque page croise ses propres éléments avec les dossiers, un identifiant qui n'existe plus est ignoré. Supprimer un élément ne touche pas aux dossiers.
- Un dossier supprimé garde un jour la liste de ce qu'il contenait, pour « Annuler » ; il est effacé ensuite.

## Options écartées
- Une colonne « dossier » dans chaque table d'éléments : trois migrations, trois codes, et un module qui lirait les dossiers d'un autre.
- Des dossiers dans le module Organisations : ils rangent le contenu des pages, pas l'entreprise.

## Conséquences
- Une migration (`CreateFolders`) ; aucune donnée existante ne change.
- Une nouvelle page à dossiers n'ajoute qu'une valeur à `FolderKind`.
- Écrans garde ses zones (organisations.md) : glisser un écran sur une zone change sa zone, sans dossier.
