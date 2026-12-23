#!/usr/bin/env bash
# Sauvegarde de la base et des réglages de Linkivi (docs/serveur.md), installée par installer-sauvegarde.sh.
# Elle dit comment elle s'est passée dans /var/lib/linkivi-sauvegarde, sans aucune donnée : Console › État du serveur le lit,
# alors que les sauvegardes elles-mêmes restent fermées à Linkivi.
set -euo pipefail
umask 027
DOSSIER=/var/backups/linkivi
RAPPORT=/var/lib/linkivi-sauvegarde
GARDER=14

rapport() {
  printf '%s\n' "$2" > "$RAPPORT/.$1"
  chmod 644 "$RAPPORT/.$1"
  mv "$RAPPORT/.$1" "$RAPPORT/$1"
}
fin() {
  local code=$?
  rm -f "$DOSSIER/.en-cours.dump"
  if [[ $code -ne 0 ]]; then rapport essai.json "{\"date\":\"$(date -Iseconds)\",\"reussi\":false}"; fi
}

install -d -m 755 "$RAPPORT"
trap fin EXIT
install -d -m 750 -g debian "$DOSSIER"
cd "$DOSSIER"
fichier="base-$(date +%F-%H%M%S).dump"
runuser -u postgres -- pg_dump --format=custom linkividb > .en-cours.dump
pg_restore --list .en-cours.dump > /dev/null
mv .en-cours.dump "$fichier"
cp /etc/linkivi.env linkivi.env
if [[ -f /etc/caddy/Caddyfile ]]; then cp /etc/caddy/Caddyfile Caddyfile; fi
chgrp debian -- *
chmod 640 -- *
find . -maxdepth 1 -name 'base-*.dump' | sort -r | tail -n +$((GARDER + 1)) | xargs -r rm --

date="$(date -Iseconds)"
gardees="$(find . -maxdepth 1 -name 'base-*.dump' | wc -l)"
rapport reussite.json "{\"date\":\"$date\",\"octets\":$(stat -c %s "$fichier"),\"gardees\":$gardees,\"octets_dossier\":$(du -sb . | cut -f1)}"
rapport essai.json "{\"date\":\"$date\",\"reussi\":true}"
echo "Sauvegarde : $DOSSIER/$fichier ($(du -h "$fichier" | cut -f1))"
