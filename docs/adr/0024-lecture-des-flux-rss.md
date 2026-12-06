# ADR 0024 — Lecture des flux RSS

- **Statut** : acceptée (2026-12-05, avec la maquette)
- **Date** : 2026-12-05
- **Décidé par** : Ludovic Prieur (maquette `applications-flux-rss.html` validée le 2026-12-05 : « Ok tu peux coder ») ; choix techniques ci-dessous proposés par Claude

## Contexte
L'application Flux RSS, son widget et son élément de composition (`applications.md`, règles 46 à 60) lisent des adresses saisies par les clients. C'est le premier appel sortant du serveur vers une adresse choisie par un client : risque de SSRF (lire une adresse interne du serveur), de XXE (entités XML), de flux énormes ou lents. Les articles doivent arriver sur les écrans sans « Publier » et rester visibles hors ligne.

## Décision
- **Un module `Linkivi.Feeds`** et son interface publique `Linkivi.Feeds.Contracts` (`IFeeds`) : vérifier une adresse, donner les derniers articles d'un flux, servir l'image d'un article, dire depuis quand un flux est en panne. Les Listes (application), les Écrans (widget, player) et les Compositions passent par lui.
- **Appels sortants protégés** (`IFeedSource`, fournisseur « Web ») : `SocketsHttpHandler` dont la connexion vérifie l'adresse IP réellement jointe (pas de bouclage, privée, de liaison, de partage d'opérateur, de multidiffusion ni de métadonnées cloud, IPv4 et IPv6), ce qui couvre les redirections et le changement de DNS ; 5 redirections au plus, http et https seulement, 10 s, 2 Mo par flux et 5 Mo par image, types d'image JPEG, PNG, WebP et GIF.
- **XML sans DTD** (`DtdProcessing.Prohibit`, sans résolveur) ; RSS 2.0, RSS 1.0 et Atom lus à la main avec `XDocument` (pas de paquet) ; HTML des titres et résumés réduit à du texte.
- **Cache en mémoire** du serveur par entreprise et par adresse : un flux est relu au plus toutes les 15 minutes, à la demande (écran ou back-office) ; pas de tâche de fond. En panne, les derniers articles restent servis et l'heure de la première panne est gardée. Un redémarrage du serveur vide le cache : le premier écran qui demande relit le flux.
- **Contrat `player-v1`, compatible** : un contenu peut porter `feed` (adresse du flux pour le player, présentation et réglages) ; `GET /api/player/v1/feeds/{clé}` rend les articles, `GET /api/player/v1/feeds/{clé}/images/{n}` l'image d'un article, pour un flux que l'écran diffuse seulement. Le player garde les articles et leurs images pour le hors ligne, et redemande toutes les 15 minutes. Un player qui ne connaît pas `feed` saute le contenu.
- **Faux fournisseur** (`Feeds:Source` = `Fake`) pour les tests : des flux fixes sous `https://demo.linkivi.test/`.

## Options écartées
- Paquet `System.ServiceModel.Syndication` : n'apporte pas grand-chose sur la lecture de trois formats simples et laisse moins de prise sur la sécurité du XML.
- Lecture du flux par le player lui-même : pas de protection commune, les flux sans CORS seraient illisibles, et chaque écran interrogerait le site du client.
- Table des flux en base : le cache en mémoire suffit tant qu'il n'y a qu'un serveur ; à revoir avec plusieurs serveurs.

## Conséquences
- Le serveur doit pouvoir sortir vers Internet en HTTPS.
- « Flux injoignable depuis 2 h » repart de zéro après un redémarrage.
- Les images des articles passent par le serveur : l'écran ne contacte jamais le site du flux.
