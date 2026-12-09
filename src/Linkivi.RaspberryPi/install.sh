#!/bin/bash
# Installe le player Linkivi sur un Raspberry Pi (players.md, règle 32 ; ADR 0028).
#   curl -fsSL <adresse de Linkivi>/raspberrypi/install | sudo bash
# Servi par Linkivi, qui remplace @@SERVER@@ par sa propre adresse. Tout est dans main : bash lit le script en entier avant
# de l'exécuter, apt ne peut donc pas avaler la suite depuis l'entrée standard.
set -euo pipefail

SERVER="${LINKIVI_SERVER:-@@SERVER@@}"

ok() { printf '\033[32m✓\033[0m %s\n' "$1"; }
fail() {
  printf '\033[31m✗\033[0m %s\n' "$1" >&2
  [ -n "${2:-}" ] && printf '  %s\n' "$2" >&2
  exit 1
}

check_system() {
  [ "$(id -u)" = 0 ] || fail "Lancez cette commande avec sudo :" "curl -fsSL $SERVER/raspberrypi/install | sudo bash"
  local arch model memory
  arch=$(dpkg --print-architecture 2>/dev/null || echo inconnu)
  if [ "$arch" = armhf ] || [ "$arch" = armel ]; then
    fail "Raspberry Pi OS 32 bits : réinstallez la version 64 bits" "avec Raspberry Pi Imager, puis relancez cette commande."
  fi
  if [ -z "${LINKIVI_ANY_HARDWARE:-}" ]; then
    [ "$arch" = arm64 ] || fail "Linkivi s'installe sur Raspberry Pi OS 64 bits." "Système trouvé : $arch."
    model=$(tr -d '\0' </proc/device-tree/model 2>/dev/null || true)
    memory=$(awk '/^MemTotal:/ { print $2 }' /proc/meminfo)
    case "$model" in
      *"Raspberry Pi 4"* | *"Raspberry Pi 5"* | *"Compute Module 4"* | *"Compute Module 5"*) ;;
      *) fail "${model:-Cet appareil} : trop juste pour les vidéos et les compositions." "Linkivi demande un Raspberry Pi 4 ou 5 avec 2 Go au moins." ;;
    esac
    [ "${memory:-0}" -ge 1800000 ] || fail "$model avec moins de 2 Go de mémoire : trop juste pour les vidéos et les compositions." "Linkivi demande un Raspberry Pi 4 ou 5 avec 2 Go au moins."
  else
    model="Appareil d'essai"
  fi
  # shellcheck source=/dev/null
  . /etc/os-release
  [ "${VERSION_ID%%.*}" -ge 12 ] 2>/dev/null || fail "$PRETTY_NAME est trop ancien." "Installez Raspberry Pi OS 64 bits récent (Debian 12 ou plus) avec Raspberry Pi Imager."
  DESCRIPTION="$model · $PRETTY_NAME"
  if [ -e /usr/share/xsessions ] || [ -e /usr/share/wayland-sessions ]; then DESCRIPTION+=" · avec bureau"; else DESCRIPTION+=" · sans bureau"; fi
}

pick_user() {
  USER_NAME=${SUDO_USER:-}
  if [ -z "$USER_NAME" ] || [ "$USER_NAME" = root ]; then
    USER_NAME=$(getent passwd | awk -F: '$3 >= 1000 && $3 < 60000 { print $1; exit }')
  fi
  [ -n "$USER_NAME" ] || fail "Aucun utilisateur pour afficher l'écran." "Créez-en un avec Raspberry Pi Imager, puis relancez cette commande."
}

download() {
  PACKAGE=$(mktemp -d)/linkivi-player.deb
  if [ -n "${LINKIVI_DEB:-}" ]; then
    cp "$LINKIVI_DEB" "$PACKAGE"
  elif ! curl -fsSL "$SERVER/raspberrypi" -o "$PACKAGE"; then
    fail "Le player n'est pas encore déposé sur $SERVER." "Réessayez plus tard ou prévenez votre administrateur Linkivi."
  fi
  VERSION=$(dpkg-deb -f "$PACKAGE" Version)
}

# Le player du POC (Linkii.RaspberryPlayer), lancé avec la session du bureau : arrêté et retiré, son démarrage d'origine rendu.
remove_poc() {
  local home
  home=$(getent passwd "$USER_NAME" | cut -d: -f6)
  [ -n "$home" ] && [ -e "$home/.local/share/linkivi-app" ] || return 0
  pkill -x linkivi-pi 2>/dev/null || true
  rm -rf "$home/.local/share/linkivi-app" "$home/.local/share/linkivi" "$home/.config/linkivi"
  rm -f "$home/.config/autostart/linkivi.desktop" "$home/.config/autostart/linkivi-curseur.desktop" "$home/.config/autostart/wf-panel-pi.desktop"
  if [ -f "$home/.config/labwc/autostart.avant-linkivi" ]; then
    mv -f "$home/.config/labwc/autostart.avant-linkivi" "$home/.config/labwc/autostart"
  else
    rm -f "$home/.config/labwc/autostart"
  fi
  rm -f /etc/sudoers.d/linkivi
  ok "Ancien player Linkivi (POC) retiré"
}

write_conf() {
  mkdir -p /etc/linkivi
  printf 'SERVER=%s\nUSER=%s\nMODE=kiosk\n' "$SERVER" "$USER_NAME" >/etc/linkivi/player.conf
}

install_package() {
  export DEBIAN_FRONTEND=noninteractive
  apt-get update -qq </dev/null >/dev/null || true
  apt-get install -y -qq --no-install-recommends "$PACKAGE" </dev/null >/tmp/linkivi-install.log 2>&1 \
    || fail "L'installation du paquet a échoué." "Détail dans /tmp/linkivi-install.log."
}

main() {
  check_system
  pick_user
  download
  echo "Linkivi pour Raspberry Pi · version $VERSION"
  ok "$DESCRIPTION"
  remove_poc
  write_conf
  install_package
  ok "Paquet linkivi-player installé, avec Chromium et l'affichage minimal (cage)"
  ok "Linkivi démarre seul sur l'écran, avec l'utilisateur « $USER_NAME »"
  ok "Écran jamais en veille · sortie HDMI en 1920 × 1080"
  ok "Serveur : $SERVER"
  if [ -e /usr/share/xsessions ] || [ -e /usr/share/wayland-sessions ]; then
    echo "Bureau gardé : « sudo linkivi-player desktop » le rend."
  fi
  if [ -n "${LINKIVI_NO_REBOOT:-}" ]; then
    echo "Redémarrez le Pi (sudo reboot) : le code de connexion s'affichera à l'écran."
    return
  fi
  echo "Redémarrage dans 10 s : le code de connexion s'affichera à l'écran."
  sleep 10
  systemctl reboot
}

main "$@"
