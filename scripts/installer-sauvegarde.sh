#!/usr/bin/env bash
# Installe sur le VPS la sauvegarde de chaque nuit (docs/serveur.md), ou la remplace par la version de ce dossier ; relançable sans risque.
#   sudo bash /opt/linkivi-src/scripts/installer-sauvegarde.sh
# Installe la commande « linkivi-sauvegarde » et la tâche de 02:30, puis fait une première sauvegarde. Les sauvegardes déjà là restent.
set -euo pipefail
[[ $EUID -eq 0 ]] || { echo "Échec : lancez le script avec sudo." >&2; exit 1; }

install -m 755 "$(dirname "$0")/linkivi-sauvegarde.sh" /usr/local/sbin/linkivi-sauvegarde

cat > /etc/systemd/system/linkivi-sauvegarde.service <<'FIN'
[Unit]
Description=Sauvegarde de Linkivi
After=postgresql.service

[Service]
Type=oneshot
ExecStart=/usr/local/sbin/linkivi-sauvegarde
FIN

cat > /etc/systemd/system/linkivi-sauvegarde.timer <<'FIN'
[Unit]
Description=Sauvegarde de Linkivi chaque nuit

[Timer]
OnCalendar=*-*-* 02:30
Persistent=true

[Install]
WantedBy=timers.target
FIN

systemctl daemon-reload
systemctl enable --now linkivi-sauvegarde.timer
linkivi-sauvegarde
