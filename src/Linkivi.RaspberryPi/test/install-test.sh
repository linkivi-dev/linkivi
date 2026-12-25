#!/bin/bash
# Installe le paquet dans un Debian 13 vierge par le vrai script d'installation, puis vérifie ce qu'il a réglé (ADR 0028).
# À lancer en root dans un conteneur : docker run --rm -v "$PWD:/src" debian:trixie bash /src/test/install-test.sh /src/dist/<paquet>.deb
set -euo pipefail
deb=$1
here=$(cd "$(dirname "$0")/.." && pwd)
failures=0
check() {
  local what=$1
  shift
  if "$@"; then echo "ok   $what"; else echo "ÉCHEC $what"; failures=$((failures + 1)); fi
}

apt-get update -qq && apt-get install -y -qq curl sudo >/dev/null
useradd -m -u 1000 -s /bin/bash pi
mkdir -p /boot/firmware
echo "console=serial0,115200 console=tty1 root=PARTUUID=1234-02 rootfstype=ext4 fsck.repair=yes rootwait quiet splash" >/boot/firmware/cmdline.txt
echo "dtparam=audio=on" >/boot/firmware/config.txt
mkdir -p /home/pi/.local/share/linkivi-app /home/pi/.local/share/linkivi/chromium /home/pi/.config/autostart /home/pi/.config/labwc
touch /home/pi/.local/share/linkivi-app/linkivi-pi /home/pi/.config/autostart/linkivi.desktop
echo "/home/pi/.local/share/linkivi-app/start.sh &" >/home/pi/.config/labwc/autostart
echo "lwrespawn wf-panel-pi &" >/home/pi/.config/labwc/autostart.avant-linkivi
mkdir -p /etc/sudoers.d
echo "pi ALL=(root) NOPASSWD: /usr/bin/systemctl reboot" >/etc/sudoers.d/linkivi

refused=$(runuser -u pi -- env LINKIVI_ANY_HARDWARE=1 bash "$here/install.sh" 2>&1 || true)
check "sans sudo : refusé avec la commande à taper" grep -q "Lancez cette commande avec sudo" <<<"$refused"

