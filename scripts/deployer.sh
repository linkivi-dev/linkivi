#!/usr/bin/env bash
# Déploie Linkivi sur le serveur de production (Debian 13), ou le met à jour : relançable sans risque.
#   sudo bash deployer.sh            -> déploie la branche main
#   sudo BRANCHE=ma-branche bash deployer.sh
# Ce qu'il fait : installe ce qui manque pour compiler (git, SDK .NET 10, Node 22), récupère le code dans
# /opt/linkivi-src, compile et publie dans /opt/linkivi, crée /etc/linkivi.env et /var/lib/linkivi/media
# s'ils manquent (sans jamais écraser un réglage existant), installe le service systemd « linkivi »,
# le redémarre et vérifie /health. La version précédente reste dans /opt/linkivi.precedente.
# PostgreSQL (base linkividb, rôle linkivi) et ffmpeg doivent déjà être installés.
set -euo pipefail

DEPOT="github.com/linkivi-dev/linkivi.git"
BRANCHE="${BRANCHE:-main}"
SOURCES=/opt/linkivi-src
APP=/opt/linkivi
REGLAGES=/etc/linkivi.env
MEDIAS=/var/lib/linkivi/media
PORT=5200

etape() { printf '\n\033[1;34m== %s\033[0m\n' "$*"; }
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
if [[ ! -d $SOURCES/.git ]]; then
  read -r -s -p "Jeton GitHub (lecture du dépôt privé) : " JETON; echo
  [[ -n $JETON ]] || echec "jeton vide."
  git clone --quiet --branch "$BRANCHE" "https://x-access-token:${JETON}@${DEPOT}" "$SOURCES"
  chmod 700 "$SOURCES"
fi
git -C "$SOURCES" fetch --quiet origin "$BRANCHE"
git -C "$SOURCES" checkout --quiet --force -B "$BRANCHE" FETCH_HEAD
echo "Version : $(git -C "$SOURCES" log -1 --format='%h %s')"

etape "Compilation"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
npm ci --silent --prefix "$SOURCES/src/Linkivi.Player"
rm -rf "$APP.nouvelle"
dotnet publish "$SOURCES/src/Linkivi.Host/Linkivi.Host.csproj" -c Release -o "$APP.nouvelle" --nologo -v quiet

etape "Compte du service, dossiers et réglages"
id linkivi >/dev/null 2>&1 || useradd --system --home-dir /var/lib/linkivi --shell /usr/sbin/nologin linkivi
mkdir -p "$MEDIAS"
chown -R linkivi:linkivi /var/lib/linkivi
if [[ ! -f $REGLAGES ]]; then
  read -r -s -p "Mot de passe PostgreSQL du rôle linkivi : " MDP; echo
  [[ -n $MDP ]] || echec "mot de passe vide."
  cat > "$REGLAGES" <<FIN
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://127.0.0.1:${PORT}
ConnectionStrings__Linkivi=Host=localhost;Port=5432;Database=linkividb;Username=linkivi;Password=${MDP}
Media__Root=${MEDIAS}
# Fake : aucun e-mail ne part. Pour les envoyer : Email__Provider=Smtp et les lignes Email__Smtp__… ci-dessous.
Email__Provider=Fake
#Email__From=Linkivi <no-reply@exemple.ch>
#Email__Smtp__Host=
#Email__Smtp__Port=587
#Email__Smtp__UserName=
#Email__Smtp__Password=
FIN
  echo "Réglages écrits dans $REGLAGES."
else
  echo "$REGLAGES existe déjà : gardé tel quel."
fi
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
systemctl stop linkivi || true
if [[ -d $APP ]]; then
  rm -rf "$APP.precedente"
  mv "$APP" "$APP.precedente"
fi
mv "$APP.nouvelle" "$APP"
chown -R root:root "$APP"
systemctl start linkivi

etape "Vérification"
for _ in $(seq 1 60); do
  if curl -fsS "http://127.0.0.1:${PORT}/health" >/dev/null 2>&1; then
    printf '\n\033[1;32mLinkivi répond sur http://127.0.0.1:%s (version %s).\033[0m\n' "$PORT" "$(git -C "$SOURCES" log -1 --format=%h)"
    exit 0
  fi
  sleep 2
done
journalctl -u linkivi -n 40 --no-pager
echec "Linkivi ne répond pas après 2 minutes (journal ci-dessus). Version précédente : $APP.precedente."
