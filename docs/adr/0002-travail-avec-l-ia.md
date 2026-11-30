# ADR 0002 — Organisation du travail avec l'IA

- **Statut** : acceptée
- **Date** : 2026-11-30
- **Décidé par** : Ludovic Prieur, le 2026-11-30

## Contexte
Linkivi est développé entièrement par Claude. Dans le POC, beaucoup de fonctions ont été codées sans jamais être vues à l'écran ni testées en réel, l'état du projet vivait dans la mémoire de Claude et un journal de 5 800 lignes faisait office de documentation.

## Décision
- **Le dépôt est la seule mémoire du projet** : specs, ADR, état, vérifications réelles. La mémoire de Claude ne garde que les préférences de l'utilisateur.
- **Spec → maquette → code**, chacun validé avant le suivant.
- **Une brique = une branche = une PR**, avec la définition de fini de `CLAUDE.md`. `main` est protégée : CI verte obligatoire.
- **La preuve vient des outils**, pas du code : tests, E2E, captures. L'agent `linkivi-verif` (qui n'a pas écrit le code) vérifie chaque brique visible ; l'agent `linkivi-relecteur` relit chaque PR.
- **Des faux fournisseurs** pour chaque service externe ; les vérifications avec de vrais comptes ou appareils sont listées dans `docs/verifications-reelles.md` et cochées par l'utilisateur.
- **Les hooks** empêchent d'écrire dans les fichiers sensibles et lancent la vérification rapide quand Claude rend la main avec du code modifié.
- Sessions en parallèle seulement sur des modules différents, chacune dans son worktree.

## Conséquences
- Une brique prend plus de temps à « finir », mais ce qui est fini est vrai.
- Les skills et agents sont du code du projet : on les corrige quand ils se trompent.
