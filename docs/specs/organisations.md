# Organisations, membres, rôles, aires, zones

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Free
- **Mode** : Simple et Expert (aires et périmètres en Expert)
- **Maquettes** : à reprendre du POC : `membres-proprietaire-partage.html`, `aires-zones-depliees.html`

## But
Une organisation regroupe les écrans, contenus et membres d'un client. Les administrateurs invitent des membres et décident ce que chacun voit et gère.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Organisation : nom, fuseau horaire, durée par défaut d'un contenu | garder |  |
| Toute donnée appartient à une organisation ; filtre global et tests d'isolation | garder | Exigence n° 1 ; voir aussi `administration.md` pour le niveau revendeur. |
| Invitation d'un membre par e-mail, renvoi, désactivation | garder |  |
| Deux rôles : Administrateur (tout) et Utilisateur | garder | Forme finale du POC après trois modèles successifs. |
| Au moins un administrateur actif | garder |  |
| Utilisateur : par page, « gère les siens » ou « voit tout en lecture seule » | simplifier | V1 : un utilisateur gère tout sauf les réglages et les membres ; la nuance par page revient si un client la demande. |
| Périmètre d'un utilisateur : zones entières ou écrans un à un | garder | Indispensable dès plusieurs sites. |
| Rôle par aire (ancien modèle) | abandonner | Définitif : remplacé par les deux rôles + périmètre. Le glossaire est à corriger (voir questions). |
| Niveaux de droits sur mesure (pages, intégrations, périmètre) | abandonner | Définitif : retiré par le POC lui-même. |
| Aires de gestion (regroupement de zones) | garder | Avec une zone « Défaut » par aire. |
| Zones ; tout écran est dans une zone | garder |  |
| Partage d'éléments entre aires | abandonner | Hors V1. |
| Sélecteur d'aire global dans l'interface | abandonner | Définitif : retiré par le POC. |
| Retrait d'un membre : ses éléments passent à l'administrateur qui le retire | garder |  |
| « Copier les accès de… » à la création d'un membre | abandonner | Hors V1. |
| Vues « Lieux » et « Personnes », actions en lot sur la page Organisation | abandonner | Hors V1, utile au-delà de 50 écrans. |
| Mode Simple / Expert enregistré sur le compte | simplifier | Règle constante : le Simple montre toutes les applications et cache les réglages avancés. Une seule page par écran, l'Expert ne fait qu'ajouter des sections ; pas de pages doublées. |
| Historique des actions (qui a fait quoi) | simplifier | Journal d'audit minimal : publication, appairage, membres, entrée d'un revendeur. |

## Questions ouvertes
1. Le glossaire dit « un rôle par aire » alors que le POC a fini sur deux rôles + un périmètre. Je propose de corriger le glossaire dans cette PR : d'accord ?
2. Le glossaire définit aussi « Propriétaire » (tous les droits). Est-ce un troisième rôle, ou l'administrateur qui a créé l'espace ?
3. Aires et zones dès la V1, ou zones seules d'abord ?

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Administrateur : tout. Utilisateur : ce que son périmètre couvre, sans réglages ni membres.

## Dépendances
Exposé : organisation courante, membre courant, son rôle et son périmètre (zones, écrans). Utilisé par tous les modules.

## Hors périmètre
- Niveaux de droits sur mesure
- Partage entre aires
- Actions en lot

## Vérifications réelles
Rien.
