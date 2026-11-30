# Organisations, membres, rôles, aires, zones

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert (aires et périmètres en Expert)
- **Maquettes** : à reprendre du POC : `membres-proprietaire-partage.html`, `aires-zones-depliees.html`

## But
Une organisation regroupe les écrans, contenus et membres d'un client. Les administrateurs invitent des membres et décident ce que chacun voit et gère.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Organisation : nom, fuseau horaire, durée par défaut d'un contenu | garder |  |
| Toute donnée appartient à une organisation ; filtre global et tests d'isolation | garder | Exigence n° 1. Le niveau revendeur viendra au-dessus, après la V1. |
| Invitation d'un membre par e-mail, renvoi, désactivation | garder |  |
| Deux rôles : Administrateur (tout) et Utilisateur | simplifier | La gestion des rôles est à revoir (décision du 2026-11-30) : voir « Modèle de rôles proposé ». |
| Au moins un administrateur actif | garder |  |
| Utilisateur : par page, « gère les siens » ou « voit tout en lecture seule » | abandonner | Remplacé par des rôles fixes (voir « Modèle de rôles proposé »). |
| Périmètre d'un utilisateur : zones entières ou écrans un à un | simplifier | Périmètre par aire (voir « Modèle de rôles proposé »). |
| Rôle par aire (ancien modèle) | abandonner | Définitif : voir « Modèle de rôles proposé ». |
| Niveaux de droits sur mesure (pages, intégrations, périmètre) | abandonner | Définitif : retiré par le POC lui-même. |
| Aires de gestion (regroupement de zones) | garder | Avec une zone « Défaut » par aire. |
| Zones ; tout écran est dans une zone | garder |  |
| Partage d'éléments entre aires | abandonner | Hors V1. |
| Sélecteur d'aire global dans l'interface | abandonner | Définitif : retiré par le POC. |
| Retrait d'un membre : ses éléments passent à l'administrateur qui le retire | garder |  |
| « Copier les accès de… » à la création d'un membre | abandonner | Hors V1. |
| Vues « Lieux » et « Personnes », actions en lot sur la page Organisation | abandonner | Hors V1, utile au-delà de 50 écrans. |
| Mode Simple / Expert enregistré sur le compte | simplifier | Règle constante : le Simple montre toutes les applications et cache les réglages avancés. Une seule page par écran, l'Expert ne fait qu'ajouter des sections ; pas de pages doublées. |
| Historique des actions (qui a fait quoi) | simplifier | Journal d'audit minimal : publication, appairage, membres. |

## Modèle de rôles proposé (à valider)
Un membre a **un seul rôle** dans l'organisation et, selon ce rôle, un **périmètre** : toute l'organisation ou une liste d'aires.

| Rôle | Périmètre | Ce qu'il fait |
|---|---|---|
| Propriétaire | toute l'organisation | Tout, plus l'abonnement, la suppression de l'organisation et le transfert de propriété. Exactement un par organisation. |
| Administrateur | toute l'organisation | Tout sauf l'abonnement et la suppression : membres, réglages, aires et zones, écrans, contenus, publication. |
| Éditeur | aires choisies, ou toute l'organisation | Crée et modifie médias, listes et programmations ; appaire et publie sur les écrans de ses aires. Ni membres ni réglages. |
| Lecteur | aires choisies, ou toute l'organisation | Voit l'état des écrans et les contenus, sans rien modifier. |

- Médias et listes sont à toute l'organisation en V1 (pas de partage) : le périmètre ne filtre que les écrans, donc la publication et les programmations.
- Un rôle par aire est écarté : chaque membre aurait une matrice de droits à régler, ce qui est difficile à comprendre et à tester.
- Plus tard, sans changer ce modèle : « soumis à approbation » (case sur l'Éditeur) et périmètre par zone.

## Questions ouvertes
1. Le modèle de rôles ci-dessus te convient-il ? Le glossaire sera corrigé une fois le modèle validé.
2. Aires et zones dès la V1, ou zones seules d'abord ?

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
