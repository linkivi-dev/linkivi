---
name: linkivi-nouvelle-brique
description: Construire une brique de Linkivi de bout en bout — branche, spec validée, module, code, tests unitaires et d'intégration, E2E Playwright, vérification à l'écran, PR avec la définition de fini. À utiliser dès qu'on commence à coder une fonction, un écran, une API ou un module, même petit.
---

# Construire une brique

## 0. Prérequis (sinon s'arrêter et le dire)
- La spec `docs/specs/<domaine>.md` est **validée**. Sinon : skill `linkivi-inventaire-domaine`.
- Pour un écran nouveau ou refait : maquette **validée** (skill `linkivi-maquette`).
- Les décisions techniques nouvelles ont leur ADR (skill `linkivi-decision`).

## 1. Branche
`git switch -c brique/<domaine>-<sujet>` depuis `main` à jour. En parallèle d'une autre session : un worktree.

## 2. Découper
Lister les règles et parcours de la spec couverts par cette brique (pas plus). Les écrire dans le plan de tâches. Une brique tient en une PR relisible : si elle dépasse ~1 500 lignes, la couper.

## 3. Coder, tests d'abord
Pour chaque règle :
1. le test (unitaire si c'est une règle métier, intégration avec Testcontainers si ça touche la base ou une API) ;
2. le code qui le fait passer ;
3. `dotnet test --filter "Category!=E2E"`.

À respecter (voir `CLAUDE.md`) :
- module `src/Modules/Linkivi.<Domaine>` ; les autres modules ne passent que par `Linkivi.<Domaine>.Contracts` ;
- entités rattachées à l'organisation + **test d'isolation** (un membre de A ne voit jamais B) ;
- migration EF Core nommée clairement, jamais modifier une migration déjà mergée ;
- service externe = interface + faux fournisseur + données de démo ;
- contrat player modifié = OpenAPI mis à jour et version incrémentée si cassant ;
- fichiers < 300 lignes visés.

## 4. E2E
Un test Playwright par parcours de la spec (`tests/Linkivi.E2E`, `[Trait("Category","E2E")]`), sur les données de démo, avec une capture finale.

## 5. Voir
Skill `linkivi-voir-a-l-ecran` pour regarder le résultat ; pour une brique notable, demander un verdict à l'agent **`linkivi-verif`** (il n'a pas écrit le code). Corriger ce qu'il trouve.

## 6. Vérifier et clore
- `powershell -NoProfile -File scripts/verifier.ps1` vert. **Aucun échec toléré**, même « sans rapport ».
- Agent **`linkivi-relecteur`** sur le diff ; traiter ses remarques.
- Skill `linkivi-clore-brique` : docs, état, commit, PR.
