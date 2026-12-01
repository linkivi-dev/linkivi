# ADR 0014 — Une seule publication, au niveau des écrans

- **Statut** : proposée
- **Date** : 2026-12-01
- **Décidé par** : l'utilisateur pour le fonctionnement (demande du 2026-12-01 : « Il ne doit y avoir qu'une publication finale au niveau de l'écran ») ; le découpage technique ci-dessous est à valider

## Contexte
Jusqu'ici, une liste avait son bouton Publier et sa pastille (« Jamais publiée », « Modifications à publier », « Publiée »), et les réglages d'un écran prenaient effet dès l'enregistrement. L'utilisateur veut l'inverse : aucune publication sur la liste, une liste assignable dès sa création, et un seul bouton Publier, orange, dans la page Écrans, qui envoie à la fois les réglages des écrans et les listes modifiées qu'ils diffusent (règles 17 à 19 de `ecrans.md`, 6 à 9 de `listes.md`).

## Décision
- **Écran** : `screens.screens` garde à côté des réglages en cours leur version envoyée : `published_name`, `published_playlist_id`, `published_orientation`, `published_rotation`. Le player et la révision (`ScreenRevision`) ne lisent que ces colonnes. La migration les remplit avec les valeurs actuelles : aucun écran ne passe en attente à la mise en service. La zone n'a pas de version envoyée : l'appareil ne la voit pas.
- **En attente** : un écran attend quand un de ses réglages diffère de sa version envoyée, ou quand le brouillon de la liste choisie diffère de sa version publiée (`PlaylistSummary.ToPublish`). Rien n'est stocké en plus : l'état se calcule.
- **Contrats entre modules** : Listes expose `IPlaylistPublisher.PublishAsync(ids)`, qui fige le brouillon des listes données (vides comprises) ; `IPublishedPlaylists.ListAsync` rend toutes les listes, avec `Revision` (nulle si jamais envoyée) et `ToPublish`. `IPlaylistPublication` (le périmètre de publication d'une liste, demandé aux Écrans) disparaît : c'est maintenant Écrans qui vérifie le périmètre de l'Éditeur. Écrans expose `IScreenPublication.HasPendingAsync` au Host pour l'icône du menu.
- **Publier** : un seul enregistrement, dans l'ordre : vérifier le périmètre, figer les listes à envoyer, copier les réglages des écrans en attente vers leur version envoyée, puis prévenir les appareils dont la révision a changé.
- **Connexion** : un écran connecté reçoit d'emblée sa version envoyée ; une liste choisie jamais envoyée est figée à ce moment, pour que la mise en service montre tout de suite le contenu.
- **État en direct** : `GET /screens/live` rend, pour les écrans que la personne voit, l'état, le dernier contact et le résumé déjà rédigés dans sa langue ; `screens.js` le lit toutes les 10 secondes tant que la page est visible. Pas de SignalR ni de circuit Blazor interactif.

## Options écartées
- Garder Publier sur la liste en plus de celui des écrans — deux publications, ce que l'utilisateur refuse.
- Stocker un drapeau « à publier » sur l'écran — il faudrait le tenir à jour depuis le module Listes, qui ne connaît pas les écrans ; le calcul suffit.
- Un circuit Blazor interactif ou SignalR pour l'état en direct — dépendance et connexion permanente pour un affichage qui change au plus toutes les 30 secondes.

## Conséquences
- Une liste modifiée diffusée par un écran hors des zones d'un Éditeur bloque tout son Publier : il doit demander à un administrateur (comme avant sur la liste).
- La mise en page lit l'état « à publier » à chaque page : une requête de plus par page pour les personnes qui peuvent publier.
- Le contrat du player ne change pas.
