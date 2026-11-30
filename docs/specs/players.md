# Players (web, Android, Windows, Raspberry Pi)

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : sans écran dans le back-office (sauf menu de l'écran)
- **Maquettes** : à reprendre du POC : `player-menu-ecran.html`

## But
Le logiciel qui tourne sur l'appareil : il affiche le code d'appairage, puis diffuse sans jamais montrer d'écran noir, même sans réseau.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Player web unique servi par le serveur ; les autres players sont des coquilles autour | garder | Un seul code de rendu. |
| JavaScript « ancien » écrit à la main pour les vieilles WebView | simplifier | TypeScript, types générés depuis le contrat OpenAPI, compilé vers ES2017 (ADR 0001). |
| Contrat : demande de code, sondage de l'appairage, liste publiée, version, accusé de réception | garder | Décrit en OpenAPI versionné. |
| Notification temps réel « version N » + sondage de secours (60 s) + reconnexion progressive | garder |  |
| Bascule entre deux contenus sans écran noir (double tampon) | garder |  |
| Cache des médias et de la dernière liste, démarrage sans réseau (service worker) | garder | Le redémarrage hors ligne n'a jamais été vérifié dans le POC : test E2E obligatoire. |
| Indicateur hors ligne (bordure rouge + pastille) | simplifier | Discret par défaut, réglable. |
| Rechargement nocturne à heure réglable | garder |  |
| Rechargement quand le code du player change | garder |  |
| Rotation et mise à l'échelle selon le format | garder |  |
| Heure aberrante détectée, quota de cache et purge, compatibilité avec un ancien player | garder | Précautions de la spec jamais faites dans le POC. |
| Écran de démarrage avec logo, « Pas de connexion Internet » avant l'appairage | garder |  |
| Menu de l'écran à 3 niveaux protégé par code (réseau, lecture, diagnostic, appareil) | simplifier | V1 : carte d'état (nom, connexion, version) et « Ré-appairer » protégé par code. |
| Coquille Android (WebView plein écran, démarrage auto, immersif, relance après plantage) | garder | Deuxième player après le web ; **Android TV** est le matériel visé en premier (décision du 2026-11-30). |
| Android : capture, veille réelle, batterie, caméra locale | abandonner | Hors V1. |
| Player Windows (instances multiples, installeur, verrouillage borne) | abandonner | Hors V1 ; revient avec les bornes. |
| Player Raspberry Pi (Chromium kiosque, Wi-Fi, rotation, outil de déploiement) | abandonner | Hors V1 ; beaucoup de correctifs Wi-Fi et rotation dans le POC. |
| Historique de diffusion noté par le player, envoyé par lots | garder | Données collectées dès la V1, voir `statistiques.md`. |
| Type et version du player remontés | garder |  |

## Décisions
1. Matériel visé en premier : **Android TV** ; le player web dans un navigateur sert aux tests.
2. WebView minimale : **Android TV 9 avec une WebView Chromium à jour (version 80 ou plus)**. La cible de compilation ES2017 (ADR 0001) laisse de la marge ; un boîtier plus ancien n'est pas pris en charge en V1.

## Règles
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Aucun droit côté player : il ne voit que les données de son écran, par son jeton.

## Dépendances
Dépend du contrat exposé par `ecrans`, `listes`, `applications`, `programmations`.

## Hors périmètre
- Players Windows et Raspberry Pi
- Commandes à distance et capture

## Vérifications réelles
- Diffusion et redémarrage hors ligne sur un vrai boîtier
- Démarrage automatique à l'allumage (varie selon le boîtier)
- Lecture vidéo fluide sur un boîtier d'entrée de gamme
