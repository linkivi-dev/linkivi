# Guide du serveur

Comment réinstaller, mettre à jour, sauvegarder et restaurer le serveur de production de Linkivi : un VPS Debian 13, publié en `https://app.linkivi.com`.

Ce dépôt est public : aucun mot de passe, aucune clé, aucune adresse IP ne s'écrit ici. `<…>` est à remplacer.

Toutes les commandes se lancent **sur le VPS** (`ssh debian@app.linkivi.com`), sauf mention contraire. Un message « could not change directory » de PostgreSQL est sans gravité. Ce qui n'a pas pu être vérifié depuis le dépôt est listé dans [À confirmer sur le VPS](#à-confirmer-sur-le-vps).

- [En urgence](#en-urgence)
- [Ce qui tourne, et où](#ce-qui-tourne-et-où)
- [Installer un serveur neuf](#installer-un-serveur-neuf)
- [Mettre à jour](#mettre-à-jour)
- [Sauvegarder](#sauvegarder)
- [Surveiller](#surveiller)
- [Restaurer](#restaurer)
- [Dépanner](#dépanner)
- [Réglages](#réglages-etclinkivienv)

## En urgence

| Situation | Quoi faire |
|---|---|
| Le site ne répond plus | `sudo systemctl restart linkivi`, puis [Dépanner](#dépanner) |
| Le site est cassé depuis une mise à jour | [Revenir à la version précédente](#revenir-à-la-version-précédente) |
| Des données ont été effacées ou abîmées | [Restaurer la base sur le même serveur](#restaurer-la-base-sur-le-même-serveur) |
| Le VPS est perdu | [Repartir sur un serveur neuf avec une sauvegarde](#repartir-sur-un-serveur-neuf-avec-une-sauvegarde) |

## Ce qui tourne, et où

Internet → **Caddy** (HTTPS, ports 80 et 443) → **Linkivi** (service `linkivi`, `127.0.0.1:6001`) → **PostgreSQL 19** (base `linkividb`, rôle `linkiviadm`).

| Emplacement | Contenu | À sauvegarder |
|---|---|---|
| Base `linkividb` | Comptes, écrans, listes, réglages de la console, et les clés qui déchiffrent les mots de passe et jetons gardés dans la base | **Oui** |
| `/etc/linkivi.env` | Réglages du serveur, dont le mot de passe de la base | **Oui** |
| `/var/lib/linkivi/media` | Images et vidéos des clients (sauf celles parties dans le stockage objet) | **Oui** |
| `/etc/caddy/Caddyfile` | Adresses publiées | **Oui** |
| `/var/lib/linkivi/android`, `/var/lib/linkivi/raspberrypi` | Players à télécharger | Non : `deployer-players.sh` les remet |
| `/var/lib/linkivi-sauvegarde` | Date et résultat de la dernière sauvegarde, sans donnée | Non : la sauvegarde suivante le refait |
| `/opt/linkivi`, `/opt/linkivi.precedente`, `/opt/linkivi-src` | Application, version d'avant, code source | Non : `deployer.sh` les refait |
| `/root/.ssh/linkivi_deploy` | Clé qui lit le dépôt GitHub | Non : `deployer.sh` en crée une autre |

La clé de signature de l'app Android n'est pas sur le serveur, et GitHub ne la redonne jamais. L'original doit être gardé en lieu sûr : sans lui, aucune mise à jour ne s'installe par-dessus l'app déjà en place.

## Installer un serveur neuf

Pour remplacer un serveur perdu, suivre plutôt [Repartir sur un serveur neuf avec une sauvegarde](#repartir-sur-un-serveur-neuf-avec-une-sauvegarde), qui reprend ces étapes dans le bon ordre.

### 1. VPS, pare-feu et noms de domaine

- VPS **Debian 13** avec une clé SSH.
- Pare-feu de l'hébergeur : port **22** pour vos adresses seulement, ports **80** et **443** pour tous. Ne pas ouvrir 5432 (base) ni 6001 (Linkivi).
- DNS : `app`, `admin` et `player` de `linkivi.com` pointent vers l'adresse du VPS. Sans cela, Caddy n'obtient pas de certificat.

### 2. PostgreSQL, ffmpeg et Caddy

`deployer.sh` installe lui-même git, .NET 10 et Node 22. Le reste est à installer avant :

```bash
sudo apt update && sudo apt upgrade -y
sudo apt install -y ffmpeg postgresql-common
sudo /usr/share/postgresql-common/pgdg/apt.postgresql.org.sh
sudo apt install -y postgresql-19
```

Pour Caddy, copier les commandes « Debian, Ubuntu, Raspbian », version stable, de la [page officielle](https://caddyserver.com/docs/install#debian-ubuntu-raspbian).

### 3. Base vide

```bash
sudo -u postgres createuser linkiviadm
sudo -u postgres createdb --owner=linkiviadm linkividb
```

Pas de mot de passe à choisir : `deployer.sh` en crée un et l'écrit dans `/etc/linkivi.env`. Linkivi crée ses tables au démarrage.

### 4. Linkivi

```bash
cd ~
curl -fsSLO https://raw.githubusercontent.com/linkivi-dev/linkivi/main/scripts/deployer.sh
sudo install -d -m 700 /root/.ssh
sudo SUPERADMIN_EMAIL=<votre adresse> bash deployer.sh
```

Le premier passage **s'arrête exprès** en affichant une clé publique. Sur GitHub, avec le compte propriétaire du dépôt : Settings › Deploy keys › Add deploy key, coller la clé, sans cocher « Allow write access ». Relancer ensuite la même dernière ligne.

À la fin : « Linkivi répond sur http://127.0.0.1:6001 ». Le mot de passe du super-administrateur est dans `/etc/linkivi.env` ; le ranger dans le gestionnaire de mots de passe.

```bash
sudo grep SuperAdmin /etc/linkivi.env
```

### 5. Adresses et HTTPS

Contenu de `/etc/caddy/Caddyfile` :

```caddyfile
app.linkivi.com {
	encode zstd gzip
	reverse_proxy 127.0.0.1:6001
}

admin.linkivi.com {
	redir / /console
	reverse_proxy 127.0.0.1:6001
}

player.linkivi.com {
	redir https://app.linkivi.com/player
}
```

```bash
sudo caddy validate --config /etc/caddy/Caddyfile
sudo systemctl reload caddy
curl -fsS https://app.linkivi.com/health      # doit répondre Healthy
```

Caddy obtient et renouvelle les certificats seul. Il n'y a rien à régler pour les envois de 2 Go ni pour les mises à jour en direct des écrans.

### 6. Dans la console

Se connecter en super-administrateur, puis :

1. **Console › E-mails** : serveur d'envoi, « Envoyer un e-mail de test », « Enregistrer ». Sans ce réglage, aucun e-mail ne part.
2. **Console › Intégrations** : stockage des médias, Stripe, Canva, Google…
3. **Console › Offres** : prix et limites.

### 7. Players et sauvegardes

```bash
sudo apt install -y gh
gh auth login                       # sans sudo, une seule fois
sudo bash deployer-players.sh       # posé à côté de deployer.sh par celui-ci
```

Finir par la [sauvegarde de chaque nuit](#la-base-et-les-réglages-chaque-nuit).

## Mettre à jour

### Depuis la console

**Console › État du serveur › Mises à jour** : déployer le serveur, déployer les players, redémarrer Linkivi. À installer une fois ; la commande demande un mot de passe de déploiement (12 caractères au moins), à garder dans un gestionnaire de mots de passe :

```bash
sudo bash /opt/linkivi-src/scripts/installer-commande.sh
```

La relancer change le mot de passe et lève un blocage. Pour retirer les boutons : `sudo systemctl disable --now linkivi-commande.socket && sudo rm -f /run/linkivi-commande.sock`. Une demande laisse son journal dans `/var/lib/linkivi-commande/journal.txt`.

### En ligne de commande

```bash
sudo linkivi-sauvegarde             # voir « Sauvegarder »
sudo bash deployer.sh               # l'application
sudo bash deployer-players.sh       # les players Android et Raspberry Pi
```

Sans numéro, `deployer-players.sh` prend les players de la dernière version dont tous les tests sont passés. Si un player plus récent est déjà en place (mis à la main), il reste.

`deployer.sh` ne se met pas à jour lui-même. Quand il a changé dans le dépôt, après un passage :

```bash
sudo install -m 644 /opt/linkivi-src/scripts/deployer.sh ~/deployer.sh
```

Pour Debian, .NET, PostgreSQL et Caddy (Linkivi ne prend un nouveau .NET qu'en redémarrant) :

```bash
sudo apt update && sudo apt upgrade -y
sudo systemctl restart linkivi
```

### Revenir à la version précédente

`deployer.sh` la remet seul si la nouvelle ne répond pas après 2 minutes et n'a pas changé la base ; la nouvelle est alors gardée dans `/opt/linkivi.cassee`. Sinon, à la main.

À faire **avant** de relancer `deployer.sh` : chaque passage remplace la version gardée par celle en place, même si elle est cassée.

```bash
sudo systemctl stop linkivi
sudo rm -rf /opt/linkivi.cassee
sudo mv /opt/linkivi /opt/linkivi.cassee
sudo mv /opt/linkivi.precedente /opt/linkivi
sudo systemctl start linkivi
curl -fsS http://127.0.0.1:6001/health
```

La base, elle, garde les changements de la nouvelle version. Si l'ancienne ne les supporte pas (erreurs dans le journal), [restaurer la base](#restaurer-la-base-sur-le-même-serveur) avec la sauvegarde faite juste avant la mise à jour. Supprimer ensuite `/opt/linkivi.cassee`.

Pour un player : `sudo bash deployer-players.sh 1.0.<numéro>` ; les 5 dernières versions restent sur le serveur.

## Sauvegarder

Une sauvegarde complète, c'est **la base, les réglages et les médias, copiés hors du VPS**. Une copie restée sur le VPS disparaît avec lui.

### La base et les réglages, chaque nuit

À installer une fois, et à relancer si Console › État du serveur dit que le script est l'ancien. Le script garde les 14 dernières sauvegardes dans `/var/backups/linkivi`, sans arrêter Linkivi.

```bash
sudo bash /opt/linkivi-src/scripts/installer-sauvegarde.sh
```

La commande installe `linkivi-sauvegarde` et sa tâche de 02:30, puis fait une première sauvegarde. Chaque sauvegarde note sa date, sa taille et sa réussite dans `/var/lib/linkivi-sauvegarde`, sans aucune donnée : c'est ce que lit **Console › État du serveur**, qui prévient par e-mail après 26 heures sans réussite.

Vérifier de temps en temps :

```bash
ls -lh /var/backups/linkivi
systemctl list-timers linkivi-sauvegarde.timer
journalctl -u linkivi-sauvegarde -n 20
```

### Copier hors du VPS

Au moins une fois par semaine, et avant toute grosse opération. **Sur le PC**, dans PowerShell :

```powershell
mkdir D:\Sauvegardes\linkivi -Force
scp -r debian@app.linkivi.com:/var/backups/linkivi D:\Sauvegardes\linkivi\
scp -r debian@app.linkivi.com:/var/lib/linkivi/media D:\Sauvegardes\linkivi\
```

Ces fichiers contiennent les données des clients, des mots de passe et les clés qui déchiffrent la base : disque chiffré, jamais dans un dossier partagé ni dans le dépôt.

Noter ensuite la copie dans Console › État du serveur (« Noter une copie ») : la page la rappelle après 8 jours.

Cette copie est manuelle : si elle est oubliée, une panne du VPS fait perdre tout ce qui a changé depuis la dernière.

### Les médias

- **Sur le disque du VPS** : la deuxième commande `scp` ci-dessus les copie tous, à chaque fois.
- **Dans le stockage objet** (Console › Intégrations › Stockage des médias, ADR 0041) : ils ne sont plus sur le VPS. Activer les versions du conteneur chez l'hébergeur du stockage, pour récupérer un fichier effacé. Les fichiers restés sur le disque se copient toujours avec `scp`.

## Surveiller

**Console › État du serveur** montre les services, le disque, les sauvegardes et les conversions, et envoie un e-mail quand un problème commence (« Alertes » : à qui, et pour quoi). Si le VPS entier tombe, ni la page ni ses e-mails ne marchent : un service extérieur prévient à sa place.

Avec UptimeRobot (offre gratuite, un contrôle toutes les 5 minutes), créer un compte sur `https://uptimerobot.com`, puis deux surveillances :

| Adresse | Type | Prévient quand |
|---|---|---|
| `https://app.linkivi.com/health` | HTTP(s) | Linkivi, sa base, Caddy ou le VPS ne répondent plus |
| `https://app.linkivi.com/health/server` | Keyword, mot `OK`, alerte quand il n'existe pas | Un voyant est rouge dans État du serveur, même si les e-mails de Linkivi ne partent plus |

Ces adresses ne donnent aucun détail.

## Restaurer

À savoir avant :

- Tout ce qui a été fait **après** la sauvegarde est perdu : écrans connectés depuis (ils reviennent au code), listes, comptes, réglages.
- Le code en place doit être **aussi récent ou plus récent** que la sauvegarde. Linkivi met la base à niveau au démarrage, jamais l'inverse.
- **Jamais deux serveurs allumés sur la même sauvegarde** : ils enverraient les e-mails en double et se disputeraient les comptes connectés.

### Restaurer la base sur le même serveur

La base actuelle est mise de côté, pas effacée.

```bash
ls -lh /var/backups/linkivi
sudo systemctl stop linkivi
sudo -u postgres psql -c "ALTER DATABASE linkividb RENAME TO linkividb_avant"
sudo -u postgres createdb --owner=linkiviadm linkividb
sudo cat /var/backups/linkivi/base-<date>.dump | sudo -u postgres pg_restore --exit-on-error --no-owner --role=linkiviadm -d linkividb
sudo systemctl start linkivi
curl -fsS http://127.0.0.1:6001/health
```

Puis [vérifier](#vérifier-après-une-restauration). Quand tout est bon, et seulement là :

```bash
sudo -u postgres dropdb linkividb_avant
```

Pour annuler : arrêter Linkivi, `sudo -u postgres dropdb linkividb`, renommer `linkividb_avant` en `linkividb`, redémarrer.

### Restaurer les médias

**Sur le PC**, puis sur le VPS :

```powershell
scp -r D:\Sauvegardes\linkivi\media debian@app.linkivi.com:/tmp/
```

```bash
sudo cp -rn /tmp/media/. /var/lib/linkivi/media/      # -n : ne remplace aucun fichier déjà présent
sudo chown -R linkivi:linkivi /var/lib/linkivi/media
sudo rm -r /tmp/media
```

Si `/tmp` est trop petit (`df -h /tmp`), envoyer vers `/home/debian/` à la place.

### Repartir sur un serveur neuf avec une sauvegarde

1. Si l'ancien serveur tourne encore : `sudo systemctl disable --now linkivi` dessus.
2. Étapes [1](#1-vps-pare-feu-et-noms-de-domaine) et [2](#2-postgresql-ffmpeg-et-caddy) de l'installation, avec les noms de domaine vers le nouveau serveur. **Pas** l'étape 3.
3. **Sur le PC**, envoyer la sauvegarde :

   ```powershell
   scp -r D:\Sauvegardes\linkivi\linkivi debian@<nouveau serveur>:/home/debian/sauvegarde
   scp -r D:\Sauvegardes\linkivi\media debian@<nouveau serveur>:/home/debian/media
   ```

4. Remettre les réglages, la base (avec le mot de passe déjà écrit dans les réglages) et les médias :

   ```bash
   cd ~
   sudo install -m 640 sauvegarde/linkivi.env /etc/linkivi.env
   MDP=$(sudo sed -n 's/^ConnectionStrings__Linkivi=.*Password=\([^;]*\).*/\1/p' /etc/linkivi.env)
   sudo -u postgres createuser linkiviadm
   sudo -u postgres psql -c "ALTER ROLE linkiviadm WITH LOGIN PASSWORD '$MDP'"
   sudo -u postgres createdb --owner=linkiviadm linkividb
   cat sauvegarde/base-<date>.dump | sudo -u postgres pg_restore --exit-on-error --no-owner --role=linkiviadm -d linkividb
   sudo mkdir -p /var/lib/linkivi && sudo mv media /var/lib/linkivi/media
   ```

5. Étape [4](#4-linkivi), sans `SUPERADMIN_EMAIL` : `deployer.sh` garde les réglages existants et rend les médias au compte `linkivi`.
6. `sudo cp sauvegarde/Caddyfile /etc/caddy/Caddyfile`, puis les commandes de l'étape [5](#5-adresses-et-https).
7. Étape [7](#7-players-et-sauvegardes). L'étape 6 est inutile : les réglages de la console sont dans la base.
8. [Vérifier](#vérifier-après-une-restauration), puis supprimer `~/sauvegarde`.

### Vérifier après une restauration

- [ ] Se connecter avec un compte client et avec le super-administrateur.
- [ ] Une image et une vidéo s'ouvrent dans Médias.
- [ ] Un vrai écran passe « En ligne » et reçoit un « Publier ».
- [ ] Console › E-mails : l'e-mail de test arrive, sans retaper le mot de passe. S'il est redemandé, les clés de chiffrement ne sont pas les bonnes : la sauvegarde de la base est incomplète.
- [ ] Console › Intégrations : si le stockage objet a été branché après la sauvegarde, le rebrancher (même conteneur).
- [ ] Réglages › Applications : un compte Canva ou Google peut demander à être reconnecté.
- [ ] Comparer les abonnements avec le tableau de bord Stripe : ceux changés depuis la sauvegarde peuvent différer.

### S'entraîner, sans rien toucher

Une sauvegarde jamais relue n'est pas une sauvegarde. Tous les trois mois :

```bash
sudo -u postgres createdb linkivi_essai
sudo cat /var/backups/linkivi/base-<date>.dump | sudo -u postgres pg_restore --exit-on-error --no-owner -d linkivi_essai
sudo -u postgres psql -d linkivi_essai -c "SELECT (SELECT count(*) FROM organizations.organizations) AS entreprises, (SELECT count(*) FROM screens.screens) AS ecrans, (SELECT count(*) FROM media.items) AS medias"
sudo -u postgres dropdb linkivi_essai
```

## Dépanner

```bash
systemctl status linkivi caddy postgresql
curl -i http://127.0.0.1:6001/health          # Healthy : Linkivi et la base vont bien
sudo journalctl -u linkivi -n 100 --no-pager   # journal de Linkivi ; -f pour suivre en direct
sudo journalctl -u caddy -n 50 --no-pager      # certificats, adresses
df -h / && sudo du -sh /var/lib/linkivi/media /var/backups/linkivi
```

| Ce qu'on voit | Cause probable |
|---|---|
| `/health` répond sur le VPS, pas depuis Internet | Caddy arrêté, DNS ou pare-feu |
| `/health` dit « Unhealthy » | PostgreSQL arrêté, ou mot de passe différent entre la base et `/etc/linkivi.env` |
| Linkivi redémarre en boucle | Lire le journal : souvent un réglage manquant ou une mise à niveau de la base en échec |
| Aucun e-mail ne part | Console › E-mails ; vérifier que `Email__Provider=Fake` n'est pas dans `/etc/linkivi.env` |
| Imports ou conversions en échec | Disque plein, ou ffmpeg absent (`ffmpeg -version`) |
| `deployer.sh` ne lit pas le dépôt | Clé de déploiement retirée de GitHub |

## Réglages (`/etc/linkivi.env`)

Une ligne par réglage, `NOM=valeur`. Après un changement : `sudo systemctl restart linkivi`. `deployer.sh` crée ce fichier à la première installation et n'écrase jamais une valeur.

| Réglage | Rôle |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ASPNETCORE_URLS` | `http://127.0.0.1:6001` : seul Caddy atteint Linkivi |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` : Linkivi connaît l'adresse du visiteur et le HTTPS par Caddy |
| `ConnectionStrings__Linkivi` | Base, rôle et mot de passe |
| `Media__Root` | Dossier des médias |
| `Platform__PublicUrl` | Adresse publique, mise dans les liens des e-mails ; obligatoire |
| `Platform__SuperAdmin__Email`, `Platform__SuperAdmin__Password` | Compte créé au démarrage s'il n'existe pas. Changer le mot de passe ici ne change pas celui d'un compte existant : passer par « Mot de passe oublié » |
| `Android__Apk`, `RaspberryPi__Folder` | Players à télécharger, ajoutés par les scripts |
| `Platform__ContactEmail` | Facultatif : adresse d'aide montrée aux clients ; sinon celle du super-administrateur |
| `Monitoring__CertificateHosts` | Facultatif : adresses dont le certificat est surveillé, séparées par des virgules ; sinon `app.`, `admin.` et `player.` du domaine public |
| `Weather__UserAgent` | Facultatif : nom et adresse de contact donnés au service météo |

**En secours seulement**, car tout se règle dans la console et ces lignes l'emportent sur elle : `Email__From` et `Email__Smtp__Host`, `__Port`, `__UserName`, `__Password` ; `Storage__S3__Address`, `__Region`, `__Bucket`, `__AccessKey`, `__SecretKey` ; `Stripe__SecretKey` et `Stripe__WebhookSecret` ; `Canva__ClientId` et `Canva__ClientSecret` (de même pour les autres fournisseurs).

## À confirmer sur le VPS

Ce guide est tiré des scripts du dépôt et des notes du projet, sans connexion au VPS. La sauvegarde et les deux restaurations de la base ont été essayées sur un PostgreSQL 19 d'essai avec le vrai Linkivi : une session ouverte avant la sauvegarde restait valable après. Restent à vérifier :

- [ ] Le `Caddyfile` réel correspond à celui de l'étape 5 (`cat /etc/caddy/Caddyfile`), surtout pour `player.linkivi.com`.
- [ ] Les ports ouverts dans le pare-feu de l'hébergeur.
- [ ] Les lignes de `/etc/linkivi.env`, écrit à la main lors de l'installation (`sudo cut -d= -f1 /etc/linkivi.env` montre les noms sans les valeurs) ; `Email__Provider=Fake` ne doit plus y être.
- [ ] La sauvegarde de chaque nuit est installée et la copie sur le PC fonctionne (`debian` doit pouvoir lire `/var/lib/linkivi/media`).
- [ ] Une réinstallation complète sur un VPS vierge : jamais essayée d'un bout à l'autre.
