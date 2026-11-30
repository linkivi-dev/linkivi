# ADR 0001 — Pile technique

- **Statut** : proposée
- **Date** : 2026-11-30
- **Décidé par** : à valider par l'utilisateur

## Contexte
Le POC (Blazor Server, .NET 8, données en fichiers) a validé le produit mais n'est pas tenable en prod : fichiers géants, pas de vraie base, isolation entre clients non garantie, 48 tests en échec tolérés. .NET 8 arrive en fin de support ce mois-ci. Le code sera écrit par l'IA : il faut une pile très connue, typée, testable de bout en bout.

## Décision
- **.NET 10 LTS**, ASP.NET Core.
- **Back-office en Blazor** (Web App, rendu interactif côté serveur). Mêmes savoir-faire que le POC.
- **PostgreSQL** + **EF Core** avec migrations. Filtre global par organisation.
- **Monolithe modulaire** : un seul déploiement, un projet par domaine (`src/Modules/Linkivi.<Domaine>`), chaque module expose un projet `Contracts`. Le module ne voit pas les tables des autres.
- **API des players** décrite en **OpenAPI**, versionnée (`/api/player/v1`). Les players ne dépendent que de ce contrat.
- **Player web** d'abord (référence pour les autres) ; Android, Windows, Raspberry Pi restent des coquilles autour du player web.
- **Tests** : xUnit ; **Testcontainers** (vraie base Postgres) pour l'intégration ; **Playwright** pour l'E2E, lancé en CI.
- **CI/CD** : GitHub Actions. Une PR = build + tests + E2E. Merge sur `main` = déploiement automatique en **staging** ; la **prod** se fait par promotion manuelle d'une version.
- **Observabilité** : logs structurés (Serilog, JSON), `/health`, traces OpenTelemetry.

## Options écartées
- Garder les fichiers JSON du POC — pas de transactions, pas de requêtes, pas d'isolation fiable.
- Microservices — trop de pièces pour une équipe d'une personne et une IA ; le découpage en modules suffit et pourra être extrait plus tard.
- Front séparé en React/Vue — deux piles à maintenir ; Blazor suffit pour un back-office.

## Questions ouvertes
1. Hébergement de staging et prod : même serveur maison que le POC (runner auto-hébergé) ou un hébergeur ?
2. Stockage des médias : disque du serveur ou stockage objet (S3 compatible) ?
3. Player web : JavaScript simple comme le POC, ou TypeScript compilé ?

## Conséquences
- Installer le SDK .NET 10 sur le poste.
- Chaque brique commence par son module, son contrat et ses tests d'isolation.
