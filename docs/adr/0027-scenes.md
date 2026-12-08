# ADR 0027 — Scènes : découpage de l'écran et widgets partagés

- **Statut** : acceptée (2026-12-08)
- **Date** : 2026-12-08
- **Décidé par** : Ludovic Prieur (maquette `scenes-decoupage-widgets.html`, « ok pour tes recommandations sauf : 2. Après Listes », 2026-12-08 ; visibilité : « Scène doit être visible ou masquée… ce n'est pas une apps ni un widget ») ; mise en œuvre proposée par Claude

## Contexte
Le POC découpait un écran en 2 ou 3 zones dans la fiche de l'écran. L'utilisateur veut un objet réutilisable entre l'écran et les listes, qui porte aussi des widgets partagés.

## Décision
- **Où** : les scènes vivent dans le module Écrans (schéma `screens`), à côté des écrans, des widgets et des programmations, qu'elles touchent toutes. Table `scenes` (nom, format, découpage, liste de chaque partie). Les widgets d'une scène sont des lignes de `screen_widgets` avec `scene_id` au lieu de `screen_id` (l'un des deux, jamais les deux) : mêmes règles, même code.
- **Écran** : `scene_id` à côté de `playlist_id` (l'un ou l'autre). Une programmation a le genre `Scene` et `scene_id`. Le créneau de l'agenda publié garde `scene`.
- **Publication** : comme pour les listes, rien n'arrive à l'appareil avant « Publier ». La colonne `published_scenes` de l'écran fige, en JSON, chaque scène qu'il diffuse ou programme : découpage, format, listes des parties, widgets au format du player. La révision de l'écran compte ce texte et la révision publiée des listes des parties.
- **Contrat `player-v1`**, compatible : l'état et un créneau peuvent porter `parts` (de 2 à 3 parties : `weight` 1 ou 2, `images`) et `split` (« columns » ou « rows ») ; `images` reste la liste de la partie 1, ce qu'un player ancien montre en plein écran. Un créneau porte `widgets` quand ses widgets ne sont pas ceux de l'état (une scène programmée sur un écran qui diffuse une liste, ou l'inverse).
- **Player web** : chaque partie est une petite scène du player avec sa propre boucle ; la séparation est le fond noir, 4 px pour un petit côté de 1080 px. Les vidéos des parties 2 et 3 sont muettes.
- **Visibilité** : `SceneVisibility` = au moins un widget activé, ou une application « qui a besoin des scènes » activée (`IInstalledApplications.NeedScenes`, aujourd'hui `screen-split`). « Découpage d'écran » est la première application **à installer** : table `playlists.installed_applications` (une ligne = installée) ; une fois installée, elle se désactive comme les autres par `disabled_applications`. Les six applications standard n'ont pas de ligne d'installation.
- **Refus croisés** : le module Listes demande aux modules qui le veulent (`IApplicationGuard`, contrat Listes) si une application peut être désactivée ; le module Écrans refuse « Découpage d'écran » tant qu'une scène a 2 ou 3 parties.

## Conséquences
- Une liste d'une partie se publie avec les écrans, comme une liste programmée.
- Une application future qui a besoin des scènes s'ajoute à `NeedScenes`.
- La programmation d'une scène et celle d'une liste partagent le même rang (la plus haute gagne).
