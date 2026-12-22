# Accueil du back-office

- **Statut** : validée le 2026-12-02 (« oui tu peux coder », 15 décisions de la maquette telles que recommandées)
- **Plan minimum** : Essential
- **Mode** : pas de mode Simple / Expert
- **Maquettes** : `maquettes/accueil-tableau-de-bord.html` ; premier accueil : `maquettes/accueil-premier-acces.html` (validée le 2026-12-04, « ok tu peux coder », 7 décisions)

## But
La première page après la connexion répond à deux questions : « est-ce que tout tourne ? » et « qu'est-ce que j'ai à faire ? ». Elle résume l'état des écrans, ce qui demande une action, ce que les écrans montrent et ce que l'équipe a fait récemment.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Tableau de bord avec compteurs | simplifier | quatre chiffres seulement, pas de graphique |
| Message d'accueil « Bonjour … » | abandonner | titre « Accueil » comme les autres pages (décision 15) |

## Règles
### Page
1. L'accueil (`/`) s'ouvre pour tout membre. Titre « Accueil » ; dessous, le nom de l'entreprise, la date du jour dans le fuseau de l'entreprise (« mardi 2 décembre 2026 ») et « mis à jour il y a 4 s » (décision 15). Devant le nom, l'offre de l'entreprise en pastille avec son icône, comme dans la console (Essai, Essentiel, Pro ou On premise) ; elle mène à Réglages › Offre (demande du 2026-12-19).
2. En haut à droite, trois raccourcis : « Importer des médias », « Nouvelle liste » et « Connecter un écran » (bouton principal). Ils ouvrent la fenêtre correspondante de la page Médias, Listes ou Écrans. Un Lecteur n'en a aucun (décision 12).
3. Chiffres, à faire, écrans et activité sont relus toutes les 10 secondes tant que la page est ouverte, comme la page Écrans ; « mis à jour il y a … » repart de zéro à chaque lecture (décision 14).

### Les quatre chiffres (décision 2)
4. **Écrans en ligne** : « X sur Y », avec une jauge. Un écran est en ligne s'il a donné signe de vie depuis moins de 90 secondes, qu'il montre déjà la dernière version ou qu'il soit en train de la charger (même règle que la page Écrans).
5. **Hors ligne** : le nombre d'écrans hors ligne, en rouge s'il y en a. Dessous : le nom de l'écran et depuis quand, ou les noms s'il y en a plusieurs ; « Tous les écrans répondent » en vert sinon.
6. **À publier** : le nombre d'écrans qui portent « À publier » ou sont programmés, en orange s'il y en a, avec leurs noms (ou « programmés le 24 déc. à 08:00 ») et le bouton orange « Publier » à deux niveaux tant qu'un écran attend sans être programmé ; « Les écrans montrent la dernière version » en vert sinon. « Publier » fait exactement ce que fait le bouton de la page Écrans et y mène, avec son message de confirmation (décision 8). Le bouton n'apparaît pas pour un Lecteur.
7. **Espace des médias** : la place occupée par les fichiers des médias (versions retouchées et originaux gardés compris), et dessous « 148 médias · 112 images, 36 vidéos ». La limite de l'offre n'est pas affichée ici : la jauge est sur la page Médias (`medias.md`, règle 10 quater).

7 bis. **Économie d'énergie** : le nombre d'écrans en veille en ce moment (`ecrans.md`, règle 45) et « en veille jusqu'à demain 06:30 » ; « Aucun écran en veille » sinon. Un écran en veille ne compte ni en ligne ni hors ligne. Écart à la maquette `ecrans-veille.html` : l'« Espace des médias » reste, ce chiffre s'ajoute en cinquième.

