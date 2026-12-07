# ADR 0026 — Écrans synchronisés d'une zone

- **Statut** : acceptée (2026-12-07)
- **Date** : 2026-12-07
- **Décidé par** : Ludovic Prieur (« Ajoute un paramètre dans la zone, même la zone défaut, permettant de synchroniser tous les écrans de la zone », 2026-12-07, sans maquette) ; mise en œuvre proposée par Claude

## Contexte
Plusieurs écrans d'un même lieu (mur d'écrans, accueil avec trois téléviseurs) diffusent souvent la même liste, mais chacun démarre sa boucle à son allumage : ils sont décalés. Les appareils n'ont pas tous une horloge juste.

## Décision
- Un booléen `sync_screens` sur la zone (module Organisations, `ZoneSummary.SyncScreens`), réglé sur la page Zones.
- Le réglage arrive sur un écran au « Publier », comme le reste de ce qu'il affiche : colonne `published_sync` de l'écran, comptée dans sa révision seulement quand elle est vraie (les révisions des autres écrans ne changent pas). Pas d'appel du module Organisations vers le module Écrans.
- Contrat `player-v1`, compatible : l'état porte `sync: true` et `serverTime` (millisecondes depuis 1970, UTC) pour un écran synchronisé. Le player calcule l'écart avec son horloge à chaque lecture de l'état (demi-trajet compris) et compte la boucle depuis le 1er janvier 1970 sur cette horloge corrigée : la boucle est la suite des contenus non retirés par leur période, chacun pour sa durée ; le numéro du tour donne la graine du mélange des diaporamas « Au hasard ». Pas de serveur de temps à part, pas de communication entre écrans.
- Un écran en échec sur un contenu garde sa part de la boucle au lieu de passer au suivant.

## Conséquences
- Précision visée : moins d'une demi-seconde sur un réseau local, sans réglage sur les appareils. Les écarts de décodage vidéo entre deux modèles d'appareils restent possibles.
- Une liste modifiée change la longueur de la boucle : tous les écrans synchronisés qui la diffusent se recalent ensemble au « Publier ».
- Un player qui ne connaît pas `sync` joue seul, comme avant.
