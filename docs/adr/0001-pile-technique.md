# ADR 0001 — Pile technique

- **Statut** : acceptée
- **Date** : 2026-11-30
- **Décidé par** : Ludovic Prieur, le 2026-11-30

## Contexte
Le POC (Blazor Server, .NET 8, données en fichiers) a validé le produit mais n'est pas tenable en prod : fichiers géants, pas de vraie base, isolation entre clients non garantie, 48 tests en échec tolérés. .NET 8 arrive en fin de support ce mois-ci. Le code sera écrit par l'IA : il faut une pile très connue, typée, testable de bout en bout.

## Décision
- **.NET 10 LTS**, ASP.NET Core.
- **Back-office en Blazor** (Web App, rendu interactif côté serveur). Mêmes savoir-faire que le POC.
- **PostgreSQL** + **EF Core** avec migrations. Filtre global par organisation.
- **Monolithe modulaire** : un seul déploiement, un projet par domaine (`src/Modules/Linkivi.<Domaine>`), chaque module expose un projet `Contracts`. Le module ne voit pas les tables des autres.
- **API des players** décrite en **OpenAPI**, versionnée (`/api/player/v1`). Les players ne dépendent que de ce contrat.
- **Player web** d'abord (référence pour les autres) ; Android, Windows, Raspberry Pi restent des coquilles autour du player web.
- **Player web en TypeScript**, types générés depuis le contrat OpenAPI, compilé (esbuild ou Vite) vers **ES2017** pour les navigateurs des téléviseurs et boîtiers.
- **Hébergement auto-hébergé** dans un premier temps : staging et prod sur le serveur maison du POC, déployés par un runner GitHub auto-hébergé.
- **Médias sur le disque du serveur**, derrière une interface de stockage dans le code pour pouvoir passer à un stockage objet plus tard sans toucher aux modules.
- **Tests** : xUnit ; **Testcontainers** (vraie base Postgres) pour l'intégration ; **Playwright** pour l'E2E, lancé en CI.
- **CI/CD** : GitHub Actions. Une PR = build + tests + E2E. Merge sur `main` = déploiement automatique en **staging** ; la **prod** se fait par promotion manuelle d'une version.
- **Observabilité** : logs structurés (Serilog, JSON), `/health`, traces OpenTelemetry.

## Options écartées
- Garder les fichiers JSON du POC — pas de transactions, pas de requêtes, pas d'isolation fiable.
- Microservices — trop de pièces pour une équipe d'une personne et une IA ; le découpage en modules suffit et pourra être extrait plus tard.
- Front séparé en React/Vue — deux piles à maintenir ; Blazor suffit pour un back-office.

## Questions tranchées
1. Hébergement : auto-hébergé sur le serveur maison au départ, faute de compétence DevOps dédiée pour l'instant.
2. Stockage des médias : disque du serveur.
3. Player web : TypeScript compilé, pour que le contrat OpenAPI vérifie le player à la compilation et que l'IA détecte ses erreurs avant l'exécution.
4. Back-office : laissé au choix technique ; Blazor est maintenu. Une seule pile (C#) pour le serveur et l'interface, des composants typés et testables, et aucune API publique à exposer juste pour le back-office. Un front séparé n'apporterait rien tant qu'il n'y a pas d'app mobile à part.
5. Stockage des médias : le disque du serveur d'abord, un stockage S3 ensuite ; l'interface de stockage rend ce passage local au module des médias.

## Conséquences
- Installer le SDK .NET 10 sur le poste.
- Le serveur maison est un point unique de panne : sauvegardes de la base et du dossier des médias à prévoir dès le staging.
- PostgreSQL est à installer sur le serveur maison.
- Le POC continue de tourner sur le même serveur : Linkivi a son propre service, son port, son dossier de données et sa base, sans rien partager avec le POC.
- La WebView minimale supportée doit comprendre ES2017 (Chromium 58 ou plus).
- Ajouter Node.js à la CI pour compiler le player.
- Chaque brique commence par son module, son contrat et ses tests d'isolation.
