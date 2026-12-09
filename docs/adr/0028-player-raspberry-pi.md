# ADR 0028 — Player Raspberry Pi

- **Statut** : acceptée
- **Date** : 2026-12-09
- **Décidé par** : Ludovic Prieur (« ok pour toutes tes recommandations tu peux coder », maquette `players-raspberry-pi.html`, 14 décisions)

## Contexte
Après Android TV (ADR 0023), le Raspberry Pi est le deuxième matériel visé : peu cher, sans licence, posé derrière un téléviseur. Le player web est le seul player (`players.md`, règles 1 et 2) ; il faut l'ouvrir en plein écran sur le Pi, le faire démarrer seul, le relancer, garder le réseau et mettre le Pi à jour sans personne. Le POC avait un programme .NET de 74 Mo autour de Chromium, installé à la main par une archive ; ses pannes réelles (Wi-Fi qui ne revient pas) sont la leçon à garder.

## Décision
- **Projet** : `src/Linkivi.RaspberryPi`, scripts bash et unités systemd, rien de compilé. Un paquet Debian `linkivi-player_<version>_all.deb` (« tous processeurs ») construit par `build.sh`.
- **Affichage** : Chromium en kiosque, dans `cage` (compositeur Wayland à une seule fenêtre), lancé sur la console 1 par le service `linkivi-kiosk` avec l'utilisateur qui a installé. Le Pi démarre en mode texte, avec ou sans bureau installé : un seul chemin, un seul comportement, pas de barre ni de curseur à masquer. Le bureau éventuel n'est pas supprimé (`linkivi-player desktop` le rend). Écart assumé à la maquette, qui lançait Linkivi dans la session du bureau : même résultat à l'écran, deux fois moins de cas.
- **Type du player** : par l'adresse, `/player?shell=raspberry&version=<version>`. Pas de pont natif : le contrat `player-v1` connaît déjà le type `raspberry` dans `PairingDevice` ; le signe de vie porte le type et la version.
- **Hors ligne** : le cache de Chromium (profil propre à Linkivi) ; le player demande le stockage persistant (`navigator.storage.persist()`). Le pont de l'app Android (`window.LinkiviNative`, par le port de débogage de Chromium) ne viendra que si un vrai Pi perd ses vidéos.
- **Réglage du Pi** (par `linkivi-player setup`, relancé à chaque installation du paquet, sans effet s'il est déjà fait) : cible `multi-user`, `getty@tty1` remplacé par `linkivi-kiosk`, HDMI 1920 × 1080 à 60 Hz et démarrage silencieux dans `cmdline.txt` (original gardé en `.avant-linkivi`), pas de chien de garde (retiré le 2026-12-09 : redémarrages en boucle sur le Pi de l'utilisateur), journal gardé sur la carte (30 Mo), service `linkivi-network` qui relance le Wi-Fi.
- **Installation** : `curl -fsSL <serveur>/raspberrypi/install | sudo bash`. Le script est dans le dépôt (`src/Linkivi.RaspberryPi/install.sh`), embarqué dans le serveur, servi avec l'adresse du serveur qui répond. Il écrit `/etc/linkivi/player.conf` (serveur, utilisateur) puis installe le paquet par `apt-get`.
- **Serveur** : réglage `RaspberryPi:Folder` (dossier où l'on dépose les paquets) ; le plus récent par numéro est servi à `/raspberrypi`, son numéro à `/raspberrypi/version`, le script à `/raspberrypi/install`, sans connexion.
- **CI** : une tâche « Raspberry Pi » vérifie les scripts (`shellcheck`), construit le paquet (version `1.0.<numéro de la construction>`) et l'installe dans un conteneur Debian 13 vierge par le vrai script d'installation, puis vérifie fichiers, réglages et services. Paquet gardé 30 jours comme l'APK.

## Options écartées
- Programme .NET autonome (POC) — 74 Mo à embarquer et à compiler pour ARM, pour lancer Chromium et relire quelques fichiers.
- Chromium dans la session du bureau (labwc, autostart) — deux façons de démarrer, barre et curseur à masquer, Wi-Fi lié au bureau ; rien de mieux à l'écran.
- Pont natif dès le départ — un programme de plus, sans preuve que le cache de Chromium ne suffit pas sur Linux.
- Dépôt apt à nous — clé de signature, index à publier ; un paquet servi par Linkivi suffit.
- Image prête à flasher — plus tard, pour les clients.

## Conséquences
- Rien ne peut être essayé dans le cloud sur un vrai Pi : installation, démarrage, Wi-Fi et vidéos sont à vérifier chez l'utilisateur (`verifications-reelles.md`).
- Le serveur de production doit recevoir le paquet à la main, comme l'APK (`RaspberryPi__Folder`, ajouté par `deployer.sh`).
- Le script d'installation suit le serveur : un déploiement le met à jour pour les installations suivantes.
- **Mises à jour** (décisions 7 et 8) : un minuteur systemd (`linkivi-update.timer`, 3 h + jusqu'à 1 h au hasard) compare la version du serveur à la sienne (`dpkg --compare-versions`) et installe le paquet plus récent avec `apt-get` ; `unattended-upgrades`, limité aux correctifs de sécurité de Debian, sans redémarrage automatique. Pas de dépôt apt : le serveur Linkivi reste la seule source du paquet.
