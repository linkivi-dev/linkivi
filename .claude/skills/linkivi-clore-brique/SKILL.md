---
name: linkivi-clore-brique
description: Terminer proprement une brique de Linkivi — vérifier la définition de fini, mettre à jour spec, état et vérifications réelles, commit au format du projet, push de la branche et PR. À utiliser quand une brique est codée et que l'utilisateur dit « commit », « pousse », « PR », « c'est bon », ou à la fin d'un travail notable avant de rendre la main.
---

# Clore une brique

## 1. Définition de fini
Reprendre la liste de `CLAUDE.md` point par point. Pour chaque point non rempli : le faire, ou le dire clairement à l'utilisateur. Ne jamais cocher ce qui n'a pas été fait.

## 2. Docs
- `docs/specs/<domaine>.md` : règles et parcours conformes à ce qui est codé ; statut « construite » si tout le domaine l'est.
- `docs/etat.md` : la brique passe dans « Terminé » avec la PR, la date et **ce qui n'est pas vérifié**.
- `docs/verifications-reelles.md` : une ligne par vérification qui demande un vrai compte ou un vrai appareil.
- Nouvelle décision technique : ADR (skill `linkivi-decision`).

## 3. Commit
Sur la branche de la brique, jamais sur `main`. Message :
```
<Domaine> : <ce qui change pour l'utilisateur>

<2 à 5 lignes : ce qui est fait, ce qui ne l'est pas, ce qui n'est pas vérifié en réel>

Co-Authored-By: …   (ligne d'attribution donnée par l'environnement)
```

## 4. PR
`git push -u origin <branche>` puis PR vers `main` avec le modèle `.github/pull_request_template.md` rempli (cases cochées seulement si vraies, captures jointes). Ne pas merger soi-même : l'utilisateur merge, ou active l'auto-merge.
