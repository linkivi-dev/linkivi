# Linkivi

Logiciel d'affichage dynamique : un back-office web pilote des écrans (players web, Android, Windows, Raspberry Pi).

Version prod, reconstruite brique par brique et développée par l'IA. Point d'entrée : [`CLAUDE.md`](CLAUDE.md).

- État du projet : [`docs/etat.md`](docs/etat.md)
- Spécifications : [`docs/specs/`](docs/specs/README.md)
- Décisions : [`docs/adr/`](docs/adr)
- Glossaire : [`docs/glossaire.md`](docs/glossaire.md)
- Serveur de production : [`docs/serveur.md`](docs/serveur.md)

## Lancer en local

Prérequis : SDK .NET 10, Node 22 (player web), ffmpeg (vidéos), Docker (pour les tests), un PostgreSQL accessible.

```bash
dotnet tool restore
dotnet user-secrets set ConnectionStrings:Linkivi "Host=localhost;Database=linkivi;Username=linkivi;Password=…" --project src/Linkivi.Host
dotnet run --project src/Linkivi.Host            # http://localhost:5100
dotnet test --solution Linkivi.slnx --filter-not-trait "Category=E2E" --ignore-exit-code 8
```

En local, les e-mails ne partent pas (`Email__Provider` vaut `Fake` en développement) : leurs liens (vérification, mot de passe) sont dans le journal de la console. L'état de santé (base comprise) est sur `/health`.

## Sur un serveur

Installer, mettre à jour, sauvegarder, restaurer, et la liste des réglages : [`docs/serveur.md`](docs/serveur.md). Les réglages passent par des variables d'environnement, jamais par le dépôt. Le serveur d'envoi des e-mails se règle dans la console (Console › E-mails), sans redémarrage.
