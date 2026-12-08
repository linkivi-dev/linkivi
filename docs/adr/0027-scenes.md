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
- **Visibilité** (amendement du 2026-12-08, décidé par l'utilisateur : « Je choisis la supprimer ») : Scènes est toujours visible et le découpage est inclus pour tous. L'application `screen-split`, `SceneVisibility`, `IApplicationGuard` et la table `playlists.installed_applications` (supprimée par la migration `DropInstalledApplications`) disparaissent. La règle « toute application non standard s'installe dans le Store » reste (applications.md, règle 17 ter) : son mécanisme sera recodé avec la première application concernée.
- **Partie fixe** (amendement) : colonnes `fixed1..3` (média) et `fixed_video1..3` (genre, lu à l'enregistrement : un écran lit la scène sans la médiathèque). La scène figée porte `fixed` (`id`, `video`) ; le player reçoit une seule entrée d'une heure, que la vidéo répète. Le module Écrans implémente `IMediaUsage`.
- **Scène dans une liste** (amendement) : contenu `scene` du module Listes, réglages `{ "sceneId" }`. Le module Listes lit les scènes par `ISceneCatalog` (contrat Listes, implémenté par Écrans) ; `PlaylistSummary.Scenes` dit quelles scènes le brouillon d'une liste contient, ce qui sert aux refus de boucle et à « Publier », qui fige aussi ces scènes dans `published_scenes`. Contrat `player-v1`, compatible : une entrée peut porter `scene` (`split`, `parts`), son `url` vide ; un player ancien la saute.

## Conséquences
- Une liste d'une partie se publie avec les écrans, comme une liste programmée.
- Une liste ne peut pas à la fois contenir une scène et passer dans une partie : pas de boucle possible.
- La programmation d'une scène et celle d'une liste partagent le même rang (la plus haute gagne).
