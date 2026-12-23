# ADR 0049 — L'app Android lit elle-même les vidéos que son navigateur ne sait pas lire

- **Statut** : acceptée (2026-12-23)
- **Date** : 2026-12-23
- **Décidé par** : Ludovic Prieur

## Contexte
Sur une borne ViewSonic EP5543 (Android 14), les vidéos sont sautées, dans l'app comme dans Chromium : son moteur web ne lit très probablement pas le H.264, le format de toutes les vidéos de Linkivi. L'ADR 0023 avait écarté un lecteur natif, « à reprendre seulement si un vrai boîtier » le demande : c'est le cas.

## Décision
- **Le lecteur d'Android (`MediaPlayer`), sans bibliothèque en plus**, dessine sous la page. La WebView devient transparente là où passe la vidéo : bandeaux, widgets, fondus et fond flouté restent ceux de la page.
- **La page commande** : le pont `LinkiviNative` gagne `videoOpen`, `videoPlay`, `videoPause`, `videoSeek`, `videoVolume`, `videoPlace`, `videoClose`, `videoState` et `videoFrame`. Le player y branche une couche qui répond comme une balise `<video>` ; ordre, extraits, durée et transitions gardent un seul code.
- **Seulement si le navigateur dit ne pas lire le H.264** (`canPlayType` vide) et si l'app a ces fonctions. Ailleurs, rien ne change.
- **Seuls les fichiers gardés sur l'appareil** sont lus ainsi (`players.md`, règle 23).

## Options écartées
- Une deuxième version WebM de chaque vidéo : double la place et le temps de conversion pour tous les clients, à cause de quelques appareils.
- Un Raspberry Pi branché en HDMI : du matériel en plus sur chaque borne.
- ExoPlayer (Media3) : une dépendance pour des fichiers MP4 locaux, tous au même format, que `MediaPlayer` lit.
- Passer tous les appareils au lecteur natif : un risque pour ceux qui marchent déjà.

## Conséquences
- La vidéo d'une composition reste celle du navigateur : elle ne passe pas encore sur ces appareils.
- Un navigateur qui annonce le H.264 sans savoir le lire garde l'ancien comportement : la vidéo est sautée et « État » dit pourquoi.
- Il faut un nouvel APK et un serveur à jour ; l'un sans l'autre se comporte comme avant.
