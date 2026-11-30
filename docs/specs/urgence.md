# Alerte d'urgence

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Pro
- **Mode** : Simple et Expert
- **Maquettes** : à reprendre du POC : `urgence.html`

## But
Afficher en quelques secondes un message prioritaire sur les écrans, au-dessus de tout, puis le lever.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Plein écran rouge, titre et message, sans son, sans expiration | garder |  |
| Déclenchée et levée par un administrateur | garder |  |
| Priorité au-dessus de tout autre contenu | garder |  |
| Tous les écrans ou une sélection | simplifier | V1 de l'alerte : tous les écrans de l'organisation ou d'une zone. |
| Modèles de message | abandonner | Hors première version de l'alerte. |
| Déclenchement par appui maintenu | garder | Évite les déclenchements par erreur. |
| Rappel au bout de 12 h (notification et e-mail) | simplifier | Un e-mail de rappel. |
| Déclenchement par l'API ou par Home Assistant | abandonner | Hors V1, voir `api.md`. |
| Application « à installer », pas active d'office | garder |  |

## Questions ouvertes
1. Plan Pro comme dans le POC, ou disponible pour tous (sujet de sécurité) ?

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Administrateurs seulement.

## Dépendances
Dépend de : `ecrans`, `players`. Expose : un message prioritaire au contrat des players.

## Hors périmètre
- Modèles
- Déclenchement externe

## Vérifications réelles
- Délai réel d'affichage sur un parc de vrais boîtiers
