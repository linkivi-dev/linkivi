# ADR 0051 — Piloter un écran à distance

- **Statut** : proposée (2026-12-23) ; la maquette et ses décisions sont validées, les choix techniques ci-dessous découlent du code
- **Date** : 2026-12-23
- **Décidé par** : Ludovic Prieur (fonction et offre), Claude (technique)

## Contexte
Redémarrer le player, mettre en veille, réveiller, « Forcer publier » et voir l'écran, depuis Linkivi, sur Android, Raspberry Pi et navigateur (`ecrans.md`, règles 52 à 61). Les écrans sont derrière des box : seul l'écran peut ouvrir une connexion. Il en garde déjà une (flux d'événements, ADR 0010). Sur Android, la page parle à l'app par un pont (ADR 0023) ; sur le Pi, Chromium n'a aucun pont.

## Décision
- **La veille est un état, pas un ordre.** L'écran porte « en veille depuis, jusqu'à, par » ; cela compte dans sa révision et part dans l'état (`sleep`). Elle tient donc après une coupure et sans réseau, et le même code sert à tous les appareils.
- **Redémarrer et reprendre les fichiers sont des ordres** : table `screen_commands`, événement `command` du flux, `POST /commands/{id}/receipt`. L'appareil accuse réception **avant** d'agir ; le serveur répond 404 passé une minute, et l'appareil ne fait rien. Un ordre non reçu est renvoyé à la réouverture du flux pendant cette minute.
- **Toutes les actions passent par cette table**, veille et réveil compris (reçus quand l'appareil lit son état) : une même règle d'abandon, et les « dernières actions » de l'onglet. Une veille ou un réveil abandonné remet l'état d'avant, gardé avec l'action. Dix actions gardées par écran.
- **L'avancement et les aperçus restent en mémoire** du serveur (un seul serveur, comme le flux) : une image est rendue à qui l'attend puis oubliée, 1 Mo au plus, JPEG seulement ; un seul envoi à la fois par écran.
- **Android** : le pont gagne `restart`, `capture`, `captured`, `refetch` et `refetched`. `PixelCopy` copie la fenêtre, vidéos natives comprises.
- **Raspberry Pi** : un petit programme Python de la bibliothèque standard, `/usr/lib/linkivi/bridge`, lance Chromium avec `--remote-debugging-pipe` et donne à la page une fonction (`linkiviShell`) : redémarrer, écran allumé ou éteint, prendre l'image. Écran éteint = `cec-ctl` puis `wlr-randr --off`. Aucun port ouvert, aucun droit administrateur.

## Options écartées
- Un service local en HTTP sur le Pi, appelé par la page : Chromium demande maintenant une autorisation pour les adresses locales, impossible à donner sur un écran sans clavier.
- Le Pi connecté lui-même au serveur : un second jeton à appairer et à garder.
- WebRTC ou une image toutes les 5 secondes : refusé par l'utilisateur pour la bande passante.
- `wlopm` pour éteindre l'écran du Pi : cage n'a pas ce protocole ; il a celui de `wlr-randr`.
- Éteindre l'appareil : impossible pour une app Android ordinaire, et un Pi éteint ne se rallume plus à distance (abandonné par l'utilisateur).

## Conséquences
- Le contrat `player-v1` s'étend sans casser les anciens players : ils ignorent l'événement `command` et le champ `sleep`.
- L'aperçu et le vrai redémarrage sur Android demandent un nouvel APK, installé sur chaque appareil ; le Pi se met à jour la nuit et installe `wlr-randr` et `v4l-utils`.
- Avec plusieurs serveurs, les signaux, l'avancement et les aperçus devront passer par un canal partagé, comme le flux.
- L'effet d'un vrai téléviseur (CEC, « Pas de signal ») ne se vérifie qu'en vrai (`verifications-reelles.md`).