### À faire
8. La liste « À faire » montre, dans cet ordre :
   - chaque écran hors ligne : « Hall du siège ne répond plus depuis 2 h 14 », le dernier contact et la zone, bouton « Voir l'écran » (cinq au plus, puis une ligne « N autres écrans ne répondent plus » qui ouvre Écrans) ; un écran jamais connecté dit « n'a jamais été connecté » (décision 5) ;
   - chaque publication programmée qui a échoué, en rouge, avec la raison (`ecrans.md`, règle 28) ;
   - les écrans à publier, en une ligne : « 3 écrans attendent « Publier » », avec leurs noms et le bouton « Publier » (« Voir les écrans » pour un Lecteur) ;
   - chaque vidéo dont la conversion a échoué, jusqu'à ce que le média soit supprimé, bouton « Voir le média » (décision 7) ;
   - chaque publication programmée, en bleu : « 3 écrans seront publiés mercredi 24 décembre à 08:00 », les écrans et l'auteur, bouton « Modifier » (`ecrans.md`, règle 29) ;
   - le compte Canva à reconnecter (propriétaire et administrateurs seulement) : « Compte Canva à reconnecter », bouton « Reconnecter » (`applications.md`, règle 92) ;
   - le compte Google à reconnecter (propriétaire et administrateurs seulement) : « Compte Google à reconnecter », bouton « Reconnecter » (`connexions.md`, règle 19) ;
   - chaque contenu dont la période de diffusion se termine dans les 7 prochains jours (« s'arrête ce soir », « s'arrête demain », « s'arrête dans 3 jours »), puis ceux arrêtés depuis 7 jours au plus (« s'est arrêté hier », « s'est arrêté il y a 3 jours »), avec la liste qui les contient, bouton « Ouvrir la liste » (décision 6).
9. Quand rien n'est à faire, une carte verte « Tout tourne » remplace la liste : « Les 12 écrans répondent et montrent la dernière version. Rien ne s'arrête dans les 7 prochains jours. »

### En ce moment
10. Jusqu'à 6 écrans, en cartes identiques à celles de la page Écrans (même image : la première image ou vidéo de la liste publiée, pas une vraie capture, décision 3) : les hors ligne d'abord, puis les « À publier », puis les autres par nom. « Voir les N écrans » ouvre la page Écrans (décision 4). Une carte ouvre la fenêtre de l'écran.

### Activité récente
11. Le journal de l'entreprise (Réglages > Journal) note aussi : médias importés, image retouchée, média supprimé ; liste créée, modifiée, supprimée ; écran connecté ; écrans publiés ; publication programmée, modifiée, annulée, faite, échouée (décision 9 ; ADR 0016 ; `ecrans.md`, règle 30).
12. Pour ne pas inonder le journal, des imports successifs de la même personne en moins de 15 minutes font une seule ligne (« a importé 4 médias ») ; de même pour les modifications d'une même liste par la même personne, et une liste modifiée dans les 15 minutes qui suivent sa création ne donne pas de seconde ligne.
13. L'accueil montre les 6 dernières lignes d'activité sur les médias, les listes et les écrans, avec l'auteur, le moment (« il y a 12 min », « hier à 17:40 », « lundi à 09:05 ») et, pour un import ou une retouche, les miniatures des médias encore là (4 au plus). « Tout le journal » ouvre Réglages > Journal, pour le propriétaire et les administrateurs seulement (décision 10).

### Nouvelle entreprise
14. Tant qu'aucun écran n'est connecté (parmi ceux que la personne voit), l'accueil montre seulement « Pour commencer » (maquette `accueil-premier-acces.html`), sans phrase en dessous ni bouton « Masquer » : le tableau de bord le remplace dès le premier écran connecté.
   - **Bandeau** : « Pour commencer · 1 sur 3 », un titre selon le nombre d'étapes faites (« Votre premier écran en trois étapes », « Plus que deux étapes », « Plus qu'une étape »), une phrase pour l'étape en cours et une jauge en trois segments, verts une fois faits.
   - **Aperçu de l'écran**, à droite (dessous sur téléphone) : l'écran d'attente avec le logo et « En attente d'une liste » ; dès que la première liste créée a une image ou une vidéo, la miniature de la première, avec « Votre liste « Accueil » · 3 contenus · 0:30 ».
   - **Trois cartes** côte à côte (empilées sous 1 100 px) : « Importer des médias » (2 min), « Créer une liste » (1 min), « Connecter un écran » (2 min). La première étape non faite a le bouton principal et un trait en tête ; les autres gardent leur bouton secondaire. Une étape faite est cochée en vert, « Fait », avec ce qui existe : les miniatures des 3 derniers médias et « 2 médias importés » (lien « Voir » vers Médias) ; « « Accueil » · 1 contenu · 0:10 » pour la première liste créée (lien « Ouvrir »).
   - L'étape 3 affiche l'adresse du player (`…/player`) et un bouton qui la copie ; il dit « Adresse copiée » deux secondes.
   - Un Lecteur voit les cartes sans boutons.

