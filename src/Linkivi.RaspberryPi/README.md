# Player Raspberry Pi

Paquet `linkivi-player` (ADR 0028, `docs/specs/players.md` règles 31 à 40) : Chromium en plein écran sur le player web, dans `cage`.
Rien n'est compilé : scripts bash, un programme Python (`usr/lib/linkivi/bridge`, les actions à distance, ADR 0051) et unités systemd.

- `install.sh` : la commande d'installation, servie par Linkivi à `/raspberrypi/install` avec sa propre adresse.
- `package/` : le contenu du paquet (`usr/lib/linkivi/kiosk`, `network`, `setup`, `usr/bin/linkivi-player`, services, page « Pas de connexion »).
- `./build.sh 1.0.42` : construit `dist/linkivi-player_1.0.42_all.deb`.
- `test/install-test.sh` : installe le paquet dans un Debian 13 vierge et vérifie les réglages (tâche « Raspberry Pi » de la CI).

Le paquet construit par la CI (artefact « linkivi-raspberry-pi ») se dépose sur le serveur dans le dossier du réglage `RaspberryPi:Folder`.
