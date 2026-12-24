# ADR 0052 — Mettre à jour les players à distance

- **Statut** : proposée (2026-12-24) ; la maquette et ses décisions sont validées, les choix techniques ci-dessous découlent du code
- **Date** : 2026-12-24
- **Décidé par** : Ludovic Prieur (fonction, place, offres), Claude (technique)

## Contexte
Le client met à jour ses players Android et Raspberry Pi depuis Réglages (`ecrans.md`, règles 62 à 68). Un ordre non reçu en une minute est abandonné (ADR 0051), mais « un écran après l'autre » peut durer une heure. Le player du Pi n'a pas de droits d'administrateur, qu'il faut pour installer un paquet. Android demande une confirmation avant toute installation, sauf cas précis depuis Android 12.

## Décision
- **Une file à part des ordres** : table `player_updates`, une ligne par écran. L'ordre `update` (table `screen_commands`) ne part qu'au tour de l'écran. Un seul écran en chemin par entreprise ; un service regarde toutes les 5 secondes, et chaque nouvelle de l'appareil fait avancer la file tout de suite.
- **La preuve est le signe de vie** : une mise à jour est réussie quand l'appareil revient dans la version demandée ou une plus récente, jamais parce qu'il l'a dit. Ses nouvelles (`POST /updates/{id}` : téléchargement, installation, à confirmer, échec) ne servent qu'à l'avancement et aux échecs.
- **L'appareil dit ce qu'il sait faire** (`system` et `update` du signe de vie) ; le serveur ne le déduit pas du numéro d'Android.
- **Raspberry Pi** : le player écrit un fichier vide dans `/run/linkivi` ; une unité systemd `path` lance alors, en administrateur, le même script que la nuit. Le player ne choisit ni la version, ni l'adresse, ni la commande.
- **Android** : `PackageInstaller` avec `setRequireUserAction(USER_ACTION_NOT_REQUIRED)` et la permission `UPDATE_PACKAGES_WITHOUT_USER_ACTION`. Si Android veut quand même une confirmation, l'app le dit. La mise à jour de nuit n'est permise qu'après une réussite sans question sur ce même appareil.
- **Notes de version** : `Updates/releases.json`, dans le serveur, en français et en anglais. Le numéro d'une version vient de la CI, après l'écriture de la note : la première note peut donc être sans numéro (`null`) et vaut pour toute version plus récente que la dernière numérotée. Qui écrit la suivante remplit le numéro de la précédente.

## Options écartées
- Envoyer l'ordre à tous les écrans à la fois : un paquet défectueux éteindrait tout un parc.
- `sudo` sans mot de passe pour le player du Pi : la page aurait un pied dans le compte administrateur.
- « Propriétaire de l'appareil » sur Android, qui installe tout sans question : demande de remettre chaque appareil à zéro.
- Notes de version tirées des titres de PR : écrits pour nous, pas pour les clients.

## Conséquences
- Le contrat `player-v1` s'étend sans casser les anciens players ; ceux-là apparaissent « trop anciens » et demandent une dernière mise à jour sur place (Android) ou une nuit (Raspberry Pi).
- Chaque PR qui change un player écrit sa note dans `releases.json`.
- Android peut refuser une installation sans question selon le fabricant : cela ne se vérifie que sur de vrais appareils (`verifications-reelles.md`).
