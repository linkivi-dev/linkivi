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

Sur un serveur, tout passe par des variables d'environnement, jamais par le dépôt :

| Variable | Rôle |
|---|---|
| `ConnectionStrings__Linkivi` | Base PostgreSQL |
| `Email__Provider` | `Smtp` sur un serveur ; `Fake` (par défaut) garde les e-mails en mémoire et les écrit dans le journal |
| `Email__From` | Expéditeur, par exemple `Linkivi <no-reply@lok-izy.fr>` |
| `Email__Smtp__Host`, `Email__Smtp__Port`, `Email__Smtp__UserName`, `Email__Smtp__Password` | Serveur SMTP |
| `Platform__PublicUrl` | Adresse publique du site (`https://…`), utilisée dans les liens des e-mails ; obligatoire hors développement |
| `Platform__SuperAdmin__Email`, `Platform__SuperAdmin__Password` | Super-administrateur créé au démarrage s'il n'existe pas |

En local, les e-mails ne partent pas : leurs liens (vérification, mot de passe) sont dans le journal de la console. L'état de santé (base comprise) est sur `/health`.
