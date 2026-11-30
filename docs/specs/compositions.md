# Compositions et éditeur

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert (« Afficher si… » et données en Expert)
- **Maquettes** : à reprendre du POC : `editeur-compositions-simplifie.html`

## But
Créer une affiche ou une page d'information dans Linkivi, sans outil externe, à partir d'un modèle ou d'une page vide.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Éditeur : textes, formes, images, QR code, widgets, calques, annuler/rétablir, aimantation | simplifier | Hors V1 ; au retour, un éditeur minimal (texte, image, forme, QR) sur la base de l'éditeur simplifié. |
| Un seul moteur de rendu pour l'éditeur, l'aperçu et le player | garder | Règle de conception à garder. |
| Le serveur nettoie le document (taille, types, couleurs, polices en liste fermée) et remplace les images par leur adresse à la publication | garder | Règle de conception à garder. |
| Formats paysage, portrait, taille libre | garder |  |
| Polices embarquées en liste fermée | garder |  |
| Modèles génériques, « Mes modèles », galerie par secteur (20 modèles) | simplifier | Quelques modèles génériques ; pas de galerie par secteur (vocabulaire générique). |
| Assistant de création en 4 étapes | simplifier | Une fenêtre « Par quoi commencer ? ». |
| Champs reliés à des données, listes, graphiques, indicateurs, formats de nombres | abandonner | Hors V1 ; voir `connexions.md` (sources de données). |
| « Afficher si… », formes qui clignotent | abandonner | Hors V1. |
| Éléments Home Assistant (états, caméras) | abandonner | Hors V1, voir `home-assistant.md`. |
| Compositions par zone d'un écran découpé | abandonner | Hors V1, suit l'écran découpé. |
| Création et modification par l'IA | abandonner | Hors V1, voir `ia.md`. |
| Carte d'une composition « Sur N écrans » | garder |  |
| Dossiers de compositions | abandonner | Hors V1 (décision du 2026-11-30). |

## Questions ouvertes
1. Les compositions sont-elles dans la V1 (version minimale) ou juste après ?

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Propriétaire, Administrateur, Éditeur : créent et modifient. Lecteur : voit seulement.

## Dépendances
Dépend de : `medias`, `applications` (widgets). Expose : un type de contenu `composition` à `listes`.

## Hors périmètre
- Données reliées
- Galerie par secteur

## Vérifications réelles
Rien.
