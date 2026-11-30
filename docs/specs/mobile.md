# App mobile

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : pas de mode Simple / Expert dans l'app
- **Maquettes** : à reprendre du POC : `app-mobile-fondation.html`, `app-mobile-carte-ecran.html`

## But
Suivre ses écrans, importer une photo et publier depuis son téléphone.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Back-office utilisable sur téléphone | simplifier | V1 : back-office responsive (largeur mobile vérifiée), pas d'app à part. |
| Pages mobiles dédiées dans une WebView Android, distinctes du site | abandonner | Hors V1 ; au retour, une PWA plutôt qu'une coquille Android. |
| Écrans en cartes, feuille de dépannage d'un écran, connecter un écran | abandonner | Hors V1. |
| Import depuis le téléphone, appareil photo, partage Android vers Linkivi | abandonner | Hors V1. |
| Connexion par empreinte | abandonner | Hors V1. |
| Notifications push réglables | abandonner | Hors V1. |
| Thème clair / sombre automatique | abandonner | Hors V1. |

## Questions ouvertes
1. App mobile à part (PWA) dans les mois qui suivent la V1, ou responsive seulement ?

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Les mêmes que le site.

## Dépendances
Dépendra de : `ecrans`, `medias`, `listes`, `notifications`.

## Hors périmètre
- App à part

## Vérifications réelles
Rien.
