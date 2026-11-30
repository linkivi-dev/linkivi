# Notifications et alertes

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert
- **Maquettes** : à reprendre du POC : `alertes-simple.html`, `centre-notifications.html`

## But
Prévenir les bonnes personnes quand quelque chose ne va pas (écran hors ligne, essai qui se termine), sans les noyer.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Alerte « écran hors ligne depuis N minutes » par e-mail | garder |  |
| Un réglage global : activer, canaux (e-mail, notification), destinataires, types suivis | simplifier | V1 : interrupteur + destinataires (tous les administrateurs ou une adresse). |
| Types : écrans, synchronisations, équipe, abonnement | simplifier | V1 : écrans et abonnement. |
| Centre de notifications dans le back-office, marquer comme lu | abandonner | Hors V1. |
| Notifications push sur téléphone | abandonner | Hors V1, voir `mobile.md`. |
| E-mails via un serveur SMTP réglé pour la plateforme | garder | Réglé par la configuration du serveur, pas dans la console en V1. |
| Toasts dans le back-office | garder |  |

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Administrateurs.

## Dépendances
Dépend de : `ecrans`, `facturation`. Utilisé par : `comptes` (e-mails), `urgence`.

## Hors périmètre
- Centre de notifications
- Push

## Vérifications réelles
- Réception réelle des e-mails d'alerte
