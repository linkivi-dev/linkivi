# API publique et webhooks

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Pro
- **Mode** : Expert seulement
- **Maquettes** : à reprendre du POC : `api-webhooks.html`

## But
Permettre aux clients de piloter Linkivi depuis leurs propres outils : superviser les écrans, envoyer des données, recevoir des événements.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Clés d'API (préfixe `lkv_`, empreinte seule en base, somme de contrôle, expiration, renouvellement avec ancienne clé valable 24 h) | abandonner | Hors V1 ; conception à reprendre telle quelle. |
| Adresses IP autorisées, limites par organisation, débit par clé | abandonner | Hors V1. |
| Erreurs `problem+json` avec identifiant de requête, idempotence | garder | À appliquer dès la V1 à l'API interne et à celle des players. |
| Webhooks signés, secret renouvelable, journal des envois | abandonner | Hors V1. |
| Modules : supervision des écrans, événements de publication, envoi de données, commandes | abandonner | Hors V1. |
| Documentation OpenAPI générée et page publique aux couleurs du revendeur | simplifier | L'OpenAPI existe dès la V1 (players) ; la page publique vient avec l'API. |

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Administrateurs, en mode Expert.

## Dépendances
Dépendra de : `ecrans`, `listes`, `connexions`.

## Hors périmètre
- Tout le domaine en V1, sauf le format d'erreur

## Vérifications réelles
Rien.
