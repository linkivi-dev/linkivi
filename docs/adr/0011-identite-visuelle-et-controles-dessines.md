# ADR 0011 — Identité visuelle « Corporate 2 » : jetons, thème, contrôles dessinés

- **Statut** : proposée (à accepter avec la PR de la refonte)
- **Date** : 2026-12-01
- **Demandé par** : Ludovic Prieur, le 2026-12-01 (« Applique cette refonte sur toutes les pages de l’application », après la maquette `maquettes/identite-visuelle.html`)

## Contexte
L'utilisateur veut une interface harmonieuse, épurée, aérée, en clair et en sombre sur ordinateur, où **tous les composants web** portent l'identité Linkivi : pas de flèches de champ numérique, de liste déroulante ou de case du navigateur, qui changent d'un système à l'autre. Les pages sont rendues côté serveur (Blazor statique, formulaires classiques) et doivent continuer à marcher sans script.

## Décision
- **Jetons de couleur** en variables CSS (`app.css`), redéfinis pour le sombre sous `:root[data-theme="dark"]` et, pour « Comme mon appareil », sous `prefers-color-scheme: dark`. Aucune couleur fixe dans les feuilles des pages.
- **Thème sur le compte** : colonne `theme` (`system` par défaut) dans `accounts.AspNetUsers`, `IAccountPreferences.SetThemeAsync`, point d'entrée `POST /theme` qui écrit aussi un cookie `linkivi-theme` pour les pages d'avant connexion. L'hôte pose `data-theme` sur `<html>` au rendu : pas de clignotement.
- **Contrôles dessinés par amélioration progressive** (`app.js`, sans bibliothèque) : le contrôle du navigateur reste dans la page, caché, et garde le nom et la valeur envoyés ; le script ajoute le contrôle Linkivi (liste en `role="combobox"` + `listbox`, boutons − + du `Stepper`) et les tient synchronisés. Sans script, le formulaire marche encore.
- **Composants partagés** dans `Linkivi.Ui` (ADR 0006) : `Icon`, `Stepper`, `ThemeChoices`, `Themes`, `DurationText`, `Initials`.
- **Polices servies par Linkivi** (`wwwroot/fonts`, IBM Plex Sans 400/500 et JetBrains Mono 500, sous-ensemble latin, licence SIL OFL) : pas d'appel à un service extérieur.
- **Icônes** : un sprite SVG (`wwwroot/icons.svg`), traits de 1,75 px.

## Options écartées
- Une bibliothèque de composants (MudBlazor, Fluent UI…) — demande le mode interactif de Blazor, impose son propre style, lourde pour une charte propre à Linkivi.
- Remplacer les `<select>` par des composants serveur sans contrôle natif — casse les formulaires sans script et oblige à réécrire chaque page.
- Thème seulement dans un cookie — le choix ne suivrait pas la personne sur un autre navigateur, contrairement à la langue.
- Google Fonts — dépendance réseau extérieure et envoi de l'adresse IP des visiteurs à un tiers.

## Conséquences
- Les tests E2E choisissent dans une liste comme une personne : ouvrir la liste (`combobox`), cliquer le choix (`option`) — aide `AccountJourneys.ChooseAsync`.
- Toute nouvelle page n'utilise que les jetons et les composants de la charte (`docs/charte.md`).
- Le contenu des fenêtres (`.modal`) n'est plus rogné, pour que les listes ouvertes puissent en dépasser.
