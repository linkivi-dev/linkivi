# ADR 0021 — Veille des écrans

- **Statut** : acceptée
- **Date** : 2026-12-03
- **Décidé par** : Ludovic Prieur (« ok pour tes recommandations, tu peux coder », maquette `ecrans-veille.html`, 11 décisions)

## Contexte
Les écrans doivent pouvoir s'éteindre à certaines heures pour économiser l'énergie (`ecrans.md`, règles 41 à 48). L'ADR 0020 prévoyait la veille « dans la même table ou à côté ».

## Décision
- **Même table** `screens.schedules` : une colonne `kind` (`List` ou `Sleep`) ; `playlist_id` devient facultatif (vide pour une veille).
- **Agenda** : un créneau sans liste est une veille. L'agenda publié garde son format JSON ; un agenda sans veille reste identique, donc la révision des écrans ne change pas au déploiement.
- **Contrat `player-v1` étendu, compatible** : `PlayerSlot.sleep` (vrai pour une veille, ses images vides) et `PlayerState.awakeUntil` (instant UTC facultatif). Le player éteint l'image pendant un créneau de veille, sauf avant `awakeUntil` ; il espace alors ses signes de vie à 5 minutes. Un player ancien ne connaît pas `sleep` : il montre sa liste diffusée pendant la veille, comme aujourd'hui.
- **« Rallumer »** : colonne `awake_until` sur l'écran, comptée dans sa révision quand elle est remplie. Elle part tout de suite par le flux d'événements, sans « Publier ».
- **État « En veille »** calculé au serveur : agenda publié en veille maintenant (et pas rallumé), signe de vie depuis moins de 6 minutes.

## Options écartées
- Une table d'horaires d'ouverture par écran ou par zone : un second modèle de créneaux, une seconde page et des règles de priorité entre les deux.
- Estimation en kWh : refusée par l'utilisateur ; on compte les écrans en veille.
- Couper le flux d'événements en veille : « Rallumer » attendrait le prochain signe de vie (5 minutes).

## Conséquences
- Les coquilles Raspberry Pi, Android TV et Windows liront `sleep` pour éteindre vraiment l'écran (HDMI-CEC, veille du moniteur).
- L'accueil gagne un cinquième chiffre.
