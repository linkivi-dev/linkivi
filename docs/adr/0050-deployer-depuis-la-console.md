# ADR 0050 — Déployer depuis la console, sans droits pour Linkivi

- **Statut** : acceptée (2026-12-23)
- **Date** : 2026-12-23
- **Décidé par** : Ludovic Prieur, avec les 10 décisions de la maquette `console-etat-serveur-simple.html`

## Contexte
Chaque mise à jour demande une connexion SSH et deux ou trois commandes. L'utilisateur veut trois boutons dans Console › État du serveur : déployer le serveur, déployer les players, redémarrer Linkivi (`administration.md`, règles 36 à 38). Linkivi reçoit les visites d'internet et tourne sous un compte sans droits (ADR 0047) : une faille dans l'application ne doit pas donner le serveur.

## Décision
- **Une prise locale** (`/run/linkivi-commande.sock`, systemd), ouverte au seul compte `linkivi`. À chaque demande, systemd lance `scripts/linkivi-commande.sh` sous `root`, qui lit trois lignes : mot de passe, action, précision.
- **Le script n'accepte que trois mots** (`serveur`, `players`, `redemarrer`) et, pour le serveur, un commit de 40 caractères. Il refuse un commit hors de `main` ou plus ancien que celui en place. Rien de ce qui est reçu n'est exécuté.
- **Le mot de passe est vérifié par le VPS**, qui n'en garde que l'empreinte (SHA-512 salée, lisible par `root` seul). 5 erreurs bloquent 15 minutes. Une session de la console volée ne suffit donc pas pour déployer.
- **Le travail tourne dans sa propre tâche systemd** : il survit au redémarrage de Linkivi. Il écrit son avancement et son journal dans `/var/lib/linkivi-commande`, que Linkivi lit seulement.
- **Les mêmes scripts qu'à la main** (`deployer.sh`, `deployer-players.sh`) font le déploiement. `deployer.sh` remet la version précédente si la nouvelle ne répond pas et n'a appliqué aucune migration (il compte les lignes des tables `__ef_migrations_history` avant et après).
- **La liste des PR et le numéro des players** viennent de l'API publique de GitHub, sans compte, derrière `IReleaseSource` ; la prise est derrière `IServerCommands`. Les deux ont un faux pour les tests et la démo.

## Options écartées
- `sudo` limité à trois commandes pour le compte `linkivi` : une faille de Linkivi suffirait à les lancer, sans mot de passe.
- Un fichier de demande surveillé par systemd : le mot de passe passerait par le disque, et la réponse ne serait pas immédiate.
- Vérifier le mot de passe dans Linkivi : une faille de Linkivi le contournerait.
- Déployer depuis la CI de GitHub : il faudrait ouvrir SSH à GitHub et lui confier une clé du serveur.

## Conséquences
- `installer-commande.sh` est à lancer une fois sur le VPS ; `deployer.sh` tient ensuite le script à jour.
- Le mot de passe traverse Linkivi : une application déjà compromise pourrait le lire au passage. Elle ne pourrait toujours lancer que ces trois actions, avec du code de `main`.
- Qui peut fusionner dans `main` décide de ce qui tourne sur le serveur, comme avant.
- L'API sans compte permet 60 lectures par heure ; si le dépôt redevient privé, la liste ne se lit plus et le bouton du serveur s'éteint.
- Le retour automatique ne couvre pas une version qui démarre mais marche mal.