15. Tant que l'entreprise n'a pas d'écran, le message de confirmation propose l'étape suivante en un bouton, et reste donc jusqu'à ce qu'on le ferme (charte « Messages ») : après un import réussi sur Médias, « Étape suivante : créer une liste » (ou « connecter un écran » s'il existe déjà une liste) ; après un contenu ajouté à une liste, « Étape suivante : connecter un écran ». Rien pour un Lecteur, ni dès qu'un écran est connecté. Comme tout message, il n'est dit qu'une fois : la page rechargée ensuite (vidéo convertie…) ne le remontre pas. L'accueil, qui lit médias, listes et écrans, répond aux modules par `IGettingStarted` (`Linkivi.Ui`).

## Parcours
### P1 — Voir l'état et publier depuis l'accueil
La personne ouvre Linkivi : elle voit qu'un écran est hors ligne, que deux écrans attendent « Publier » ; elle clique « Publier » dans « À faire » et arrive sur Écrans avec « 2 écrans publiés ».
### P2 — Démarrer une entreprise
Une nouvelle entreprise voit « Votre premier écran en trois étapes » ; après un import, le message propose « Étape suivante : créer une liste » ; une fois la liste remplie, l'accueil dit « Plus qu'une étape » et montre sa première image dans l'aperçu ; après la connexion d'un écran, l'accueil montre le tableau.
### P3 — Suivre l'activité
Après un import et la création d'une liste, l'activité récente montre « a importé 2 médias » avec les miniatures et « a créé la liste … », et la page se relit d'elle-même.

## Cas limites et erreurs
- Un écran dont la zone a été supprimée compte dans la zone par défaut, comme sur la page Écrans.
- Un média importé puis supprimé n'a plus de miniature dans l'activité ; la ligne reste.
- Le compte d'un membre retiré est supprimé : sa ligne dit « Compte supprimé ».
- « Publier » refusé (liste diffusée hors des zones d'un Éditeur, ou plus rien à publier) : la page Écrans affiche la raison, comme pour son propre bouton.
- Un contenu sans période ne figure jamais dans « À faire ».
- La relecture automatique ne recharge pas la page : elle remplace le contenu de l'accueil et garde la position.

## Droits
- Tous les membres voient l'accueil. Chiffres, à faire et écrans se limitent aux écrans des zones de la personne (le propriétaire et les administrateurs voient tout).
- L'activité : tout le monde voit les lignes sur les médias et les listes ; les lignes « écran connecté » et « écrans publiés » seulement si l'un de ces écrans est dans ses zones. Les lignes sur les membres et les zones ne figurent qu'au journal complet, réservé au propriétaire et aux administrateurs.
- Un Lecteur n'a ni raccourcis ni « Publier ».

## Dépendances
- Écrans : `IScreenOverview` (état, à publier, cartes, écrans hors ligne, limité aux zones).
- Listes : `IPlaylistOverview` (nombre de listes, contenus dont la période se termine ou vient de se terminer).
- Médias : `IMediaOverview` (place occupée, nombres d'images et de vidéos, conversions échouées) ; `IMediaLibrary.FindAsync` pour les miniatures.
- Organisations : `IActivityJournal` (écrire une ligne depuis un autre module, lire l'activité récente).

## Hors périmètre
- Vraie capture de ce que montre l'écran (demande un changement des players).
- Filtrer ou rechercher dans l'activité depuis l'accueil.
- Notifications par e-mail de ce qui est à faire.

## Vérifications réelles
- Un vrai écran débranché passe hors ligne sur l'accueil en moins de 2 minutes, et revient en ligne à son retour, sans recharger la page.

## Écarts avec la maquette
- Les cartes « En ce moment » sont exactement celles de la page Écrans : leur dernière ligne dit « il y a 12 s · Navigateur web » au lieu de « Hors ligne depuis 2 h 14 » ; la durée hors ligne est dans « À faire » et le chiffre « Hors ligne ».
- La ligne « N écrans attendent « Publier » » donne les noms des écrans, pas ce qui a changé dans leurs listes.
- « Publier » de l'accueil mène à la page Écrans avec son message (« Publié sur 2 écrans. »), comme le bouton de cette page.
- L'activité ne met pas de lien sur le nom des listes : une liste supprimée depuis donnerait un lien mort.
- Premier accueil : le message « Liste « Accueil » créée. Étape suivante : connecter un écran » de la maquette vient après l'ajout d'un contenu (« Contenu ajouté… »), pas à la création : une liste vide n'a rien à diffuser.
- Premier accueil : la durée de la liste s'écrit « 0:30 », comme dans les listes, et non « 30 s ».
