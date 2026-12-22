# Linkivi — règles pour Claude

Linkivi est un logiciel d'affichage dynamique (SaaS) : un back-office web pilote des écrans (players web, Android, Windows, Raspberry Pi) qui diffusent médias, listes, compositions et applications. Vendu en direct et via des revendeurs, à des clients **de tous secteurs**.

Ce dépôt est la **version prod**, reconstruite brique par brique. Le POC (`C:\DEV\En-cours\Linkii`, dépôt `Linkii.dev`) sert de **spécification**, jamais de code à copier.

**Le produit est développé entièrement par l'IA.** Personne ne relit le code ligne à ligne. Ce qui n'est pas prouvé par un test, une capture ou une vérification notée n'est pas fait.

## Où trouver quoi
| Besoin | Fichier |
|---|---|
| Vocabulaire (écran, zone, liste…) | `docs/glossaire.md` |
| Ce qu'une brique doit faire | `docs/specs/<domaine>.md` |
| Pourquoi c'est construit ainsi | `docs/adr/` (une décision = un fichier) |
| Où en est le projet | `docs/etat.md` |
| Installer, mettre à jour, sauvegarder le serveur | `docs/serveur.md` |
| Charte graphique | `docs/charte.md` |
| Ce qui demande un vrai appareil / vrai compte | `docs/verifications-reelles.md` |
| Maquettes validées | `maquettes/` |

## Pile (ADR 0001)
.NET 10 LTS, ASP.NET Core + Blazor, PostgreSQL + EF Core, monolithe découpé en modules (`src/Modules/Linkivi.<Domaine>`), xUnit, Testcontainers, Playwright. Players : contrat OpenAPI versionné.

## Commandes
Docker doit tourner : les tests d'intégration et E2E démarrent un PostgreSQL 19 éphémère (Testcontainers). Node 22 compile le player web (ADR 0010). ffmpeg doit être dans le PATH : il convertit les vidéos, et des tests s'en servent (ADR 0012).
- Player web : compilé par `dotnet build` du Host quand ses sources ont changé (`npm ci` la première fois, puis `npm run build`) ; il est servi à `/player`. Tests : `npm test --prefix src/Linkivi.Player`
- Compiler : `dotnet build Linkivi.slnx`
- Tests rapides : `dotnet test --solution Linkivi.slnx --filter-not-trait "Category=E2E" --ignore-exit-code 8` (Microsoft Testing Platform, xUnit v3 ; le code 8 = projet E2E sans test retenu)
- Contrat du player changé volontairement : relancer `PlayerContractTests` avec `LINKIVI_UPDATE_CONTRACT=1`, puis `npm run build` du player
- Tout vérifier (comme la CI) : `powershell -NoProfile -File scripts/verifier.ps1`
- Lancer en local : `preview_start` avec la configuration `linkivi` de `.claude/launch.json` (jamais par Bash).

## Comment on travaille
1. **Spec d'abord.** Pas de code sans spec validée par l'utilisateur dans `docs/specs/`. Une règle tirée du POC est réécrite proprement dans la spec, pas citée par numéro de §.
2. **Maquette ensuite** pour tout nouvel écran (skill `linkivi-maquette`). Code seulement après « oui ».
3. **Une brique = une branche = une PR** (skill `linkivi-nouvelle-brique`). Jamais de commit direct sur `main`.
4. **Avant de dire « fait »**, la définition de fini ci-dessous est remplie. Sinon on dit précisément ce qui manque.
5. **Une décision d'architecture** (bibliothèque, schéma, contrat) = un ADR dans `docs/adr/` (skill `linkivi-decision`).

## Définition de fini
- [ ] La spec du domaine est à jour (règles, cas limites, ce qui est hors périmètre).
- [ ] Tests unitaires pour les règles métier, tests d'intégration (vraie base Postgres) pour les accès aux données et les API.
- [ ] Un test E2E Playwright pour chaque parcours utilisateur de la brique.
- [ ] `scripts/verifier.ps1` vert en local, CI verte sur la PR. **Zéro test en échec toléré** : pas de liste d'échecs connus. La CI d'une PR ne lance pas les E2E (ADR 0025) : étiquette `e2e` sur la PR quand un parcours visible change.
- [ ] Capture d'écran de l'état final (si visible), vérifiée avec le skill `linkivi-voir-a-l-ecran` ou l'agent `linkivi-verif`.
- [ ] Ce qui demande un vrai compte ou un vrai appareil est ajouté à `docs/verifications-reelles.md`, jamais passé sous silence.
- [ ] `docs/etat.md` mis à jour.

## Règles de code
- **Petits fichiers** : viser moins de 300 lignes, 500 maximum. Un fichier qui grossit se découpe.
- **Un module ne lit jamais les tables ni les classes internes d'un autre** : il passe par son interface publique (`Linkivi.<Domaine>.Contracts`).
- **Multi-client** : toute entité appartient à une organisation ; le filtre par organisation est global (EF Core) et testé. Un test d'isolation par module.
- **Aucun secret dans le dépôt** : user-secrets en local, variables d'environnement sur le serveur.
- **Intégrations externes** (Microsoft, Google, Home Assistant, Stripe, météo…) : toujours derrière une interface, avec un **faux fournisseur** utilisé par les tests et les données de démo.
- Pas de code mort, pas de fonction « pour plus tard ». Pas de commentaire qui raconte l'historique : l'historique est dans git.
- Code et noms techniques en anglais. Interface en anglais et en français, au choix de la personne : tout texte visible passe par les fichiers de ressources, jamais en dur (ADR 0003). Docs, specs et commits en français.

## Produit : règles constantes de l'utilisateur
- **Vocabulaire générique**, jamais sectoriel (pas de restaurant, école…). Exemples neutres : « Horizon SA », « Accueil », « Siège ».
- **Mode Simple / Expert** : le Simple montre toutes les applications, seuls les réglages avancés sont réservés à l'Expert.
- « Fenêtre » ou « form modale » = **modale centrée**.
- Fenêtres de réglages : réglages à gauche, aperçu à droite, retour à la page précédente.
- Casse de phrase partout ; charte Corporate (`docs/charte.md`).
- Textes courts et concrets, sans jargon technique pour le client final.
- **Applications** : le widget ou l'élément de composition d'une application n'est visible et activable que si l'application est installée ; sinon il est masqué (`applications.md`, règle 17 bis).

## Commits et PR
- Message en français, à l'impératif ou descriptif, première ligne < 72 caractères, corps qui dit **ce qui change pour l'utilisateur** et ce qui n'est pas vérifié.
- La PR reprend la définition de fini (modèle `.github/pull_request_template.md`).
