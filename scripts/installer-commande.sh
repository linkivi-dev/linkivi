#!/usr/bin/env bash
# Permet à Console › État du serveur de déployer et de redémarrer (ADR 0050) ; à relancer pour changer le mot de passe.
#   sudo bash /opt/linkivi-src/scripts/installer-commande.sh
# Demande un mot de passe de déploiement, dont le VPS ne garde que l'empreinte, et installe la prise où Linkivi dépose ses demandes.
set -euo pipefail
[[ $EUID -eq 0 ]] || { echo "Échec : lancez le script avec sudo." >&2; exit 1; }
SECRET=/etc/linkivi-commande
SUIVI=/var/lib/linkivi-commande

IFS= read -rsp "Mot de passe de déploiement (12 caractères au moins) : " mot; echo
(( ${#mot} >= 12 && ${#mot} <= 200 )) || { echo "Échec : 12 à 200 caractères. Rien n'a été changé." >&2; exit 1; }
IFS= read -rsp "Encore une fois : " encore; echo
[[ $mot == "$encore" ]] || { echo "Échec : les deux mots de passe sont différents. Rien n'a été changé." >&2; exit 1; }

install -d -m 700 "$SECRET"
install -d -m 755 "$SUIVI"
(umask 077; printf '%s\n' "$mot" | openssl passwd -6 -stdin > "$SECRET/mot-de-passe")
# Le compte connecté à GitHub CLI, pour les players.
echo "${SUDO_USER:-root}" > "$SECRET/compte"
rm -f "$SECRET/rates"
install -m 755 "$(dirname "$0")/linkivi-commande.sh" /usr/local/sbin/linkivi-commande

cat > /etc/systemd/system/linkivi-commande.socket <<'FIN'
[Unit]
Description=Demandes de la console Linkivi

[Socket]
ListenStream=/run/linkivi-commande.sock
SocketMode=0660
SocketGroup=linkivi
Accept=yes
MaxConnections=4

[Install]
WantedBy=sockets.target
FIN

cat > /etc/systemd/system/linkivi-commande@.service <<'FIN'
[Unit]
Description=Demande de la console Linkivi
CollectMode=inactive-or-failed

[Service]
ExecStart=/usr/local/sbin/linkivi-commande
StandardInput=socket
StandardOutput=socket
StandardError=journal
RuntimeMaxSec=60
FIN

systemctl daemon-reload
systemctl enable --now linkivi-commande.socket
systemctl restart linkivi-commande.socket
echo "Prêt : les boutons de Console › État du serveur marchent, avec ce mot de passe."
