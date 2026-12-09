# ADR 0023 — Coquille Android TV

- **Statut** : acceptée
- **Date** : 2026-12-05
- **Décidé par** : Ludovic Prieur (« ok pour tes recommandations, tu peux coder », maquette `players-android-tv.html`, 13 décisions)

## Contexte
Le player web est le seul player (`players.md`, règles 1 et 2 ; ADR 0010). Android TV est le premier matériel visé. Un navigateur ne sait ni démarrer à l'allumage, ni rester devant, ni garder de grosses vidéos à coup sûr : sur une vraie Android TV, le POC perdait ses vidéos réseau coupé, car le cache de la WebView est limité et purgé par Android. Il faut une app autour du player, son pont avec le player, sa compilation et sa distribution.

## Décision
- **Projet** : `src/Linkivi.AndroidTv`, Kotlin, sans aucune bibliothèque (ni AndroidX), Gradle avec le wrapper du dépôt. `minSdk` 28 (Android 9), `targetSdk` celui exigé par Google Play. Identifiant `com.linkivi.player`, nom « Linkivi ». L'adresse du serveur est donnée à la compilation (`-PserverUrl`, `https://app.linkivi.duckdns.org` par défaut).
- **Une WebView** ouvre `/player`. Le player envoie `androidtv` comme type d'appareil à la demande du code et dans le signe de vie.
- **Pont natif** `window.LinkiviNative`, présent seulement dans l'app ; dans un navigateur, le player garde son cache habituel :
  - `keep(token, urlsJson)` : tous les fichiers de la version reçue ; l'app télécharge ceux qui manquent, un par un, avec l'en-tête `Authorization`, et efface les autres ;
  - `file(url)` : l'adresse locale d'un fichier gardé, ou `""` (le fichier passe alors en tête de file) ;
  - `share(url)` : la part téléchargée, de 0 à 1, ou -1 après un échec ;
  - `report(json)` : nom de l'écran, version diffusée, en ligne ou non, code des réglages, pour les réglages cachés ;
  - `forget()` : écran supprimé ou ré-appairé, tout est effacé ;
  - `shell()` : `{ "type": "androidtv", "version": "1.0" }`. Une app ne peut pas poser `window.LinkiviShell` avant les scripts de la page sans bibliothèque : le player lit donc aussi son type par le pont.
- **Fichiers locaux** : servis à la WebView sous `<serveur>/player/kept/<clé>`, interceptés par l'app avant le réseau (`shouldInterceptRequest`, et le client du service worker), y compris les requêtes par morceaux (`Range`, réponse 206) dont les vidéos ont besoin. La clé est l'empreinte SHA-256 de l'adresse du média ; les fichiers sont dans le stockage privé de l'app.
- **Contrat `player-v1` étendu, compatible** : `PlayerState.settingsCode`, le code des réglages des écrans de l'entreprise (`organisations.md`, règle 4 bis), et le type d'appareil `androidtv` dans `PairingDevice`. Un player ancien ignore le code.
- **Réglages cachés et erreur réseau** : pages HTML de l'app (`assets/`), dessinées comme la charte, dans une seconde WebView posée par-dessus le player ; navigation à la télécommande par le focus de la WebView.
- **CI** : une tâche « Android TV » compile l'APK et lance les tests unitaires Kotlin (`./gradlew testDebugUnitTest assembleRelease`) et garde l'APK 30 jours sur le SDK Android de la machine GitHub. Le pont est testé côté player (`node --test`) et par un test E2E avec un faux pont.
- **Distribution** : APK signé par une clé gardée hors du dépôt (secrets GitHub `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD`), déposé sur le serveur et servi à `/android` (`Android__Apk`). Sans clé, la CI signe en debug pour l'essai seulement.

## Options écartées
- Réécrire le player en Kotlin — deux players à tenir à jour, contraire à la règle 1.
- Garder les vidéos dans le cache de la WebView — perdues réseau coupé sur un vrai boîtier (POC).
- Lecteur vidéo natif (ExoPlayer) — une seconde façon d'afficher ; à reprendre seulement si un vrai boîtier saccade.
- Réglages cachés en vues Android natives — plus de code, et un style à refaire hors de la charte.
- Code des réglages propre à chaque appareil (POC) — trois codes possibles, personne ne sait lequel vaut.
- Google Play dès la V1 — revue « qualité TV » et fiche à préparer ; d'abord une semaine sur un vrai boîtier.

## Conséquences
- La CI gagne une tâche Android, en parallèle des autres.
- La clé de signature doit être créée une fois par l'utilisateur et gardée : sans elle, une mise à jour de l'app ne s'installe plus par-dessus (`verifications-reelles.md`).
- Mise à jour hors Google Play (2026-12-09, `players.md` règle 27 bis) : l'app demande `/android/version` (numéro écrit par la CI dans `assets/version.txt`), télécharge `/android` et l'installe par `PackageInstaller`, avec la permission `REQUEST_INSTALL_PACKAGES` ; Android demande toujours la confirmation. Google Play limite cette permission : la version Play devra s'en passer (variante de construction sans elle).
- La veille réelle (ADR 0021) est reportée jusqu'au choix du matériel.
