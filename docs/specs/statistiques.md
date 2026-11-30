# Statistiques et historique

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : Expert seulement
- **Maquettes** : à reprendre du POC : `expert-pages-allegees.html`

## But
Savoir ce qui a réellement été diffusé, où et combien de temps : pour le client, et plus tard comme preuve pour la publicité.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Historique de diffusion noté par le player (contenu, début, durée), envoyé par lots, 2 000 en attente hors ligne | garder | Collecté dès la V1 ; stocké en base, 90 jours. |
| Vue d'ensemble des diffusions | simplifier | Une page simple, après la V1. |
| Onglets détaillés (par écran, par contenu, QR, bornes) | abandonner | Hors V1. |
| Historique des actions des membres | simplifier | Voir `organisations.md` (journal d'audit). |
| Informations système (versions, players, compteurs) | simplifier | V1 : version du serveur et des players visibles par l'administrateur. |

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Administrateurs.

## Dépendances
Dépend de : `players` (envoi), `ecrans`. Expose : diffusions à `publicite`.

## Hors périmètre
- Statistiques détaillées

## Vérifications réelles
Rien.
