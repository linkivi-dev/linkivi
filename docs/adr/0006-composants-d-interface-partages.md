# ADR 0006 — Composants d'interface partagés (`Linkivi.Ui`)

- **Statut** : proposée
- **Date** : 2026-11-30
- **Décidé par** : l'utilisateur (une décision n'est « acceptée » qu'avec son accord)

## Contexte
Les pages des modules (comptes, organisation, puis écrans, médias…) ont besoin des mêmes petits morceaux d'interface : liste déroulante des langues, champ avec libellé et erreur. ADR 0004 interdit à un module de voir un autre module, et l'hôte ne peut pas être référencé par les modules.

## Décision
- Une bibliothèque Razor `src/Linkivi.Ui`, référencée par l'hôte et par chaque module qui a des pages.
- Elle ne contient que de l'interface sans règle métier : composants (`LanguageSelect`, `Field`) et `Cultures` (langues proposées, cookie de langue).
- Elle ne référence aucun projet Linkivi, pas même les contrats ; les tests d'architecture le vérifient (`ModuleBoundaryRules`).
- Les styles restent dans `src/Linkivi.Host/wwwroot/app.css`, qui suit `docs/charte.md`.

## Options écartées
- Copier les composants dans chaque module — divergence garantie, contraire à « pas de code dupliqué ».
- Les mettre dans le noyau `Linkivi.Modularity` — mélangerait la base de données et l'interface ; le noyau doit rester sans Blazor.
- Un paquet de composants externe — dépendance lourde pour quelques composants, et la charte est propre à Linkivi.

## Conséquences
- Un composant n'entre dans `Linkivi.Ui` que s'il sert à au moins deux modules ; sinon il reste dans son module.
- Un composant qui aurait besoin de savoir qui est connecté ou dans quelle organisation reçoit ces informations en paramètre, il ne les lit pas lui-même.
