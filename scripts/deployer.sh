#!/usr/bin/env bash
# Déploie Linkivi sur le serveur de production (VPS Debian 13, https://app.linkivi.com), ou le met à jour : relançable sans risque.
# Depuis le PC, scripts/deployer-vps.ps1 copie ce script sur le VPS et le lance.
#   sudo SUPERADMIN_EMAIL=moi@exemple.ch bash deployer.sh   -> première installation (branche main)
#   sudo bash deployer.sh                                    -> mise à jour
#   sudo BRANCHE=ma-branche bash deployer.sh
#   COMMIT et ETAPE (fichier où écrire l'étape en cours) viennent de linkivi-commande, quand la console déploie.
# Ce qu'il fait : installe ce qui manque pour compiler (git, SDK .NET 10, Node 22), récupère le code dans
# /opt/linkivi-src, compile et publie dans /opt/linkivi, crée /etc/linkivi.env et /var/lib/linkivi/media
# s'ils manquent (sans jamais écraser un réglage existant), prépare /var/lib/linkivi/android pour l'APK Android, installe le service systemd « linkivi »,
# le redémarre et vérifie /health. La version précédente reste dans /opt/linkivi.precedente. Si la nouvelle ne répond pas et
# n'a pas changé la base, la précédente est remise (code 3) ; si elle l'a changée, rien n'est remis (code 4).
# PostgreSQL (base linkividb, rôle linkiviadm) et ffmpeg doivent déjà être installés ; Caddy, sur la même machine, publie le port 6001 en HTTPS.
# Le code est lu avec une clé SSH propre au serveur (/root/.ssh/linkivi_deploy), déclarée en
# lecture seule dans les clés de déploiement du dépôt GitHub.
set -euo pipefail

DEPOT="git@github.com:linkivi-dev/linkivi.git"
CLE=/root/.ssh/linkivi_deploy
BRANCHE="${BRANCHE:-main}"
SOURCES=/opt/linkivi-src
APP=/opt/linkivi
REGLAGES=/etc/linkivi.env
MEDIAS=/var/lib/linkivi/media
ANDROID_DIR=/var/lib/linkivi/android
RASPBERRY_DIR=/var/lib/linkivi/raspberrypi
PORT=6001
BASE="${BASE:-linkividb}"
ROLE="${ROLE:-linkiviadm}"
ADRESSE_PUBLIQUE="${ADRESSE_PUBLIQUE:-https://app.linkivi.com}"

etape() { printf '\n\033[1;34m== %s\033[0m\n' "$*"; }
suivre() { [[ -z ${ETAPE:-} ]] || echo "$1" > "$ETAPE"; }
echec() { printf '\n\033[1;31mÉchec : %s\033[0m\n' "$*" >&2; exit 1; }

[[ $EUID -eq 0 ]] || echec "lancez le script avec sudo."

etape "Outils de compilation"
apt-get update -qq
apt-get install -y -qq git curl ca-certificates gnupg >/dev/null
if ! dotnet --list-sdks 2>/dev/null | grep -q '^10\.'; then
  if [[ ! -f /etc/apt/sources.list.d/microsoft-prod.list && ! -f /etc/apt/sources.list.d/microsoft-prod.sources ]]; then
    curl -fsSL -o /tmp/packages-microsoft-prod.deb https://packages.microsoft.com/config/debian/13/packages-microsoft-prod.deb
    dpkg -i /tmp/packages-microsoft-prod.deb >/dev/null
    apt-get update -qq
  fi
  apt-get install -y -qq dotnet-sdk-10.0 >/dev/null
fi
if ! command -v node >/dev/null || (( $(node -p 'process.versions.node.split(".")[0]') < 22 )); then
  curl -fsSL https://deb.nodesource.com/setup_22.x | bash - >/dev/null
  apt-get install -y -qq nodejs >/dev/null
fi
echo "SDK .NET $(dotnet --version), Node $(node -v), $(git --version)"

