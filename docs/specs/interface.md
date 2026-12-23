# Interface commune du back-office : écran d'attente, recherche et filtres, dossiers

- **Statut** : validée le 2026-12-02
- **Plan minimum** : Essential
- **Mode** : tous (pas de mode Simple / Expert)
- **Maquettes** : `maquettes/animations-boutons.html` (animation des actions, validée le 2026-12-23) ; `maquettes/attente-filtres-logo.html` (validée le 2026-12-02, « oui pour toutes les recommandations ») ; maquette des dossiers et zones, publiée en artifact (https://claude.ai/artifact/DQ2BEaJi5vDTnMzvxMesnF), 18 recommandations acceptées le 2026-12-11

## But
Quand le serveur ne répond plus, la personne voit un écran Linkivi calme qui reprend tout seul, jamais la page d'erreur du navigateur. Sur Médias, Listes et Écrans, on cherche et on filtre de la même façon, au même endroit. Médias, Compositions, Listes et Scènes se rangent en dossiers, sans alourdir les pages ; Écrans se range par zones.

## Règles
### Écran d'attente
1. Quand une page ouverte n'arrive plus à joindre le serveur (une mise à jour automatique échoue, ou le navigateur passe hors ligne), une boîte centrée recouvre la page : le logo dont les points flottent au-dessus des i, « Connexion au serveur perdue », le délai avant le prochain essai et « Réessayer maintenant ». La page derrière n'est plus dessinée : elle ne consomme rien.
2. Les essais sont de toutes petites requêtes (`/health`) : 2 secondes après la coupure, puis un délai qui grandit jusqu'à 15 secondes. Aucun essai tant que l'onglet est caché ; un essai tout de suite quand on y revient ou quand le réseau revient. « Réessayer maintenant » essaie tout de suite.
3. Au retour du serveur : « Reconnecté », les points retombent sur leur i, puis la page se recharge. Si la personne avait commencé à saisir dans un formulaire, la page ne se recharge pas : la boîte s'efface simplement.
4. Une page ouverte ou rechargée pendant la coupure montre le même écran d'attente à la place de la page d'erreur du navigateur. Un service worker garde pour cela la page d'attente et ses fichiers (styles, polices, script), rien d'autre : aucune donnée de l'organisation. Quand un proxy répond par une erreur (502, 503, 504) à la place du serveur arrêté, la page et ses fichiers viennent aussi de ce qu'il garde, jamais de la page d'erreur du proxy. Il ne touche pas au player, qui a le sien. Revenu, le serveur reprend la page demandée, par une simple lecture (un formulaire n'est jamais renvoyé).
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

### P3 — Créer un dossier en glissant (Médias)
Médias → glisser « Neige » sur « Sapin » 0,5 s → « Créer un dossier » → lâcher → nommer « Campagne hiver » → glisser « Façade » sur le dossier → ouvrir le dossier → glisser « Façade » sur « Médias » → chercher « e » à la racine : la ligne grise dit « Campagne hiver ».

### P4 — Ranger une sélection
Médias → flèche du bouton → « Nouveau dossier » « Siège » → cocher deux médias → « Ranger dans… » → « Siège ».

### P5 — Supprimer un dossier et annuler
Dans « Siège » → ⋯ → « Supprimer le dossier… » → le contenu revient dans Médias → « Annuler » → le dossier revient avec ses médias.

### P6 — Listes, Compositions, Scènes
Listes → « Nouveau dossier » « Hall » → une liste → Plus → « Déplacer vers… » → « Hall » → dans « Hall », « Nouvelle liste » y reste. Compositions → dossier « Campagnes » → « Nouvelle composition » dedans y reste ; la fenêtre d'ajout d'une liste montre le dossier. Scènes → fenêtre d'une scène → « Déplacer vers… » → « Nouveau dossier ». « Ajouter à une liste… » montre « Hall » en titre gris.

### P7 — Zones d'Écrans
Écrans → flèche de « Connecter un écran » → « Nouvelle zone » « Siège » → glisser « Hall 1 » sur « Siège » → « Annuler » → replier « Défaut » → recharger : toujours repliée.

