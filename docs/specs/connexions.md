# Comptes connectés, drives, sources de données

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : Expert seulement
- **Maquettes** : à reprendre du POC : `assistant-drive-selection.html`, `modeles-sources-de-donnees.html`

## But
Brancher Linkivi sur les services du client (stockage en ligne, calendriers, bases de données) pour que les écrans suivent tout seuls.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Compte connecté par fournisseur (Microsoft, Google, Dropbox…), partagé par les applications de ce fournisseur | garder | Hors V1, mais le modèle (un compte par fournisseur et par organisation) est à garder. |
| OAuth avec PKCE, jetons chiffrés, reconnexion signalée | garder | Hors V1. |
| Google Drive, OneDrive, Dropbox, Nextcloud, SFTP : dossier synchronisé vers la médiathèque | simplifier | Hors V1 ; au retour, un seul modèle « source de fichiers synchronisée ». Jamais essayé sur de vrais serveurs. |
| Canva : dossiers synchronisés, assistant d'ajout | abandonner | Hors V1 ; premier candidat au retour. Jamais essayé avec un vrai compte. |
| Immich | abandonner | Hors V1. |
| Sources de données (SQL Server, PostgreSQL, MySQL, API, fichiers), jeux de données, historique | abandonner | Hors V1 (plan Pro). |
| Relais installé chez le client (sortant seulement, lecture seule) | abandonner | Hors V1 ; vient avec les sources de données et Home Assistant. |
| Faux fournisseur pour chaque service externe | garder | Règle du projet. |

## Questions ouvertes
1. Après la V1, quel connecteur d'abord : Canva, Microsoft 365 ou Google ?

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Administrateur seulement.

## Dépendances
Dépend de : `organisations`. Expose : comptes et fichiers synchronisés à `medias` et `applications`.

## Hors périmètre
- Tous les connecteurs en V1

## Vérifications réelles
- Chaque connecteur avec un vrai compte, avant sa mise en vente
