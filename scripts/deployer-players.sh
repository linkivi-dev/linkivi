#!/usr/bin/env bash
# Met en place sur le serveur les players compilés par la CI, avec leurs versions précédentes pour revenir en arrière.
#   sudo bash deployer-players.sh /tmp/Linkivi-1.0.300.apk /tmp/linkivi-player_1.0.300_all.deb
#   sudo bash deployer-players.sh /var/lib/linkivi/android/versions/Linkivi-1.0.290.apk      -> revenir à une version gardée
#   sudo bash deployer-players.sh /var/lib/linkivi/raspberrypi/anciennes/linkivi-player_1.0.290_all.deb
# Depuis le PC, scripts/deployer-vps.ps1 télécharge les fichiers de la CI, les copie sur le serveur et lance ce script.
# Android : l'APK servi à /android est /var/lib/linkivi/android/Linkivi.apk ; chaque version reste dans versions/.
# Raspberry Pi : le seul paquet du dossier est celui servi à /raspberrypi ; les précédents vont dans anciennes/.
# Les 5 dernières versions sont gardées.
set -euo pipefail

ANDROID_DIR=/var/lib/linkivi/android
RASPBERRY_DIR=/var/lib/linkivi/raspberrypi
REGLAGES=/etc/linkivi.env
PORT=6001
GARDER=5

echec() { printf '\n\033[1;31mÉchec : %s\033[0m\n' "$*" >&2; exit 1; }
ok() { printf '\033[1;32m%s\033[0m\n' "$*"; }

[[ $EUID -eq 0 ]] || echec "lancez le script avec sudo."
(( $# > 0 )) || echec "donnez au moins un fichier : Linkivi-<version>.apk ou linkivi-player_<version>_all.deb."
id linkivi >/dev/null 2>&1 && [[ -f $REGLAGES ]] || echec "Linkivi n'est pas installé ici : lancez d'abord deployer.sh."

# Ne garde que les $2 fichiers les plus récemment mis en place du dossier $1.
garder_recents() {
  find "$1" -maxdepth 1 -type f -name "$3" -printf '%T@ %p\n' | sort -rn | tail -n +"$(($2 + 1))" | cut -d' ' -f2- |
    while IFS= read -r ancien; do rm -f -- "$ancien"; done
}

redemarrer=false
reglage() {
  grep -q "^$1=" "$REGLAGES" && return
  echo "$1=$2" >> "$REGLAGES"
  redemarrer=true
}

android() {
  local fichier=$1 nom
  nom=$(basename "$fichier")
  install -d -o linkivi -g linkivi "$ANDROID_DIR" "$ANDROID_DIR/versions"
  install -o linkivi -g linkivi -m 644 "$fichier" "$ANDROID_DIR/Linkivi.apk.part"
  [[ $fichier -ef $ANDROID_DIR/versions/$nom ]] || install -o linkivi -g linkivi -m 644 "$fichier" "$ANDROID_DIR/versions/$nom"
  touch "$ANDROID_DIR/versions/$nom"
  mv -f "$ANDROID_DIR/Linkivi.apk.part" "$ANDROID_DIR/Linkivi.apk"
  garder_recents "$ANDROID_DIR/versions" $((GARDER + 1)) 'Linkivi-*.apk'
  reglage Android__Apk "$ANDROID_DIR/Linkivi.apk"
  ok "Android : $nom servi à /android"
}

raspberry() {
  local fichier=$1 nom ancien
  nom=$(basename "$fichier")
  install -d -o linkivi -g linkivi "$RASPBERRY_DIR" "$RASPBERRY_DIR/anciennes"
  install -o linkivi -g linkivi -m 644 "$fichier" "$RASPBERRY_DIR/$nom.part"
  for ancien in "$RASPBERRY_DIR"/linkivi-player_*_all.deb; do
    [[ -e $ancien ]] && mv -f "$ancien" "$RASPBERRY_DIR/anciennes/"
  done
  mv -f "$RASPBERRY_DIR/$nom.part" "$RASPBERRY_DIR/$nom"
  rm -f "$RASPBERRY_DIR/anciennes/$nom"
  garder_recents "$RASPBERRY_DIR/anciennes" "$GARDER" 'linkivi-player_*_all.deb'
  reglage RaspberryPi__Folder "$RASPBERRY_DIR"
  ok "Raspberry Pi : $nom servi à /raspberrypi"
}

for fichier in "$@"; do
  [[ -f $fichier ]] || echec "fichier introuvable : $fichier"
  case "$(basename "$fichier")" in
    Linkivi-[0-9]*.apk) android "$fichier" ;;
    linkivi-player_[0-9]*_all.deb) raspberry "$fichier" ;;
    *) echec "nom inattendu : $fichier (Linkivi-<version>.apk ou linkivi-player_<version>_all.deb)" ;;
  esac
done

if $redemarrer; then
  echo "Réglages des players ajoutés à $REGLAGES : redémarrage de Linkivi."
  systemctl restart linkivi
  sleep 5
fi

for chemin in /android/version /raspberrypi/version; do
  printf '%s : %s\n' "$chemin" "$(curl -fsS --retry 10 --retry-delay 2 --retry-connrefused "http://127.0.0.1:${PORT}${chemin}" 2>/dev/null || echo 'rien de servi')"
done
