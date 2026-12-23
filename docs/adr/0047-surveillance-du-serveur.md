# ADR 0047 — Linkivi surveille son serveur sans droits d'administration

- **Statut** : acceptée (2026-12-23)
- **Date** : 2026-12-23
- **Décidé par** : Ludovic Prieur, avec les 11 décisions de la maquette `console-etat-serveur.html`

## Contexte
Rien ne prévient aujourd'hui d'un disque plein, d'une sauvegarde manquée ou d'une conversion bloquée. La page « État du serveur » (`administration.md`, règles 28 à 33) doit le montrer et l'alerter. Linkivi tourne sous un compte sans droits, qui ne lit pas les sauvegardes : elles contiennent des mots de passe.

## Décision
- **Un module `Linkivi.Monitoring`**, avec son schéma `monitoring` : réglages des alertes, problèmes en cours et passés (90 jours), une mesure du disque par jour (30 jours). Ces lignes décrivent la plateforme : aucune n'appartient à une organisation.
- **Lecture seule** : fichiers de `/proc`, `systemctl show`, `apt-get --simulate`, certificats lus en ouvrant une connexion TLS vers Caddy. Tout est permis à un compte ordinaire. La page donne les commandes à copier, elle ne les lance pas.
- **La sauvegarde rend compte elle-même** : son script écrit deux petits fichiers (date, taille, nombre, réussite) dans `/var/lib/linkivi-sauvegarde`, lisible par tous et sans donnée. `/var/backups/linkivi` reste fermé à Linkivi.
- **Une vérification par minute** dans le processus de Linkivi ; la dernière est gardée en mémoire pour la page, le menu et `/health/server`.
- **Le serveur est derrière une interface** (`IServerProbe`), avec un faux pour les tests, le développement et la démo (`Monitoring:Source`).
- **Les conversions** passent par `IVideoConversions` (`Linkivi.Media.Contracts`), sans jamais donner le nom d'une vidéo.
- **La panne totale** est confiée à un service extérieur qui appelle `/health` et `/health/server`.

## Options écartées
- Un outil complet (Prometheus et Grafana, Netdata) : un deuxième logiciel à installer, sécuriser et mettre à jour, qui ne connaît ni les conversions ni les sauvegardes.
- Un bouton « Redémarrer » : il donnerait à Linkivi des droits d'administration sur le serveur.
- Ouvrir le dossier des sauvegardes à Linkivi : une faille dans l'application donnerait accès à toutes les données et aux clés.

## Conséquences
- Deux migrations : `AddMonitoring` et `AddVideoFailures`.
- Le script de sauvegarde du VPS est à installer, ou à remplacer, une fois ; il est désormais dans le dépôt.
- Les alertes partent par les e-mails de Linkivi : s'ils sont en panne, seul le service extérieur prévient.
- Avec plusieurs serveurs, chacun surveillerait sa machine, et les alertes seraient à dédoublonner.
