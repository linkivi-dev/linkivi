#!/usr/bin/env bash
# Les trois seules choses que Console › État du serveur peut demander au VPS : déployer le serveur, déployer les players,
# redémarrer Linkivi (ADR 0050). Installé par installer-commande.sh ; systemd le lance à chaque demande reçue sur la prise.
#   linkivi-commande                        répond à une demande : mot de passe, action et précision, une par ligne
#   linkivi-commande executer <action> <précision>    fait le travail, dans sa propre tâche : il survit au redémarrage de Linkivi
# Réponses : lancee, mot-de-passe <essais restants>, bloque <minutes>, occupe, refusee.
# Linkivi lit l'avancement dans $SUIVI, sans aucun droit d'administration.
set -euo pipefail
umask 022

SECRET=${SECRET:-/etc/linkivi-commande}      # mot-de-passe (empreinte), compte ; lisibles par root seul
SUIVI=${SUIVI:-/var/lib/linkivi-commande}    # etat.json, etape, journal.txt
SOURCES=${SOURCES:-/opt/linkivi-src}
TACHE=linkivi-commande-travail
ESSAIS=5
BLOCAGE=900

# Vrai si le mot de passe $1 est le bon. Il passe par l'entrée d'openssl : il n'apparaît pas dans la liste des programmes.
bon_mot_de_passe() {
  local garde calcule
  garde=$(< "$SECRET/mot-de-passe")
  calcule=$(printf '%s\n' "$1" | openssl passwd -6 -salt "$(cut -d'$' -f3 <<< "$garde")" -stdin)
  [[ -n $garde && $calcule == "$garde" ]]
}

demande_permise() {
  case $1 in
    serveur) [[ $2 =~ ^[0-9a-f]{40}$ ]] ;;
    players | redemarrer) [[ -z $2 ]] ;;
    *) false ;;
  esac
}

repondre() {
  local mot action precision rates=0 dernier=0 maintenant
  IFS= read -r -t 10 -n 201 mot || true
  IFS= read -r -t 10 -n 21 action || true
  IFS= read -r -t 10 -n 41 precision || true
  if ! demande_permise "$action" "$precision"; then echo refusee; return; fi
  # Un essai à la fois : des demandes en même temps ne donnent pas d'essais en plus.
  exec 9> "$SECRET/verrou"
  flock 9
  [[ ! -f $SECRET/rates ]] || read -r rates dernier < "$SECRET/rates"
  maintenant=$(date +%s)
  (( maintenant - dernier < BLOCAGE )) || rates=0
  if (( rates >= ESSAIS )); then echo "bloque $(( (BLOCAGE - maintenant + dernier + 59) / 60 ))"; return; fi
  if ! bon_mot_de_passe "$mot"; then
    rates=$((rates + 1))
    echo "$rates $maintenant" > "$SECRET/rates"
    echo "Mot de passe refusé pour « $action » ($rates sur $ESSAIS)." >&2
    if (( rates >= ESSAIS )); then echo "bloque $((BLOCAGE / 60))"; else echo "mot-de-passe $((ESSAIS - rates))"; fi
    return
  fi
  rm -f "$SECRET/rates"
  if systemctl is-active --quiet "$TACHE.service"; then echo occupe; return; fi
  # Avant de répondre : la page qui s'ouvre ne doit pas lire la fin de l'action d'avant.
  debuter
  if systemd-run --quiet --collect --unit="$TACHE" --setenv=HOME=/root "$0" executer "$action" "$precision" >&2; then
    echo lancee
  else
    noter echec "\"$(date --iso-8601=seconds)\""
    echo refusee
  fi
}

# Écrit l'état d'un coup : Linkivi ne lit jamais un fichier à moitié écrit.
noter() { # résultat, fin
  printf '{"action":"%s","debut":"%s","fin":%s,"resultat":"%s"}\n' "$action" "$debut" "$2" "$1" > "$SUIVI/etat.json.part"
  mv -f "$SUIVI/etat.json.part" "$SUIVI/etat.json"
}

debuter() {
  debut=$(date --iso-8601=seconds)
  : > "$SUIVI/etape"
  # Lisible par root et Linkivi seulement : le journal d'un déploiement n'est pas pour tout le monde.
  install -m 640 -g "${GROUPE:-linkivi}" /dev/null "$SUIVI/journal.txt"
  noter en-cours null
}

deployer_serveur() {
  echo sauvegarde > "$SUIVI/etape"
  linkivi-sauvegarde || return 1
  echo code > "$SUIVI/etape"
  export GIT_SSH_COMMAND="ssh -i /root/.ssh/linkivi_deploy -o IdentitiesOnly=yes"
  git -C "$SOURCES" fetch --quiet origin main || return 1
  # Seulement une version de main, et jamais plus ancienne que celle en place.
  git -C "$SOURCES" merge-base --is-ancestor "$precision" FETCH_HEAD || { echo "$precision n'est pas dans main."; return 1; }
  git -C "$SOURCES" merge-base --is-ancestor HEAD "$precision" || { echo "$precision est plus ancienne que la version en place."; return 1; }
  git -C "$SOURCES" checkout --quiet --force -B main "$precision" || return 1
  DEBIAN_FRONTEND=noninteractive COMMIT=$precision ETAPE="$SUIVI/etape" bash "$SOURCES/scripts/deployer.sh"
}

deployer_players() {
  echo players > "$SUIVI/etape"
  SUDO_USER=$(< "$SECRET/compte") bash "$SOURCES/scripts/deployer-players.sh"
}

redemarrer() {
  echo redemarrage > "$SUIVI/etape"
  systemctl restart linkivi || return 1
  echo verification > "$SUIVI/etape"
  local fin=$((SECONDS + 120))
  while (( SECONDS < fin )); do
    ! curl -fsS --max-time 5 http://127.0.0.1:6001/health > /dev/null 2>&1 || return 0
    sleep 2
  done
  journalctl -u linkivi -n 40 --no-pager
  return 1
}

executer() {
  local code=0 resultat
  action=$1 precision=$2
  demande_permise "$action" "$precision"
  # Un arrêt au milieu (serveur redémarré, tâche tuée) ne doit pas laisser « en cours » pour toujours.
  trap 'noter echec "\"$(date --iso-8601=seconds)\""; exit 1' TERM INT
  debuter
  case $action in
    serveur) deployer_serveur ;;
    players) deployer_players ;;
    redemarrer) redemarrer ;;
  esac >> "$SUIVI/journal.txt" 2>&1 || code=$?
  case $code in
    0) resultat=reussi ;;
    3) resultat=version-remise ;;
    4) resultat=base-changee ;;
    *) resultat=echec ;;
  esac
  noter "$resultat" "\"$(date --iso-8601=seconds)\""
}

if [[ ${1:-} == executer ]]; then executer "$2" "${3:-}"; else repondre; fi
