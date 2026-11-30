---
name: linkivi-verifier
description: Lancer la vérification complète de Linkivi comme la CI — format, compilation sans avertissement, tests unitaires, d'intégration et E2E — et rendre un résultat net. À utiliser après une modification de code, avant un commit ou une PR, ou quand l'utilisateur demande de lancer les tests ou s'il y a des régressions.
---

# Vérifier

## Commandes
- Rapide (pendant le travail) : `powershell -NoProfile -File scripts/verifier.ps1 -Rapide` — format, compilation, tests hors E2E.
- Complète (avant PR) : `powershell -NoProfile -File scripts/verifier.ps1` — tout, E2E compris. Docker doit tourner (Testcontainers).
- Lancer en arrière-plan si ça dépasse 2 minutes.

## Règle
**Zéro échec toléré.** Il n'y a pas de liste d'échecs connus. Un test rouge, même qui semble sans rapport, se répare ou se signale comme bloquant ; on ne le désactive jamais (`Skip`) sans l'accord explicite de l'utilisateur et une ligne dans `docs/etat.md`.

Test instable (passe puis échoue sans changement) : c'est un bug à corriger (attente explicite, données isolées), pas un test à relancer jusqu'au vert.

## Rendre compte
- Vert : nombre de tests par catégorie, durée.
- Rouge : pour chaque échec, le nom du test, le message exact et la piste `fichier:ligne`.
