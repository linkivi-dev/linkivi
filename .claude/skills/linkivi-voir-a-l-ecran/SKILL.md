---
name: linkivi-voir-a-l-ecran
description: Lancer Linkivi en local avec les données de démo, se connecter et regarder une page dans le navigateur intégré (capture, console, réseau, Simple et Expert, largeur mobile, sombre pour l'app mobile, player). À utiliser après toute modification visible avant de dire « fait », ou quand l'utilisateur demande de voir, vérifier ou montrer un écran.
---

# Voir à l'écran

## Lancer
- Toujours par `preview_start { name: "linkivi" }` (configuration de `.claude/launch.json`), jamais par Bash.
- Si la configuration n'existe pas encore, l'ajouter : `dotnet run --project src/Linkivi.Host --launch-profile demo`, port **5300**, environnement `Demo` (base de démo recréée et remplie au démarrage, faux fournisseurs activés, e-mails écrits dans un dossier au lieu d'être envoyés).
- Port pris par une autre session : ne pas la couper ; ajouter une configuration `linkivi-<n>` sur 5301, 5302… et le dire.

## Se connecter
Comptes de démo (définis dans les données de démo, jamais de vrai compte) :
- propriétaire d'organisation, membre en lecture seule, revendeur, administrateur de la plateforme. Les identifiants sont dans `src/Linkivi.Host/Demo/README.md`.

## Regarder
1. Aller sur la page, faire le parcours au clic (`find` / `read_page`, puis `computer` ou `form_input`). `javascript_tool` sert seulement à inspecter.
2. Après chaque action enregistrée, **recharger** : ce qui disparaît n'était pas enregistré.
3. `read_console_messages` (erreurs), `read_network_requests` (4xx/5xx), `preview_logs` niveau `error`.
4. Capture. Puis selon la page : mode Simple et Expert, `resize_window` preset `mobile` (pas de défilement horizontal), `colorScheme: "dark"` pour `/m/*`. Remettre `desktop` à la fin.
5. Player : ouvrir le simulateur d'écran depuis la carte de l'écran et regarder le rendu réel.

## Rendre compte
Captures, erreurs relevées, et ce qui n'a pas pu être vu (vrai compte, vrai appareil) ajouté à `docs/verifications-reelles.md`.
