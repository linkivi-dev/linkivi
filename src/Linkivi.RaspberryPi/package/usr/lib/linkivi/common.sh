# shellcheck shell=bash
# Ce que partagent les scripts du player Raspberry Pi (ADR 0028) : réglages, version, profil de Chromium.

LINKIVI_CONF=/etc/linkivi/player.conf

# Une valeur de /etc/linkivi/player.conf (SERVER, USER ou MODE), écrite par le script d'installation ; vide si absente.
linkivi_conf() {
  sed -n "s/^$1=//p" "$LINKIVI_CONF" 2>/dev/null | head -n 1
}

# Remplace ou ajoute une valeur dans /etc/linkivi/player.conf.
linkivi_set_conf() {
  local key=$1 value=$2
  mkdir -p "$(dirname "$LINKIVI_CONF")"
  touch "$LINKIVI_CONF"
  if grep -q "^$key=" "$LINKIVI_CONF"; then
    sed -i "s|^$key=.*|$key=$value|" "$LINKIVI_CONF"
  else
    printf '%s=%s\n' "$key" "$value" >>"$LINKIVI_CONF"
  fi
}

linkivi_version() {
  cat /usr/share/linkivi/version 2>/dev/null || echo 0
}

# Le dossier de Linkivi chez l'utilisateur qui affiche l'écran : profil de Chromium et repère « player déjà chargé ».
linkivi_home() {
  local user home
  user=$(linkivi_conf USER)
  home=$(getent passwd "$user" | cut -d: -f6)
  printf '%s/.local/share/linkivi-player' "${home:-/nonexistent}"
}

linkivi_browser() {
  command -v chromium || command -v chromium-browser || echo chromium
}

# Une adresse de serveur acceptée : http(s), nom ou IP, port facultatif, sans chemin.
linkivi_valid_server() {
  [[ $1 =~ ^https?://[A-Za-z0-9.-]+(:[0-9]{1,5})?$ ]]
}

# Le réseau et l'adresse IP, pour l'écran « Pas de connexion » et « status ».
linkivi_network() {
  local name=""
  if command -v nmcli >/dev/null 2>&1; then
    name=$(nmcli -t -f NAME,TYPE connection show --active 2>/dev/null | grep -v ':loopback$' | head -n 1 || true)
    case "$name" in
      *:802-11-wireless) name="Wi-Fi « ${name%:*} »" ;;
      *:802-3-ethernet) name="Câble réseau" ;;
      *) name=${name%:*} ;;
    esac
  fi
  printf '%s' "$name"
}

linkivi_ip() {
  hostname -I 2>/dev/null | awk '{print $1}'
}

# Encode une valeur pour une adresse (page « Pas de connexion »).
linkivi_urlencode() {
  local LC_ALL=C text=$1 out="" c i
  for ((i = 0; i < ${#text}; i++)); do
    c=${text:i:1}
    case "$c" in
      [a-zA-Z0-9.~_-]) out+=$c ;;
      *) out+=$(printf '%%%02X' "'$c") ;;
    esac
  done
  printf '%s' "$out"
}
