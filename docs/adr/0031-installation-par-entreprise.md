# ADR 0031 — Installer une application pour une entreprise

- **Statut** : acceptée (2026-12-11)
- **Date** : 2026-12-11
- **Décidé par** : Ludovic Prieur (règle du 2026-12-08 : toute application non standard s'installe et se désinstalle dans le Store ; maquette `applications-meteo.html` validée le 2026-12-11) ; schéma proposé par Claude

## Contexte
Jusqu'ici, « installée » voulait dire : une des six applications standard, moins celles que l'entreprise a désactivées (`disabled_applications`). Météo est la première application qui n'est installée pour personne au départ et que chaque entreprise installe dans le Store (`applications.md`, règles 17 ter et 61 à 63), sauf en Free (refus en Free retiré le 2026-12-12, ADR 0033).

## Décision
- Une table **`playlists.installed_applications`** (organisation, application, date) : une ligne = l'application est installée pour cette entreprise. Clé (organisation, application), filtre global par organisation comme toute table.
- Une application « à installer » (`ApplicationSettings.ToInstall`, aujourd'hui `weather`) est **installée** si elle a sa ligne, et **activée** si elle est installée et pas désactivée. Les six standard ne changent pas.
- **Installer** ajoute la ligne (refusé en Free, `IPlanLimits` ; refus en Free retiré le 2026-12-12, ADR 0033) ; **Désinstaller** l'enlève avec sa désactivation éventuelle. Les réglages de ses widgets sur les écrans restent (règle 63).
- Les autres modules le savent par `IInstalledApplications.IsOnAsync` (`Linkivi.Playlists.Contracts`) : les Écrans ne proposent le widget Météo que si l'application est activée, et un écran qui l'avait passe « À publier » quand elle ne l'est plus.

## Options écartées
- Une colonne par application dans `organizations` : une migration à chaque nouvelle application.
- Mettre l'installation dans le module Organisations : les applications et leur Store appartiennent aux Listes.

## Conséquences
- Une migration (`InstallFromStore`) ; aucune donnée existante ne change.
- Une prochaine application à installer n'a qu'à rejoindre `ToInstall` et le Store.
