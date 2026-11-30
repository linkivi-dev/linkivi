---
name: linkivi-decision
description: Proposer et noter une décision d'architecture de Linkivi dans un ADR (docs/adr/NNNN-sujet.md) — nouvelle bibliothèque, schéma de données partagé, contrat player, hébergement, sécurité. À utiliser avant d'ajouter une dépendance, de changer un contrat entre modules ou avec les players, ou quand l'utilisateur tranche un choix technique.
---

# Noter une décision

1. Vérifier qu'aucun ADR existant ne couvre déjà le sujet (`ls docs/adr`). S'il y en a un, on le remplace par un nouveau (statut de l'ancien : « remplacée par NNNN »), on ne le réécrit pas.
2. Copier `docs/adr/0000-modele.md` vers `docs/adr/<numéro suivant sur 4 chiffres>-<sujet>.md`.
3. Contexte, décision, options écartées (au moins une, avec la raison), conséquences. Court : une page maximum.
4. Statut « proposée ». Présenter à l'utilisateur la décision et les options en quelques lignes.
5. Statut « acceptée » **seulement** après son accord ; mettre à jour `CLAUDE.md` si la décision change une règle de code ou une commande.
