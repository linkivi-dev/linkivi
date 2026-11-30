# État du projet

Mis à jour à chaque brique terminée (skill `linkivi-clore-brique`). Une ligne par brique, la plus récente en haut de sa section.

## En cours
| Brique | Branche / PR | Ce qui reste |
|---|---|---|
| Comptes et organisation | `claude/project-thread-kjko7o` | Code et tests faits ; relecture et CI. Ensuite la brique « Membres et zones » (maquettes à faire) |
| Specs des domaines | — | Règles et parcours à rédiger domaine par domaine (inventaire fait) |

## Feuille de route
1. **Socle du dépôt** : règles Claude, docs, CI. ✓
2. **Inventaire du POC** : une spec par domaine, statut « inventaire fait ». ✓
3. **Squelette applicatif** : solution .NET 10, modules, PostgreSQL, tests d'architecture et d'intégration, CI. ✓
4. **Socle applicatif** : comptes, organisations, rôles et zones, design system, déploiement staging. ← suivant
5. **Tranche verticale** : appairer un écran et lui faire afficher une image, du back-office au player web, en staging.
6. Médias → listes → programmations → compositions → applications, une brique à la fois.

## Terminé
| Brique | PR | Date | Non vérifié |
|---|---|---|---|
| Squelette applicatif, ADR 0002 et 0004 | #2 | 2026-11-30 | `verifier.ps1` sous Windows PowerShell 5.1 ; migrations au démarrage avec un vrai module (catalogue encore vide) |
| Inventaire du POC, ADR 0001 et 0003 | #1 | 2026-11-30 | — |
