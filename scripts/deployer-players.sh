#!/usr/bin/env bash
# Met en place sur le serveur les players Android et Raspberry Pi compilés par la CI, en gardant les versions précédentes.
# À côté de deployer.sh sur le serveur (deployer.sh le met à jour à chaque passage) :
#   sudo bash deployer-players.sh                 -> les players du dernier passage réussi de la CI sur main
#   sudo bash deployer-players.sh 1.0.380         -> une version précise : reprise des versions gardées, sinon téléchargée
#   sudo bash deployer-players.sh Linkivi-1.0.300.apk linkivi-player_1.0.300_all.deb   -> des fichiers déjà copiés
# Le téléchargement passe par GitHub CLI (sudo apt install gh, puis « gh auth login » une fois, sans sudo) : GitHub ne donne
# les fichiers de la CI qu'à un compte connecté. Depuis le PC, scripts/deployer-vps.ps1 fait la même chose.
# Android : l'APK servi à /android est /var/lib/linkivi/android/Linkivi.apk ; chaque version reste dans versions/.
# Raspberry Pi : le seul paquet du dossier est celui servi à /raspberrypi ; les précédents vont dans anciennes/.
# Les 5 dernières versions sont gardées.
set -euo pipefail

ANDROID_DIR=/var/lib/linkivi/android
RASPBERRY_DIR=/var/lib/linkivi/raspberrypi
REGLAGES=/etc/linkivi.env
PORT=6001
GARDER=5
DEPOT=linkivi-dev/linkivi

echec() { printf '\n\033[1;31mÉchec : %s\033[0m\n' "$*" >&2; exit 1; }
ok() { printf '\033[1;32m%s\033[0m\n' "$*"; }

[[ $EUID -eq 0 ]] || echec "lancez le script avec sudo."
id linkivi >/dev/null 2>&1 && [[ -f $REGLAGES ]] || echec "Linkivi n'est pas installé ici : lancez d'abord deployer.sh."

# Les dossiers des players appartiennent à Linkivi : on y travaille sous son compte. En root, un lien posé par une application
# compromise ferait lire ou écrire ailleurs.
sous_linkivi() { runuser -u linkivi -- "$@"; }