### P8 — Suivre une action
Réglages › Zones → « Renommer » → la carte « Enregistrement… » → la coche « Zone enregistrée. » au centre, le même message en haut, la ligne en vert pâle → la carte s'efface seule.

### P9 — Une action refusée
Connecter un serveur Immich qui ne répond pas → « Tester » → la croix rouge et la raison → « Fermer » → l'adresse saisie est toujours là. Une zone au nom déjà pris, ou un nom vidé juste après un enregistrement réussi : l'erreur sous le champ, sans carte ni ancien message vert.

### Listes déroulantes avec aperçu
13. Chaque liste déroulante où l'on choisit une liste, un média, une composition ou une scène montre, devant chaque choix, une vignette de 48 × 30 px : la première image ou vidéo d'une liste (cadre vide si elle n'en a pas), la vignette d'un média, la composition dessinée, une scène dessinée petite avec la vignette de chaque partie. Sous le nom, une ligne grise : le nombre de contenus d'une liste (« Aucun contenu », « 1 contenu », « 4 contenus »), le type d'un média ou d'une composition fixe, le découpage d'une scène.
14. Le nom tient sur une ligne, coupé par « … » ; le nom entier s'affiche en info-bulle au survol, dans la liste comme sur le bouton. Toute liste déroulante coupe ainsi ses noms.
15. La liste ouverte fait au moins 300 px de large (plus large que son bouton s'il le faut), sans jamais dépasser l'aperçu ou la fenêtre qui la contient : elle se décale pour rester entière. Le bouton montre la vignette du choix fait ; posé sur un aperçu (fenêtre d'un écran, partie d'une scène), il garde sa forme de pilule, avec la vignette et le nom sans la ligne grise.
16. Menus concernés : partie d'une scène (Listes, Médias, Compositions), liste ou scène d'un écran, liste à programmer, liste de « Connecter un écran », « Ajouter à une liste… » d'une composition. Les menus de zones, d'écrans, de langue ou de réglages restent sans vignette.

### Dossiers (Médias, Compositions, Listes, Scènes) et zones (Écrans)
17. Médias, Compositions, Listes et Scènes ont des dossiers, un seul niveau, propres à chaque page (un dossier de Médias ne contient que des médias). Les dossiers viennent en tête de la grille, triés par nom : une carte avec une mosaïque des quatre premiers éléments, le nom et le nombre d'éléments (« 12 médias »). Le compteur dit « 3 dossiers · 64 médias ». Écrans n'a pas de dossiers : les zones en tiennent lieu (règle 29).
18. Un nom de dossier compte 60 caractères au plus et ne se répète pas sur une page, majuscules comprises. Un deuxième « Nouveau dossier » devient « Nouveau dossier 2 ». Un dossier vide reste jusqu'à ce qu'on le supprime.
19. Le bouton principal de la page est coupé en deux : l'action de tous les jours reste à un clic (« Importer », « Nouvelle composition », « Nouvelle liste », « Nouvelle scène ») ; la flèche ajoute « Nouveau dossier ». Le dossier apparaît en tête, son nom sélectionné, prêt à taper ; Entrée ou un clic à côté l'enregistre, Échap le laisse tel quel.
20. Glisser un élément et le tenir 0,5 s sur un autre affiche « Créer un dossier » : lâché, un « Nouveau dossier » est créé avec les deux, son nom prêt à taper, et le message « Dossier « Nouveau dossier » créé avec 2 médias. · Annuler ». Lâché sur un dossier (« Ranger dans « X » »), l'élément y entre tout de suite. Lâché entre deux cartes, rien ne se passe.
21. Dans un dossier, le titre devient « Médias › Campagne hiver » ; « Médias » ramène à la page. Le menu ⋯ du titre propose Renommer et « Supprimer le dossier… » (rouge). Ce qu'on importe ou crée depuis un dossier y reste ; une copie (Dupliquer, retouche) suit son original.
22. « Déplacer vers… » range un élément sans glisser : dans la fenêtre d'un média, le menu « Plus » d'une liste, le menu ⋯ d'une composition, la fenêtre d'une scène. Il propose les dossiers, « Nouveau dossier » et « Aucun dossier ».
23. Pour sortir un élément, on le glisse sur « Médias » du titre ou sur la bande « Déposer ici pour sortir du dossier » qui apparaît pendant le glisser.
24. Supprimer un dossier ne supprime jamais ce qu'il contient : la fenêtre dit « Son contenu (12 médias) n'est pas supprimé : il revient dans Médias. », le bouton est rouge, le message offre « Annuler » (le dossier revient avec ce qui n'a pas été rangé ailleurs entre-temps).
25. Un dossier appartient à toute l'entreprise : chacun voit les mêmes. Propriétaire, administrateurs et éditeurs créent, renomment, rangent et suppriment ; un lecteur les voit sans rien changer. Les dossiers sont compris dans toutes les offres, Free compris.
26. À la racine, une recherche ou un filtre cherche dans tous les dossiers : les cartes de dossier disparaissent, chaque élément rangé porte une ligne grise avec son dossier. Dans un dossier, la recherche reste dans le dossier ; sans résultat, « Chercher dans tous les dossiers » élargit. Pas de groupe « Dossier » dans les filtres.
27. Une case apparaît au survol d'une carte : on en coche plusieurs, une barre en bas dit « 2 sélectionnés · Ranger dans… » et propose les dossiers, « Nouveau dossier » et « Aucun dossier ». Glisser un élément coché emporte toute la sélection. Sur tablette, un appui long (0,5 s) soulève la carte avant de la glisser ; sur téléphone, on ne glisse pas : l'appui long coche, et « Ranger dans… » ouvre les dossiers.
28. Listes déroulantes et fenêtres de choix : les éléments sans dossier viennent d'abord, puis chaque dossier sous un titre gris ; un champ de recherche apparaît dès 8 choix. Les fenêtres d'ajout d'une image, d'une vidéo, d'une composition ou d'une scène montrent les dossiers en tête : un clic ouvre le dossier, « ‹ Médiathèque » revient, ce qui est coché reste coché ; une recherche montre tout, sans dossiers.
29. Écrans : la flèche de « Connecter un écran » propose « Nouvelle zone » (propriétaire et administrateurs) : la fenêtre de création s'ouvre, et Créer comme Annuler ramènent dans Écrans. Toutes les zones de la personne sont listées, vides comprises ; glisser un écran sur le titre d'une zone l'y déplace tout de suite, avec « « Hall 1 » est maintenant dans la zone « Siège ». · Annuler », et le nombre de personnes limitées à l'ancienne zone qui ne le voient plus. Un écran entré dans une zone synchronisée passe « À publier ». Chaque zone se replie d'un clic sur son titre ; le navigateur s'en souvient. Sur téléphone, on change la zone dans la fenêtre de l'écran.
30. Chaque action sur un dossier se termine par un message en haut (créé, rangé, sorti, renommé, supprimé) ; après une création par glisser ou une suppression, il propose « Annuler » et reste jusqu'à ce qu'on le ferme.
31. Un dossier ne ressemble jamais à un élément (maquette validée le 2026-12-11, https://claude.ai/artifact/KvUprjZCFKmNKThc9TpwVQ) : les dossiers sont regroupés sous le titre « Dossiers · 7 », en tuiles basses gris bleuté (grande icône de dossier pleine, 34 px dans une case de 48 px, agrandie à la demande du 2026-12-11 ; nom, nombre d'éléments, les trois premiers éléments en petites vignettes empilées) ; les éléments restent en grandes cartes blanches sous « Médias hors dossier · 2 » (ou Compositions, Listes, Scènes). Sur téléphone, les dossiers sont des lignes avec un chevron, les cinq premiers affichés puis « Voir les 7 dossiers ». Dans les fenêtres de choix, le dossier garde sa case dans la grille, sur le même fond, avec l'icône pleine et les vignettes empilées.

### Animation d'une action
32. Un bouton qui enregistre, supprime, publie, teste, copie, ajoute, installe ou envoie montre tout de suite une carte au centre de l'écran, au premier plan : un anneau qui tourne, le dessin animé de l'action et son texte (« Enregistrement… », « Suppression… », « Publication… », « Test en cours… », « Copie… »). La page s'assombrit ; une deuxième pression n'est pas envoyée.
33. L'action finie, la nouvelle page montre la carte avec une coche verte et le message de cette page. Elle s'efface seule après 1,2 seconde et ne gêne aucun clic : aucune attente n'est ajoutée. Le message vert en haut de la page reste, avec ses règles habituelles (décision du 2026-12-23).
34. L'action refusée, la carte montre une croix rouge, dit pourquoi et reste jusqu'à « Fermer » (ou Échap). La fenêtre dessous reste ouverte avec ce qui a été saisi. Une erreur de champ (nom déjà pris, champ vide) reste sous son champ, sans carte.
35. Après 4 secondes, le texte devient « Toujours en cours… » et la carte propose « Fermer ». Fermer ou Échap retire la carte. Les travaux de plusieurs minutes gardent leur propre suivi : import de fichiers, « Copier dans la médiathèque ».
36. Pas de carte pour les petits réglages répétés (interrupteurs, ordre, durée d'une ligne, thème, langue), l'ouverture d'une fenêtre, « Annuler », la connexion et l'inscription. Une page qui ne donne aucun message, ou un résultat partiel (message orange), se termine sans coche : Linkivi n'annonce pas une réussite qu'il ne connaît pas.
37. La carte ou la ligne ajoutée, modifiée ou publiée devient vert pâle un instant (médias, compositions, listes, contenus, scènes, écrans, programmations, zones).
38. Si l'appareil demande moins d'animations, les dessins ne bougent plus ; la carte, l'anneau lent et le texte restent.

## Cas limites et erreurs
- Dossier supprimé par une autre personne pendant qu'on y range : « Ce dossier n'existe plus. », rien ne bouge.
- Élément supprimé : il disparaît de son dossier ; un dossier qui ne contenait que lui devient vide.
- Dossier supprimé : gardé un jour pour « Annuler », puis effacé.
- Serveur qui répond mais base indisponible : `/health` répond une erreur, l'écran d'attente reste.
- Valeur inconnue dans l'adresse (`?state=xyz`) : ignorée, comme si rien n'était choisi.
- Une zone supprimée choisie dans l'adresse : aucun résultat, « Aucun … ne correspond à ces filtres. »

## Droits
Recherche et filtres : aucun droit propre, chaque page filtre seulement ce que la personne voit déjà. Dossiers : règle 25. Zones : « Nouvelle zone » pour le propriétaire et les administrateurs ; déplacer un écran pour qui peut le modifier et voit les deux zones.

## Dépendances
Dossiers : module `Linkivi.Folders` (ADR 0032), contrat `IFolders` ; chaque page croise ses propres éléments avec les dossiers. Zones : `IOrganizationDirectory.LosingAsync` compte les personnes qui ne verront plus l'écran.
Composant `ActionShow` dans `Linkivi.Ui`, un par coquille (application et console), avec `action-show.js`. Le script lit l'action dans l'aspect du bouton (corbeille, copier, envoyer, valeur `save` ou `test`) ; `data-show` la précise, `data-show="none"` la retire.
Composant `FilterBar` et `FilterQuery` dans `Linkivi.Ui` ; chaque module construit ses groupes. « Dans une liste » de Médias passe par `IMediaUsage.UsedAsync` (contrat des médias, implémenté par les listes).

## Hors périmètre
- Sous-dossiers, dossiers d'écrans, dossiers propres à une personne ou à une zone.
- Plusieurs choix dans un même groupe, filtres enregistrés.
- Écran d'attente pour le player : il a sa pastille « Hors ligne » (`players.md`).

## Vérifications réelles
- Glisser-déposer au doigt sur une vraie tablette (appui long 0,5 s) et sélection par appui long sur un vrai téléphone.
- Service worker et écran d'attente sur le vrai serveur en https (coupure du service, puis redémarrage).
