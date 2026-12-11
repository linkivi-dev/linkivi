# Interface commune du back-office : écran d'attente, recherche et filtres

- **Statut** : validée le 2026-12-02
- **Plan minimum** : Essential
- **Mode** : tous (pas de mode Simple / Expert)
- **Maquettes** : `maquettes/attente-filtres-logo.html` (validée le 2026-12-02, « oui pour toutes les recommandations »)

## But
Quand le serveur ne répond plus, la personne voit un écran Linkivi calme qui reprend tout seul, jamais la page d'erreur du navigateur. Sur Médias, Listes et Écrans, on cherche et on filtre de la même façon, au même endroit.

## Règles
### Écran d'attente
1. Quand une page ouverte n'arrive plus à joindre le serveur (une mise à jour automatique échoue, ou le navigateur passe hors ligne), une boîte centrée recouvre la page : le logo dont les points flottent au-dessus des i, « Connexion au serveur perdue », le délai avant le prochain essai et « Réessayer maintenant ». La page derrière n'est plus dessinée : elle ne consomme rien.
2. Les essais sont de toutes petites requêtes (`/health`) : 2 secondes après la coupure, puis un délai qui grandit jusqu'à 15 secondes. Aucun essai tant que l'onglet est caché ; un essai tout de suite quand on y revient ou quand le réseau revient. « Réessayer maintenant » essaie tout de suite.
3. Au retour du serveur : « Reconnecté », les points retombent sur leur i, puis la page se recharge. Si la personne avait commencé à saisir dans un formulaire, la page ne se recharge pas : la boîte s'efface simplement.
4. Une page ouverte ou rechargée pendant la coupure montre le même écran d'attente à la place de la page d'erreur du navigateur. Un service worker garde pour cela la page d'attente et ses fichiers (styles, polices, script), rien d'autre : aucune donnée de l'organisation. Il ne touche pas au player, qui a le sien. Revenu, le serveur reprend la page demandée, par une simple lecture (un formulaire n'est jamais renvoyé).
5. Limites du navigateur : le service worker n'existe qu'après une première visite réussie, et seulement en https (ou sur `localhost`).

### Recherche et filtres (Médias, Listes, Écrans)
6. Les trois pages ont la même barre, au même endroit sous le titre : la recherche à gauche, le bouton « Filtres », les filtres choisis, puis le nombre de résultats à droite (« 2 sur 24 médias »).
7. « Filtres » ouvre un panneau sous le bouton (pleine largeur sur téléphone). Chaque choix s'applique au clic, sans bouton Appliquer ; le panneau reste ouvert après un choix et se ferme par un clic à côté ou Échap. Dans un groupe, un seul choix à la fois ; recliquer un choix l'enlève.
8. Le bouton « Filtres » porte le nombre de filtres choisis. Chaque filtre choisi apparaît à côté comme une étiquette avec une croix qui le retire.
9. Le dernier groupe du panneau est « Trier par ». Le tri n'est pas un filtre : il n'est ni compté ni montré en étiquette.
10. « Effacer les filtres », au pied du panneau, retire filtres et tri et garde la recherche.
11. Filtres, tri et recherche vivent dans l'adresse de la page seulement : un lien les partage, ils ne sont pas retenus d'une visite à l'autre.

Groupes de chaque page : voir la règle 6 de `medias.md`, la règle 5 de `listes.md` et la règle 8 de `ecrans.md`. Un groupe de zones n'apparaît que s'il y a plus d'une zone.

### Pastille d'utilisation (Listes, Médias)
12. Une pastille sous le nom d'une carte dit où l'élément est utilisé : verte avec un point quand il l'est, grise sinon. Verte, c'est un bouton : survolée ou prise au clavier (Tab), et d'un appui sur téléphone, elle ouvre une info-bulle sous elle, qui reste ouverte tant que la souris ou le focus est dessus. L'info-bulle a un titre, une ligne par élément (un point d'état ou une icône, le nom, un mot à droite), cinq lignes au plus puis « et N autres », et une note éventuelle. Chaque ligne est un lien. Grise, la pastille n'ouvre rien.

## Parcours
### P1 — Coupure du serveur
Page Écrans ouverte → le réseau tombe → écran d'attente → recharger la page → même écran d'attente → le réseau revient → « Reconnecté » → la page Écrans revient.

### P2 — Filtrer une page
Listes → « Filtres » → « Trier par : Nom » → « Diffusion : Sur au moins un écran » → l'étiquette apparaît → la croix la retire.

### Listes déroulantes avec aperçu
13. Chaque liste déroulante où l'on choisit une liste, un média, une composition ou une scène montre, devant chaque choix, une vignette de 48 × 30 px : la première image ou vidéo d'une liste (cadre vide si elle n'en a pas), la vignette d'un média, la composition dessinée, une scène dessinée petite avec la vignette de chaque partie. Sous le nom, une ligne grise : le nombre de contenus d'une liste (« Aucun contenu », « 1 contenu », « 4 contenus »), le type d'un média ou d'une composition fixe, le découpage d'une scène.
14. Le nom tient sur une ligne, coupé par « … » ; le nom entier s'affiche en info-bulle au survol, dans la liste comme sur le bouton. Toute liste déroulante coupe ainsi ses noms.
15. La liste ouverte fait au moins 300 px de large (plus large que son bouton s'il le faut), sans jamais dépasser l'aperçu ou la fenêtre qui la contient : elle se décale pour rester entière. Le bouton montre la vignette du choix fait ; posé sur un aperçu (fenêtre d'un écran, partie d'une scène), il garde sa forme de pilule, avec la vignette et le nom sans la ligne grise.
16. Menus concernés : partie d'une scène (Listes, Médias, Compositions), liste ou scène d'un écran, liste à programmer, liste de « Connecter un écran », « Ajouter à une liste… » d'une composition. Les menus de zones, d'écrans, de langue ou de réglages restent sans vignette.

## Cas limites et erreurs
- Serveur qui répond mais base indisponible : `/health` répond une erreur, l'écran d'attente reste.
- Valeur inconnue dans l'adresse (`?state=xyz`) : ignorée, comme si rien n'était choisi.
- Une zone supprimée choisie dans l'adresse : aucun résultat, « Aucun … ne correspond à ces filtres. »

## Droits
Aucun droit propre : chaque page filtre seulement ce que la personne voit déjà.

## Dépendances
Composant `FilterBar` et `FilterQuery` dans `Linkivi.Ui` ; chaque module construit ses groupes. « Dans une liste » de Médias passe par `IMediaUsage.UsedAsync` (contrat des médias, implémenté par les listes).

## Hors périmètre
- Plusieurs choix dans un même groupe, filtres enregistrés.
- Écran d'attente pour le player : il a sa pastille « Hors ligne » (`players.md`).

## Vérifications réelles
- Service worker et écran d'attente sur le vrai serveur en https (coupure du service, puis redémarrage).
