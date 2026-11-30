# Home Assistant

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Pro
- **Mode** : Expert seulement
- **Maquettes** : à reprendre du POC : `ha-carte-ecrans.html`, `ha-actions-contenu.html`

## But
Relier Linkivi à la domotique : piloter les écrans depuis Home Assistant et afficher ses états, caméras et messages sur les écrans.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Intégration officielle (HACS), connexion par code, canal temps réel, sans jeton gardé dans le cloud | abandonner | Hors V1 ; c'est la bonne architecture au retour (bidirectionnelle). |
| Commander les écrans depuis Home Assistant (veille, message, compte à rebours, liste) | abandonner | Hors V1 ; passera par l'API publique. |
| Carte « Écrans Linkivi » pour Home Assistant | abandonner | Hors V1. |
| Blueprints et automatisations | abandonner | Hors V1. |
| Message ou caméra en plein écran, priorités | abandonner | Hors V1. |
| Caméras lues par l'écran lui-même | abandonner | Hors V1. |
| Plan du bâtiment 2D/3D | abandonner | Hors V1 ; gros chantier. |
| Widgets « en cours de lecture », minuteur Alexa, santé de l'appareil | abandonner | Hors V1. |
| Éléments Home Assistant dans les compositions | abandonner | Hors V1. |
| Écran « Home Assistant » (type d'écran à tuiles) | abandonner | Définitif : déjà retiré du POC. |

## Questions ouvertes
1. Home Assistant est-il un marché prioritaire après la V1 ? Le POC y a consacré beaucoup de travail.

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
À définir au retour.

## Dépendances
Dépendra de : `api`, `ecrans`, `compositions`, `connexions` (relais).

## Hors périmètre
- Tout le domaine en V1

## Vérifications réelles
- Une vraie installation Home Assistant