etape "Code source ($BRANCHE)"
if [[ ! -f $CLE ]]; then
  ssh-keygen -q -t ed25519 -N '' -C "linkivi-deploy@$(hostname)" -f "$CLE"
  echec "clé créée. Ajoutez-la en lecture seule aux clés de déploiement du dépôt, puis relancez : $(cat "$CLE.pub")"
fi
export GIT_SSH_COMMAND="ssh -i $CLE -o IdentitiesOnly=yes -o StrictHostKeyChecking=accept-new"
if [[ ! -d $SOURCES/.git ]]; then
  git clone --quiet --branch "$BRANCHE" "$DEPOT" "$SOURCES"
  chmod 700 "$SOURCES"
fi
git -C "$SOURCES" fetch --quiet origin "$BRANCHE"
git -C "$SOURCES" checkout --quiet --force -B "$BRANCHE" "${COMMIT:-FETCH_HEAD}"
echo "Version : $(git -C "$SOURCES" log -1 --format='%h %s')"

etape "Compilation"
suivre compilation
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
npm ci --silent --prefix "$SOURCES/src/Linkivi.Player"
rm -rf "$APP.nouvelle"
dotnet publish "$SOURCES/src/Linkivi.Host/Linkivi.Host.csproj" -c Release -o "$APP.nouvelle" --nologo -v quiet

etape "Compte du service, dossiers et réglages"
id linkivi >/dev/null 2>&1 || useradd --system --home-dir /var/lib/linkivi --shell /usr/sbin/nologin linkivi
install -d -o linkivi -g linkivi /var/lib/linkivi
chown -R linkivi:linkivi /var/lib/linkivi
# Ce dossier appartient à Linkivi : on y travaille sous son compte. En root, un lien posé par une application compromise mènerait ailleurs.
runuser -u linkivi -- mkdir -p "$MEDIAS" "$ANDROID_DIR" "$RASPBERRY_DIR"
if [[ ! -f $REGLAGES ]]; then
  [[ -n ${SUPERADMIN_EMAIL:-} ]] || echec "première installation : donnez SUPERADMIN_EMAIL=adresse."
  MDP=$(openssl rand -base64 33 | tr -d '/+=')
  MDP_ADMIN="$(openssl rand -base64 18 | tr -d '/+=')-Lk7"
  sudo -u postgres psql -q -c "ALTER ROLE ${ROLE} WITH LOGIN PASSWORD '${MDP}'"
  cat > "$REGLAGES" <<FIN
ASPNETCORE_ENVIRONMENT=Production
# Caddy, sur la même machine, sert le HTTPS : l'app n'écoute que la machine elle-même et croit ses en-têtes.
ASPNETCORE_URLS=http://127.0.0.1:${PORT}
ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
ConnectionStrings__Linkivi=Host=localhost;Port=5432;Database=${BASE};Username=${ROLE};Password=${MDP}
Media__Root=${MEDIAS}
Platform__PublicUrl=${ADRESSE_PUBLIQUE}
Platform__SuperAdmin__Email=${SUPERADMIN_EMAIL}
Platform__SuperAdmin__Password=${MDP_ADMIN}
# Le serveur d'e-mails se règle dans la console (Console › E-mails). En secours seulement, ces lignes l'emportent sur la console.
#Email__From=Linkivi <no-reply@exemple.ch>
#Email__Smtp__Host=
#Email__Smtp__Port=587
#Email__Smtp__UserName=
#Email__Smtp__Password=
FIN
  echo "Réglages écrits dans $REGLAGES (mots de passe de la base et du super-administrateur dedans)."
else
  echo "$REGLAGES existe déjà : gardé tel quel."
