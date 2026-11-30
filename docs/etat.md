# État du projet

Mis à jour à chaque brique terminée (skill `linkivi-clore-brique`). Une ligne par brique, la plus récente en haut de sa section.

## En cours
| Brique | Branche / PR | Ce qui reste |
|---|---|---|
| Squelette applicatif | `claude/project-thread-kjko7o` | Revue et fusion ; ADR 0002 et 0004 à valider. Les migrations au démarrage de l'hôte ne seront prouvées qu'avec le premier module métier (catalogue vide). |
| Specs des domaines | — | Règles et parcours à rédiger domaine par domaine (inventaire fait) |

## Feuille de route
1. **Socle du dépôt** : règles Claude, docs, CI. ✓
2. **Inventaire du POC** : une spec par domaine, statut « inventaire fait ». ✓
3. **Squelette applicatif** : solution .NET 10, modules, PostgreSQL, tests d'architecture et d'intégration, CI. ← en cours
4. **Socle applicatif** : comptes, organisations, rôles et zones, design system, déploiement staging.
5. **Tranche verticale** : appairer un écran et lui faire afficher une image, du back-office au player web, en staging.
6. Médias → listes → programmations → compositions → applications, une brique à la fois.

## Terminé
| Brique | PR | Date | Non vérifié |
|---|---|---|---|
| Inventaire du POC, ADR 0001 et 0003 | #1 | 2026-11-30 | — |
