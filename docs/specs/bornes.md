# Bornes interactives

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Pro
- **Mode** : Simple et Expert
- **Maquettes** : à reprendre du POC : `borne-interactive.html`, `borne-config-epuree.html`, `liste-interactive-editeur.html`

## But
Transformer un écran tactile en borne : un menu de tuiles ouvre des contenus, et sans visiteur l'écran diffuse comme d'habitude.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Menu de tuiles ; chaque tuile ouvre un média, une composition ou une page web | abandonner | Hors V1. |
| Diffusion ordinaire sans toucher ; le premier toucher l'interrompt ; retour automatique | abandonner | Hors V1. |
| Listes interactives (pages, tuiles) et leur éditeur | abandonner | Hors V1. |
| Verrouillage du poste (Windows seulement), accès technicien par appui long + code | abandonner | Hors V1 ; dépend du player Windows. |
| Statistiques de borne (visites, durée, tuiles ouvertes), sans donnée personnelle, 90 jours | abandonner | Hors V1. |
| Même flux de publication que les écrans | garder | Règle à garder au retour. |

## Questions ouvertes
1. Les bornes sont-elles un produit vendu à part (avec le matériel) ou une option du plan Pro ?

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
À définir au retour.

## Dépendances
Dépendra de : `ecrans`, `players` (Windows), `medias`, `compositions`.

## Hors périmètre
- Tout le domaine en V1

## Vérifications réelles
- Vrai poste tactile Windows
