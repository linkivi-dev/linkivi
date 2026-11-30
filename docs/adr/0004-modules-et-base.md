# ADR 0004 — Modules, base de données et tests

- **Statut** : acceptée
- **Date** : 2026-11-30
- **Décidé par** : Ludovic Prieur, le 2026-11-30

## Contexte
Le squelette applicatif fixe comment un module se branche sur l'hôte, comment il range ses tables et comment on prouve qu'il respecte ses frontières. Ces choix s'appliqueront à toutes les briques suivantes.

## Décision
- **Noyau `Linkivi.Modularity`** : un module implémente `IModule` (services et routes) et s'inscrit dans `ModuleCatalog` de l'hôte, seul endroit qui connaît la liste des modules.
- **Un schéma PostgreSQL par module** : son contexte EF Core hérite de `ModuleDbContext<T>` et déclare `Schema`. Tables **et** historique des migrations (`__ef_migrations_history`) sont dans ce schéma ; `public` est interdit, deux modules ne partagent jamais un schéma.
- **Noms en snake_case** dans la base (`EFCore.NamingConventions`) : tables et colonnes lisibles en SQL sans guillemets.
- **Migrations appliquées au démarrage** de l'hôte, module par module (`Database:MigrateOnStartup`, vrai par défaut).
- **Frontières vérifiées par un test** (`Linkivi.Architecture.Tests`) : un module ne référence que le noyau et des `.Contracts` ; un `.Contracts` ne référence que d'autres `.Contracts` ; le noyau ne référence rien de Linkivi. Le même projet contrôle la taille des fichiers (500 lignes) et que chaque texte existe en anglais et en français.
- **Tests sur xUnit v3 et Microsoft Testing Platform** ; intégration et E2E sur un **PostgreSQL 19 éphémère** (Testcontainers), en local comme en CI, chaque test sur sa propre base vide.

## Options écartées
- Une seule base partagée sans schémas : rien n'empêche un module de lire les tables d'un autre.
- Une base par module : plus lourd à exploiter sur un seul serveur, sans gain réel tant que tout est dans un même déploiement.
- Un service PostgreSQL dans la CI plutôt que Testcontainers : deux façons de lancer la base selon l'endroit ; Testcontainers marche pareil sur le poste et sur GitHub.
- xUnit v2 avec VSTest : plus maintenu pour .NET 10 ; le SDK refuse VSTest avec les nouveaux paquets de test.

## Conséquences
- Docker doit tourner pour lancer les tests, sur le poste comme sur le serveur de CI.
- Une migration se crée avec `dotnet ef migrations add <Nom> --project src/Modules/Linkivi.<Domaine>` (outil restauré par `dotnet tool restore`).
- Le filtre global par organisation viendra avec le module Organisations, sur `ModuleDbContext<T>`.