# Copie le fichier $1 à $2, sous le compte de Linkivi. Il ne peut pas lire un fichier téléchargé : root le lui passe.
deposer() {
  if [[ $1 == /var/lib/linkivi/* ]]; then
    sous_linkivi install -m 644 -- "$1" "$2"
  else
    sous_linkivi sh -c 'umask 022; rm -f -- "$1"; cat > "$1"' _ "$2" < "$1"
  fi
}

# Ne garde que les $2 fichiers les plus récemment mis en place du dossier $1.
garder_recents() {
  sous_linkivi find "$1" -maxdepth 1 -type f -name "$3" -printf '%T@ %p\n' | sort -rn | tail -n +"$(($2 + 1))" | cut -d' ' -f2- |
    while IFS= read -r ancien; do sous_linkivi rm -f -- "$ancien" < /dev/null; done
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
  sous_linkivi mkdir -p "$ANDROID_DIR/versions"
  deposer "$fichier" "$ANDROID_DIR/Linkivi.apk.part"
  [[ $fichier -ef $ANDROID_DIR/versions/$nom ]] || deposer "$fichier" "$ANDROID_DIR/versions/$nom"
  sous_linkivi touch "$ANDROID_DIR/versions/$nom" || true
  sous_linkivi mv -f "$ANDROID_DIR/Linkivi.apk.part" "$ANDROID_DIR/Linkivi.apk"
  garder_recents "$ANDROID_DIR/versions" $((GARDER + 1)) 'Linkivi-*.apk'
  reglage Android__Apk "$ANDROID_DIR/Linkivi.apk"
  ok "Android : $nom servi à /android"
}

raspberry() {
  local fichier=$1 nom ancien
  nom=$(basename "$fichier")
  sous_linkivi mkdir -p "$RASPBERRY_DIR/anciennes"
  deposer "$fichier" "$RASPBERRY_DIR/$nom.part"
  for ancien in "$RASPBERRY_DIR"/linkivi-player_*_all.deb; do
    [[ -e $ancien ]] && sous_linkivi mv -f "$ancien" "$RASPBERRY_DIR/anciennes/"
  done
  sous_linkivi mv -f "$RASPBERRY_DIR/$nom.part" "$RASPBERRY_DIR/$nom"
  sous_linkivi rm -f "$RASPBERRY_DIR/anciennes/$nom"
  garder_recents "$RASPBERRY_DIR/anciennes" "$GARDER" 'linkivi-player_*_all.deb'
  reglage RaspberryPi__Folder "$RASPBERRY_DIR"
  ok "Raspberry Pi : $nom servi à /raspberrypi"
}

# GitHub CLI tourne sous le compte qui a lancé sudo : c'est lui qui a fait « gh auth login ».
gh_compte() { sudo -u "${SUDO_USER:-root}" -H gh "$@"; }

# Télécharge dans $TELECHARGES les players du passage de la CI numéro $1 (vide : le dernier réussi sur main) ; écrit sa version.
telecharger() {
  command -v gh >/dev/null || echec "GitHub CLI manque : sudo apt install -y gh, puis gh auth login (sans sudo)."
  gh_compte auth status >/dev/null 2>&1 || echec "GitHub CLI n'est pas connecté : lancez gh auth login (sans sudo), puis relancez."
  local filtre='.[0]' passage numero
  [[ -n $1 ]] && filtre=".[] | select(.number == $1)"
  read -r passage numero < <(gh_compte run list -R "$DEPOT" -w ci.yml -b main -e push -s success -L 100 \
    --json databaseId,number --jq "$filtre | \"\\(.databaseId) \\(.number)\"" | head -n 1) || true
  [[ -n ${passage:-} ]] || echec "aucun passage réussi de la CI sur main${1:+ avec le numéro $1}."
  echo "Passage $passage de la CI : version 1.0.$numero"
  chown "${SUDO_USER:-root}" "$TELECHARGES"
  (cd "$TELECHARGES" && gh_compte run download "$passage" -R "$DEPOT" -n linkivi-android-tv -n linkivi-raspberry-pi) ||
    echec "fichiers du passage $passage introuvables (la CI les garde 30 jours)."
  VERSION=1.0.$numero
}

TELECHARGES=$(mktemp -d)
trap 'rm -rf "$TELECHARGES"' EXIT
# Version servie à $1 en ce moment ; vide si rien n'est servi ou si Linkivi ne répond pas.
servie() { curl -fsS --max-time 10 "http://127.0.0.1:${PORT}$1" 2>/dev/null | grep -oE '[0-9]+\.[0-9]+\.[0-9]+' | head -n 1 || true; }

# Vrai si la version $1 est plus récente que la version $2.
plus_recente() { [[ -n $1 && $1 != "$2" && $(printf '%s\n%s\n' "$1" "$2" | sort -V | tail -n 1) == "$1" ]]; }

fichiers=("$@")
if (( $# == 0 )) || [[ $# == 1 && $1 =~ ^1\.0\.[0-9]+$ ]]; then
  VERSION=${1:-}
  apk=$ANDROID_DIR/versions/Linkivi-$VERSION.apk
  deb=$RASPBERRY_DIR/anciennes/linkivi-player_${VERSION}_all.deb
  [[ -f $deb ]] || deb=$RASPBERRY_DIR/linkivi-player_${VERSION}_all.deb
  if [[ -z $VERSION || ! -f $apk || ! -f $deb ]]; then
    telecharger "${VERSION#1.0.}"
    apk=$(find "$TELECHARGES/linkivi-android-tv" -name '*.apk' | head -n 1)
    [[ -n $apk ]] || echec "pas d'APK dans les fichiers de la CI."
    mv "$apk" "$TELECHARGES/Linkivi-$VERSION.apk"
    apk=$TELECHARGES/Linkivi-$VERSION.apk
    deb=$TELECHARGES/linkivi-raspberry-pi/linkivi-player_${VERSION}_all.deb
  else
    echo "Version $VERSION reprise des versions gardées sur le serveur."
  fi
  fichiers=("$apk" "$deb")
  # Sans version demandée, on ne revient jamais en arrière : un player a pu être mis à la main depuis.
  if (( $# == 0 )); then
    fichiers=()
    for paire in "Android|/android/version|$apk" "Raspberry Pi|/raspberrypi/version|$deb"; do
      IFS='|' read -r player chemin fichier <<< "$paire"
      en_place=$(servie "$chemin")
      if plus_recente "$en_place" "$VERSION"; then
        echo "$player : la version en place ($en_place) est plus récente que $VERSION, elle reste. Pour revenir en arrière : sudo bash deployer-players.sh $VERSION"
      else
        fichiers+=("$fichier")
      fi
    done
  fi
fi

for fichier in "${fichiers[@]}"; do
  [[ -f $fichier ]] || echec "fichier introuvable : $fichier (rien n'a été changé)."
done
for fichier in "${fichiers[@]}"; do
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