output=$(SUDO_USER=pi LINKIVI_ANY_HARDWARE=1 LINKIVI_NO_REBOOT=1 LINKIVI_SERVER=https://app.exemple.test LINKIVI_DEB="$deb" bash "$here/install.sh" 2>&1) || { echo "$output"; cat /tmp/linkivi-install.log; exit 1; }
echo "$output"
version=$(dpkg-deb -f "$deb" Version)

check "version annoncée" grep -q "Linkivi pour Raspberry Pi · version $version" <<<"$output"
check "POC retiré" test ! -e /home/pi/.local/share/linkivi-app -a ! -e /home/pi/.local/share/linkivi -a ! -e /home/pi/.config/autostart/linkivi.desktop -a ! -e /etc/sudoers.d/linkivi
check "POC : démarrage du bureau rendu" grep -q "wf-panel-pi" /home/pi/.config/labwc/autostart
check "pointeur invisible fourni" test "$(head -c 4 /usr/share/linkivi/cursors/default/cursors/left_ptr)" = Xcur -a -L /usr/share/linkivi/cursors/default/cursors/default
check "pointeur invisible utilisé" grep -q "XCURSOR_PATH=/usr/share/linkivi/cursors" /usr/lib/systemd/system/linkivi-kiosk.service
check "réglages écrits" diff <(printf 'SERVER=https://app.exemple.test\nUSER=pi\nMODE=kiosk\n') /etc/linkivi/player.conf
check "paquet installé" test "$(linkivi-player version)" = "$version"
check "Chromium installé" bash -c 'command -v chromium || command -v chromium-browser'
check "cage installé" test -x /usr/bin/cage
check "écran éteint et aperçu : outils installés" bash -c 'command -v cec-ctl && command -v wlr-randr && command -v python3' >/dev/null
check "écran éteint : droit de parler au téléviseur" grep -q "^SupplementaryGroups=.*video" /usr/lib/systemd/system/linkivi-kiosk.service
check "actions à distance : le programme qui lance Chromium" python3 "$here/test/bridge_test.py"
check "HDMI en 1080p, écran jamais en veille" grep -q "video=HDMI-A-1:1920x1080@60 video=HDMI-A-2:1920x1080@60 consoleblank=0" /boot/firmware/cmdline.txt
check "cmdline.txt garde la racine" grep -q "root=PARTUUID=1234-02" /boot/firmware/cmdline.txt
check "cmdline.txt sur une seule ligne" test "$(wc -l </boot/firmware/cmdline.txt)" = 1
check "« splash » retiré" bash -c '! grep -qw splash /boot/firmware/cmdline.txt'
check "originaux gardés" test -f /boot/firmware/cmdline.txt.avant-linkivi -a -f /boot/firmware/config.txt.avant-linkivi
check "pas d'écran arc-en-ciel" grep -q "^disable_splash=1" /boot/firmware/config.txt
check "utilisateur de l'écran" grep -q "^User=pi$" /etc/systemd/system/linkivi-kiosk.service.d/user.conf
check "démarrage en mode texte" bash -c 'readlink /etc/systemd/system/default.target | grep -q multi-user.target'
check "Linkivi au démarrage" test -L /etc/systemd/system/multi-user.target.wants/linkivi-kiosk.service
check "réseau surveillé" test -L /etc/systemd/system/multi-user.target.wants/linkivi-network.service
check "pas de chien de garde" test ! -e /etc/systemd/system.conf.d/linkivi.conf
check "mise à jour chaque nuit" test -L /etc/systemd/system/timers.target.wants/linkivi-update.timer
check "mise à jour demandée depuis Linkivi : écoutée" test -L /etc/systemd/system/multi-user.target.wants/linkivi-update-ask.path
check "mise à jour demandée : l'écran peut poser sa demande" grep -q "^RuntimeDirectory=linkivi$" /usr/lib/systemd/system/linkivi-kiosk.service
check "correctifs de sécurité seulement, sans redémarrage" grep -q 'Automatic-Reboot "false"' /etc/apt/apt.conf.d/52linkivi-unattended-upgrades
check "journal gardé, petit" grep -q "SystemMaxUse=30M" /etc/systemd/journald.conf.d/linkivi.conf
check "Wi-Fi sans économie d'énergie" grep -q "wifi.powersave=2" /etc/NetworkManager/conf.d/linkivi-wifi.conf

before=$(cat /boot/firmware/cmdline.txt)
/usr/lib/linkivi/setup
check "relancer le réglage ne change rien" test "$before" = "$(cat /boot/firmware/cmdline.txt)"
check "une seule ligne disable_splash" test "$(grep -c '^disable_splash=1' /boot/firmware/config.txt)" = 1

status=$(linkivi-player status 2>&1)
check "status : serveur et version" grep -q "linkivi-player $version" <<<"$status"
check "commande refusée sans sudo" bash -c '! runuser -u pi -- linkivi-player forget 2>/dev/null'
check "adresse de serveur refusée" bash -c '! linkivi-player server "https://a.test/x" 2>/dev/null'
linkivi-player desktop >/dev/null
check "desktop : Linkivi retiré du démarrage" test ! -e /etc/systemd/system/multi-user.target.wants/linkivi-kiosk.service
/usr/lib/linkivi/setup
check "desktop : respecté par une mise à jour" test ! -e /etc/systemd/system/multi-user.target.wants/linkivi-kiosk.service
linkivi-player kiosk >/dev/null
check "kiosk : Linkivi revient" test -L /etc/systemd/system/multi-user.target.wants/linkivi-kiosk.service

again=$(SUDO_USER=pi LINKIVI_ANY_HARDWARE=1 LINKIVI_NO_REBOOT=1 LINKIVI_SERVER=https://app.exemple.test LINKIVI_DEB="$deb" bash "$here/install.sh" 2>&1)
check "relancer l'installation met à jour" grep -q "Paquet linkivi-player installé" <<<"$again"

# Un player resté d'avant la relance, hors du groupe de linkivi-kiosk.service (session PAM) : arrêté avant le suivant.
# Chromium est ici un programme qui ne fait rien, avec les mêmes arguments.
runuser -u pi -- /bin/bash /usr/lib/linkivi/kiosk >/dev/null 2>&1 &
runuser -u pi -- bash -c 'exec -a "chromium --user-data-dir=/home/pi/.local/share/linkivi-player/chromium" sleep 300' &
runuser -u pi -- bash -c 'exec -a "chromium --user-data-dir=/home/pi/.config/chromium" sleep 300' &
sleep 2
check "ancien player : bien en marche avant le ménage" bash -c 'pgrep -u pi -f "^/bin/bash /usr/lib/linkivi/kiosk" >/dev/null && pgrep -u pi -f "linkivi-player/chromium" >/dev/null'
/usr/lib/linkivi/sweep
check "ancien player : arrêté" bash -c '! pgrep -u pi -f "/usr/lib/linkivi/(kiosk|bridge)|linkivi-player/chromium" >/dev/null'
check "ancien player : le Chromium du bureau reste" bash -c 'pgrep -u pi -f "[.]config/chromium" >/dev/null'
check "ancien player : ménage avant chaque démarrage" grep -q "^ExecStartPre=+/usr/lib/linkivi/sweep$" /usr/lib/systemd/system/linkivi-kiosk.service

mkdir -p /tmp/serveur
newer=$(bash "$here/build.sh" 99.0.0)
cp "$newer" /tmp/serveur/paquet.deb
printf '{"version":"99.0.0","size":1}' >/tmp/serveur/version
export LINKIVI_UPDATE_VERSION_URL=file:///tmp/serveur/version LINKIVI_UPDATE_PACKAGE_URL=file:///tmp/serveur/paquet.deb
mkdir -p /run/linkivi && touch /run/linkivi/update-ask
linkivi-player update >/dev/null
check "mise à jour : la demande est prise" test ! -e /run/linkivi/update-ask
check "mise à jour : l'écran sait où elle en est" test "$(cat /var/lib/linkivi/update-state)" = installed
check "mise à jour : version plus récente installée" test "$(linkivi-player version)" = 99.0.0
check "mise à jour : notée" grep -q "$version → 99.0.0" /var/lib/linkivi/last-update
linkivi-player update >/dev/null
check "mise à jour : rien quand c'est à jour" grep -q "à jour (99.0.0)" /var/lib/linkivi/last-update
check "mise à jour : à jour n'est pas un échec" test "$(cat /var/lib/linkivi/update-state)" = installed
check "status : dernière mise à jour" grep -q "^Mise à jour.*à jour (99.0.0)" <<<"$(linkivi-player status)"

# Une installation interrompue après la copie des fichiers : la version est déjà la nouvelle, le paquet n'est pas fini.
interrupted=$(bash "$here/build.sh" 99.0.1)
dpkg --unpack "$interrupted" >/dev/null
printf '{"version":"99.0.1","size":1}' >/tmp/serveur/version
linkivi-player update >/dev/null
check "installation interrompue : terminée à l'essai suivant" test "$(dpkg-query -W -f '${db:Status-Abbrev}${Version}' linkivi-player)" = "ii 99.0.1"
check "installation interrompue : l'écran le sait" test "$(cat /var/lib/linkivi/update-state)" = installed

# La carte de démarrage refuse l'écriture (ici un dossier à la place du fichier de travail) : le player s'installe quand même.
unwritable=$(bash "$here/build.sh" 99.0.2)
cp "$unwritable" /tmp/serveur/paquet.deb
printf '{"version":"99.0.2","size":1}' >/tmp/serveur/version
sed -i 's/ quiet / /' /boot/firmware/cmdline.txt
mkdir /boot/firmware/cmdline.txt.linkivi
line=$(cat /boot/firmware/cmdline.txt)
linkivi-player update >/dev/null
check "démarrage non modifiable : le player s'installe" test "$(dpkg-query -W -f '${db:Status-Abbrev}${Version}' linkivi-player)" = "ii 99.0.2"
check "démarrage non modifiable : cmdline.txt intact" test "$line" = "$(cat /boot/firmware/cmdline.txt)"
rmdir /boot/firmware/cmdline.txt.linkivi

# Une vraie panne d'installation : la raison est notée, et l'essai suivant réussit une fois la cause levée.
broken=$(bash "$here/build.sh" 99.0.3)
cp "$broken" /tmp/serveur/paquet.deb
printf '{"version":"99.0.3","size":1}' >/tmp/serveur/version
linkivi_user=$(grep '^USER=' /etc/linkivi/player.conf)
sed -i 's/^USER=.*/USER=absent/' /etc/linkivi/player.conf
linkivi-player update >/dev/null 2>&1 || true
check "installation en échec : l'écran le sait" test "$(cat /var/lib/linkivi/update-state)" = failed:install
check "installation en échec : raison notée" grep -q "échec de l'installation de 99.0.3 : Linkivi : utilisateur introuvable" /var/lib/linkivi/last-update
sed -i "s/^USER=.*/$linkivi_user/" /etc/linkivi/player.conf
linkivi-player update >/dev/null
check "installation en échec : réussie à l'essai suivant" test "$(dpkg-query -W -f '${db:Status-Abbrev}${Version}' linkivi-player)" = "ii 99.0.3"
rm -f "$interrupted" "$unwritable" "$broken"
unset LINKIVI_UPDATE_VERSION_URL LINKIVI_UPDATE_PACKAGE_URL
rm -f "$newer"

apt-get purge -y -qq linkivi-player >/dev/null
check "désinstallé : réglages effacés" test ! -e /etc/linkivi/player.conf
check "désinstallé : plus au démarrage" test ! -e /etc/systemd/system/multi-user.target.wants/linkivi-kiosk.service

[ "$failures" = 0 ] || { echo "$failures vérification(s) en échec"; exit 1; }
echo "Toutes les vérifications passent."