fi
# L'APK de l'app Android, déposé à la main à cet endroit, est servi à /android (players.md, règle 27).
grep -q '^Android__Apk=' "$REGLAGES" || echo "Android__Apk=${ANDROID_DIR}/Linkivi.apk" >> "$REGLAGES"
[[ -f $ANDROID_DIR/Linkivi.apk ]] || echo "Pas encore d'APK Android : lancez sudo bash deployer-players.sh pour déposer celui de la CI."
# Les paquets du player Raspberry Pi (linkivi-player_<version>_all.deb), déposés à la main : le plus récent est servi à /raspberrypi (ADR 0028).
grep -q '^RaspberryPi__Folder=' "$REGLAGES" || echo "RaspberryPi__Folder=${RASPBERRY_DIR}" >> "$REGLAGES"
compgen -G "$RASPBERRY_DIR/linkivi-player_*_all.deb" >/dev/null || echo "Pas encore de paquet Raspberry Pi : lancez sudo bash deployer-players.sh pour déposer ceux de la CI."
# Le script qui dépose les players de la CI, mis à jour à côté de celui-ci : « sudo bash deployer-players.sh ».
ICI=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
[[ $ICI -ef $SOURCES/scripts ]] || install -m 644 "$SOURCES/scripts/deployer-players.sh" "$ICI/deployer-players.sh"
[[ ! -x /usr/local/sbin/linkivi-commande ]] || install -m 755 "$SOURCES/scripts/linkivi-commande.sh" /usr/local/sbin/linkivi-commande
chown root:linkivi "$REGLAGES"
chmod 640 "$REGLAGES"

etape "Service systemd « linkivi »"
cat > /etc/systemd/system/linkivi.service <<FIN
[Unit]
Description=Linkivi
After=network-online.target postgresql.service
Wants=network-online.target

[Service]
User=linkivi
Group=linkivi
WorkingDirectory=${APP}
EnvironmentFile=${REGLAGES}
ExecStart=/usr/bin/dotnet ${APP}/Linkivi.Host.dll
Restart=always
RestartSec=5
KillSignal=SIGINT
TimeoutStopSec=30

[Install]
WantedBy=multi-user.target
FIN
systemctl daemon-reload
systemctl enable --quiet linkivi

etape "Mise en place de la nouvelle version"
suivre installation
# Le nombre de changements déjà faits à la base, module par module ; rien si la base ne se lit pas.
changements() {
  sudo -u postgres psql -X -At -d "$BASE" 2>/dev/null <<'FIN' || true
SELECT format('SELECT %L, count(*) FROM %I.%I', schemaname, schemaname, tablename) FROM pg_tables WHERE tablename = '__ef_migrations_history' ORDER BY schemaname \gexec
FIN
}
repond() {
  local fin=$((SECONDS + 120))
  while (( SECONDS < fin )); do
    ! curl -fsS --max-time 5 "http://127.0.0.1:${PORT}/health" >/dev/null 2>&1 || return 0
    sleep 2
  done
  return 1
}
systemctl stop linkivi || true
avant=$(changements)
if [[ -d $APP ]]; then
  rm -rf "$APP.precedente"
  mv "$APP" "$APP.precedente"
fi
mv "$APP.nouvelle" "$APP"
chown -R root:root "$APP"
systemctl start linkivi

etape "Vérification"
suivre verification
if repond; then
  printf '\n\033[1;32mLinkivi répond sur http://127.0.0.1:%s (version %s).\033[0m\n' "$PORT" "$(git -C "$SOURCES" log -1 --format=%h)"
  exit 0
fi
journalctl -u linkivi -n 40 --no-pager
# Arrêtée avant de compter : elle pourrait encore être en train de changer la base.
systemctl stop linkivi || true
[[ -d $APP.precedente ]] || { systemctl start linkivi || true; echec "Linkivi ne répond pas après 2 minutes (journal ci-dessus)."; }
if [[ -z $avant || $avant != "$(changements)" ]]; then
  systemctl start linkivi || true
  printf '\n\033[1;31mÉchec : Linkivi ne répond pas après 2 minutes et la base a peut-être changé. Rien n'\''est remis : voir docs/serveur.md, « Revenir à la version précédente ».\033[0m\n' >&2
  exit 4
fi
etape "Retour à la version précédente"
suivre retour
rm -rf "$APP.cassee"
mv "$APP" "$APP.cassee"
mv "$APP.precedente" "$APP"
systemctl start linkivi
repond || echec "la version précédente ne répond pas non plus (journalctl -u linkivi)."
printf '\n\033[1;33mLa nouvelle version ne répondait pas : la précédente est remise. La nouvelle est gardée dans %s.\033[0m\n' "$APP.cassee" >&2
exit 3
