# ADR 0025 — CI plus rapide sur les PR

- **Statut** : acceptée (2026-12-07)
- **Date** : 2026-12-07
- **Décidé par** : Ludovic Prieur (« oui car c'est insupportable ! », 2026-12-07) ; découpage proposé par Claude

## Contexte
Une PR attendait environ 10 minutes sa CI : préparation, tests Android en double, format, compilation et 3 minutes de tests d'intégration à la suite sur une machine, E2E (7 minutes) sur une autre. Même une PR de doc ou de script de déploiement passait par là. L'ADR 0001 prévoyait « une PR = build + tests + E2E ».

## Décision
- Une tâche « Changements » regarde les fichiers touchés. Seulement `docs/`, `maquettes/`, des `.md` ou des scripts shell : rien ne tourne, « Vérifier » passe.
- Sur une PR qui touche du code, en parallèle : format et tests du player d'un côté ; compilation et tests hors E2E en deux moitiés (intégration des Écrans, Flux RSS et Accueil d'un côté, le reste de l'autre).
- Les tests E2E tournent sur chaque push sur `main`, à la demande (« Run workflow ») et sur une PR qui porte l'étiquette `e2e`. Ils ne bloquent plus une PR ordinaire.
- L'Android TV se construit sur une PR seulement si `src/Linkivi.AndroidTv/` ou `.github/` change ; toujours sur `main`, pour que l'APK de main soit à jour.
- « Vérifier » reste le contrôle obligatoire : vert si chaque tâche a réussi ou n'avait pas à tourner.

## Conséquences
- Une PR ordinaire rend son verdict en 3 à 4 minutes visées, et consomme moins de minutes GitHub (plus d'E2E ni de tests Android en double).
- Un E2E cassé se voit après la fusion, sur `main`. Pour une brique qui change un parcours visible, mettre l'étiquette `e2e` sur la PR. `scripts/verifier.ps1` lance toujours tout, E2E compris, en local.
- Remplace sur ce point l'ADR 0001 (« une PR = build + tests + E2E »).
