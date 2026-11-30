# Linkivi

Logiciel d'affichage dynamique : un back-office web pilote des écrans (players web, Android, Windows, Raspberry Pi).

Version prod, reconstruite brique par brique et développée par l'IA. Point d'entrée : [`CLAUDE.md`](CLAUDE.md).

- État du projet : [`docs/etat.md`](docs/etat.md)
- Spécifications : [`docs/specs/`](docs/specs/README.md)
- Décisions : [`docs/adr/`](docs/adr)
- Glossaire : [`docs/glossaire.md`](docs/glossaire.md)

## Lancer en local

Prérequis : SDK .NET 10, Docker (pour les tests), un PostgreSQL accessible.

```bash
dotnet tool restore
dotnet user-secrets set ConnectionStrings:Linkivi "Host=localhost;Database=linkivi;Username=linkivi;Password=…" --project src/Linkivi.Host
dotnet run --project src/Linkivi.Host            # http://localhost:5100
dotnet test --solution Linkivi.slnx --filter-not-trait "Category=E2E" --ignore-exit-code 8
```

Sur un serveur, la chaîne de connexion passe par la variable d'environnement `ConnectionStrings__Linkivi`. L'état de santé (base comprise) est sur `/health`.
