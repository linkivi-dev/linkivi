# ADR 0003 — Langues

- **Statut** : acceptée
- **Date** : 2026-11-30
- **Décidé par** : Ludovic Prieur, le 2026-11-30

## Contexte
Linkivi vise des clients de tous secteurs, en Suisse et au-delà. Le POC était entièrement en français, textes écrits en dur dans les pages.

## Décision
- Code, noms techniques, base de données, contrats OpenAPI : **anglais**.
- Interface : **anglais et français** dès la V1, avec un **choix de la langue** par personne (enregistré sur son compte ; par défaut, la langue du navigateur, sinon l'anglais).
- Tous les textes visibles passent par des fichiers de ressources (`.resx`, localisation ASP.NET Core) ; aucun texte en dur dans un composant. Le player et les e-mails suivent la même règle.
- Documentation, specs, ADR et messages de commit restent en **français**.

## Options écartées
- Interface en français seul, traductions plus tard : reprendre tous les textes après coup coûte plus cher que de les mettre en ressources dès le départ.
- Langue par organisation plutôt que par personne : une même organisation peut avoir des membres de langues différentes.

## Conséquences
- Un test vérifie que chaque clé de ressource existe dans les deux langues.
- Les tests E2E tournent au moins dans une langue et vérifient le changement de langue.
- Le glossaire donne le terme de l'interface en français ; la traduction anglaise de chaque terme est à ajouter au fil des specs.
- Dates, heures et nombres suivent la langue choisie et le fuseau de l'organisation.
