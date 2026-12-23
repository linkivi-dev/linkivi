# Écrans, appairage, murs, état en ligne

- **Statut** : validée le 2026-11-30 (tranche verticale)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert
- **Maquettes** : `maquettes/ecrans-player.html` (validée le 2026-12-01), `maquettes/ecrans-publication-programmee.html` (validée le 2026-12-03)

## But
Relier un appareil à l'organisation en quelques secondes, savoir à tout moment si chaque écran diffuse bien la dernière version, et régler son format.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Appairage par code à 6 chiffres affiché par le player, saisi dans le back-office | garder | Cœur de la tranche verticale n° 1. Le code identifie l'organisation. |
| Jeton d'écran stocké sur l'appareil après l'appairage | garder |  |
| Assistant « Connecter un écran » en 4 étapes (code, nom, liste, format) | simplifier | Trois étapes : code, nom et zone, liste diffusée. |
| Associer un nouveau code à un écran existant (changer d'appareil) | garder | Jamais essayé dans le POC. |
| États En ligne / Mise à jour / Hors ligne (90 s sans signe de vie) | garder |  |
| Révision attendue = liste publiée + format + fuseau + réglages ; tout changement réveille l'écran | garder |  |
| Format : matériel (libellé), orientation, résolution ; changement à chaud | garder |  |
| Résolution réelle remontée par l'appareil | garder |  |
| Carte écran (aperçu, liste diffusée, état, dernier contact) | simplifier | Partir de la dernière version allégée ; une seule carte. |
| Page Écrans : en ligne et hors ligne séparés, filtre, recherche | garder |  |
| Vue arborescence aire › zone › écran | abandonner | Hors V1 ; pas d'aires en V1. |
| Dossiers d'écrans | abandonner | Les zones suffisent à ranger (confirmé le 2026-12-11) : on glisse un écran sur le titre d'une zone, les zones se replient (`interface.md`, règle 29). |
| Écran découpé en 2 ou 3 zones, une liste par zone | abandonner | Hors V1, premier candidat au retour. |
| Murs d'écrans (grille, identification, réorganiser, dissoudre) | abandonner | Hors V1 (plan Pro). |
| Lecture synchronisée entre écrans d'une zone | abandonner | Hors V1 ; le principe (position déduite de l'heure du serveur) est à conserver pour plus tard. |
| Commandes à distance : pause, recharger, redémarrer, éteindre l'écran, aperçu du direct | simplifier | Reprises le 2026-12-23 (règles 52 à 61, offre Pro) : redémarrer le player, veille et réveil, « Forcer publier », aperçu d'une image à la fois. Pause et arrêt complet de l'appareil abandonnés. |
| Batterie et santé de l'appareil | abandonner | Hors V1. |
| Écran ajouté chez un abonné : prorata payé avant l'appairage | simplifier | Délégué à Stripe (quantité d'écrans), voir `facturation.md`. |
| Code du menu de l'écran, un par organisation, ancien code valable 24 h | simplifier | Garder un code par organisation ; voir `players.md`. |
| Écrans de test sur un PC (plusieurs écrans sur un poste) | abandonner | Hors V1 ; le player web dans un onglet suffit. |

## Décisions
Prises le 2026-12-01 avec la maquette :
1. Une seule fenêtre « Connecter un écran » : code, nom, zone et liste diffusée. La liste est facultative (« Aucune liste »). Refaite le 2026-12-03 (maquette `ecrans-connecter.html`, 9 décisions telles que recommandées, avec les retouches de l'utilisateur : rien sous l'aperçu du code, « Code » pour seul libellé, ni titres de blocs ni numéros, Format sous le code, coche verte ou croix rouge).
2. Toutes les listes sont proposées, à la connexion comme dans la fenêtre de l'écran, même vides ou jamais envoyées à un écran (demande du 2026-12-01 : une liste n'a plus de publication propre).
3. La page Écrans montre une carte par écran, groupée par zone (maquette `maquettes/ecrans-cartes-format.html`, validée le 2026-12-01, remplace la liste) : grande vignette de la première image ou vidéo de la liste diffusée, au format de l'écran, avec la pastille Paysage ou Portrait ; puis le nom, l'état, la liste diffusée, le dernier contact et l'appareil. Toutes les vignettes ont la même hauteur : un écran portrait est dessiné debout dans un cadre sombre. Hors ligne, la vignette passe en gris ; sans liste, elle montre l'écran neutre. Un clic sur la carte ouvre la fenêtre de l'écran. Pas de bascule vers une liste : la recherche par nom et les zones suffisent.
4. La fenêtre d'un écran regroupe nom, zone, liste diffusée, format et Supprimer, avec l'état, le dernier contact, l'appareil, la date de connexion et l'aperçu de la première image publiée, au format choisi.
5. « Mise à jour » est en bleu, « Hors ligne » en rouge. « Jamais connecté » s'affiche sous le nom tant que l'appareil n'a donné aucun signe de vie.
6. Écran du code : fond bleu nuit, code en deux groupes de trois chiffres, adresse du back-office dessous.
7. Écran neutre : fond sombre, logo et nom de l'écran.

## Questions ouvertes
1. Faut-il un nombre d'écrans maximum pendant l'essai ? (à trancher avec `facturation.md`, pas dans la tranche)

## Règles
Tranche verticale « Afficher une image sur un écran » (découpage dans `players.md`) : les règles 1 à 13 sont dans la PR « Écrans et player web », après la médiathèque et les listes. Les règles 15 et 16 (format) sont arrivées le 2026-12-01 ; la règle 14 vient plus tard.

### Appairage
1. Un appareil non appairé affiche un code de 6 chiffres. Le code est valable 30 minutes ; le player en demande un nouveau tout seul quand il expire. Deux codes valables ne sont jamais identiques.
2. Dans le back-office, « Connecter un écran » (maquette `ecrans-connecter.html`, validée le 2026-12-03) est une grande fenêtre : à gauche le code, le format, le nom, la zone et, si on veut, la liste diffusée ; à droite l'écran du code tant que le code n'est pas trouvé, puis ce que l'écran affichera, au format choisi. Le code se saisit dans 6 cases (3 + 3, comme sur l'écran). Le nom est obligatoire (60 caractères au plus) ; il est proposé d'après la zone : « Hall 1 », puis « Hall 2 » s'il existe déjà, et suit le changement de zone tant qu'on ne l'a pas modifié. Chaque liste est proposée avec la vignette de sa première image ou vidéo et son nombre de contenus. L'écran est créé dans l'organisation de la personne qui saisit le code : le code ne désigne aucune organisation avant d'être saisi.
3. Le code est vérifié dès le 6e chiffre, sans être utilisé : une coche verte et « Écran trouvé » avec le type d'appareil et sa taille quand l'appareil les a donnés, ou une croix rouge et « Ce code n'est pas valable. Vérifiez les 6 chiffres sur l'écran : le code change toutes les 30 minutes. » Un code faux, expiré ou déjà utilisé reçoit toujours ce même message. « Connecter » reste grisé tant que le code n'est pas trouvé. Chaque code refusé compte, qu'il soit vérifié ou envoyé : après 10 codes refusés en 10 minutes, la personne doit attendre 10 minutes.
3 bis. Le player donne avec sa demande de code son type (« navigateur » pour le player web) et la taille de son image en pixels. Si elle est plus haute que large, le format Portrait est coché tout seul (marqué « détecté ») ; on peut toujours le changer. Le format choisi est celui de l'écran dès sa connexion, sans « Publier ».
3 ter. Après « Connecter », la fenêtre confirme : « « Hall 2 » est connecté. », avec ce que l'écran affiche et son état, mis à jour en direct. « Connecter un autre écran » rouvre la fenêtre vide en gardant la zone, la liste et le format ; « Terminé » la ferme.
4. Dès que le code est accepté, l'appareil l'apprend en quelques secondes et quitte l'écran du code. Son jeton d'écran est le secret qu'il a reçu avec le code : il ne circule qu'une fois, et le serveur n'en garde qu'une empreinte.
5. L'appareil s'identifie ensuite par son jeton seul. Il ne voit que les données de son écran.

### Écrans
6. Un écran a un nom, une zone, une date d'appairage et une date de dernier contact. Le nom n'a pas besoin d'être unique.
7. État d'un écran : **En ligne** si l'appareil a donné signe de vie depuis moins de 90 secondes, **Hors ligne** sinon. Le player donne signe de vie toutes les 30 secondes.
8. La page Écrans montre les écrans que la personne voit, en cartes groupées par zone, avec l'état et le dernier contact (décision 3). Une recherche garde les écrans dont le nom contient les mots saisis. Panneau « Filtres » (`interface.md`, règles 6 à 11) : État (En ligne, Hors ligne, Jamais connecté, À publier), Zone, Format (Paysage, Portrait), Liste diffusée (Avec une liste, Sans liste) ; Trier par : Zone puis nom (par défaut, en groupes), Nom ou Dernier contact (une seule liste sans les titres de zone). Le résumé ne se met à jour tout seul que sans recherche ni filtre. L'état, le dernier contact et le résumé (« 2 écrans · 1 en ligne ») se mettent à jour tout seuls toutes les 10 secondes tant que la page est ouverte, et dès qu'on y revient (demande du 2026-12-01). Sans script, ils se mettent à jour en rechargeant la page.
9. On renomme un écran, on le change de zone, on choisit sa liste et son format dans la fenêtre de l'écran (maquette `ecrans-fenetre-refonte.html`, validée le 2026-12-08 ; elle remplace `ecrans-fenetre-ecran.html`). **La fenêtre garde la même taille, en paysage comme en portrait** : toute la largeur de la fenêtre d'aperçu, et 86 % de la hauteur de l'écran du PC, 860 px au plus. L'écran de l'aperçu se loge dans sa zone sans la dépasser, proportions gardées : un paysage prend la largeur, un portrait la hauteur. Seule la colonne des réglages défile si elle ne tient pas. Réglages à gauche, allégés, dans cet ordre : nom (compteur à côté du libellé, sans phrase d'aide), zone, puis sur une ligne le format (bouton à deux choix Paysage / Portrait) et, pour un portrait seulement, le sens en deux icônes avec infobulle. **La liste diffusée se choisit au milieu de l'aperçu**, comme dans le POC (demande du 2026-12-08) : un bouton arrondi sombre par-dessus l'écran porte son nom et ouvre la liste des listes ; masqué dans l'onglet Widgets. L'aperçu se met à jour à l'enregistrement. En portrait, « Image à l'envers ? Changez le sens. » s'affiche en haut à droite de l'aperçu, au-dessus des boutons Effet miroir et Tête en bas. L'en-tête montre l'état de l'écran et son dernier contact à côté du nom ; un bouton « Appareil » ouvre l'appareil, la date de connexion et le dernier contact. À droite, l'aperçu sans phrase sous l'image, puis la frise « Aujourd'hui sur cet écran » sur toute la largeur, fine (graduations toutes les 3 h montrées au survol, trait de l'heure actuelle), avec le lien vers la programmation, puis « Rallumer » d'un écran en veille. Sur téléphone, la fenêtre reprend sa hauteur naturelle et l'aperçu passe sous les réglages.
9 bis. L'aperçu de la fenêtre d'un écran fait défiler les contenus de sa liste diffusée tels qu'ils partiraient au prochain « Publier » (même une liste jamais publiée), chacun pendant sa durée, 6 secondes au plus : images, vidéos (sans le son, seule la vidéo montrée joue), compositions, et une vignette « Flux RSS » avec l'adresse du site pour un flux. Sans liste, l'écran neutre (demande du 2026-12-07 : l'aperçu restait noir quand la liste commençait par une vidéo ou une composition, ou n'avait jamais été publiée).
10. Supprimer un écran est définitif : son jeton ne vaut plus rien, l'appareil revient à l'écran du code à son contact suivant.

10 bis. **Remplacer l'appareil** (maquette `ecrans-remplacer-retourner.html`, validée le 2026-12-07 ; « Associer un nouveau code » du POC) : quand l'appareil d'un écran casse ou change, on saisit le code du nouvel appareil sans perdre l'écran. Le bouton « Remplacer l'appareil… » est en bas de la bulle « Appareil » de l'en-tête de la fenêtre, pour ceux qui peuvent modifier ou supprimer l'écran (pas un Lecteur). Quand l'écran est hors ligne depuis plus de 24 heures, la bulle le suggère par une ligne orange.
10 ter. La fenêtre « Remplacer l'appareil de « X » » reprend la saisie du code de « Connecter un écran » (6 cases, vérifié au 6ᵉ chiffre, refus comptés dans la même limite) ; « Remplacer » reste grisé tant que le code n'est pas trouvé. À droite, l'écran du code, puis ce que le nouvel appareil affichera (la version publiée). Si le nouvel appareil n'a pas le format de l'écran, un avertissement le dit ; le format ne change pas d'office.
10 quater. L'écran garde tout : nom, zone, format, sens, retournement, liste, programmations, widgets, veille et historique ; seuls l'appareil, la date de connexion (et qui l'a faite) et le dernier contact changent. Le nouvel appareil affiche aussitôt la version publiée, sans « Publier » ; ce qui attendait « Publier » attend toujours. L'ancien appareil est déconnecté sur-le-champ : à son contact suivant il revient à l'écran du code. Le journal note « a remplacé l'appareil de l'écran « X » ». Retour dans la fenêtre de l'écran avec le message « « X » utilise maintenant le nouvel appareil. ».

### Contenu diffusé
11. Un écran diffuse une liste de lecture, ou rien. Sans liste, l'appareil affiche un écran neutre avec le logo de Linkivi et le nom de l'écran.
12. Choisir la liste d'un écran l'enregistre, mais l'écran ne la diffuse qu'après « Publier » (règle 17). À la connexion d'un écran, en revanche, la liste choisie est diffusée tout de suite : c'est sa première mise en service.
13. **Mise à jour** : l'appareil est en ligne mais n'a pas encore confirmé la dernière version de ce qu'il doit diffuser. Il revient à **En ligne** dès qu'il l'a confirmée.

### Format de l'écran
15. Un écran est **Paysage** (par défaut) ou **Portrait**. Le choix se fait dans la fenêtre de l'écran ; l'aperçu de droite prend le format choisi tout de suite, avant même d'enregistrer. Un écran jamais connecté peut être mis en portrait d'avance.
16. Pour un écran portrait, on choisit le sens de l'image : **Tourner à droite** (par défaut) ou **Tourner à gauche**, celui qui remet l'image à l'endroit sur une télévision posée de côté. Le sens n'apparaît que pour Portrait ; il est gardé si l'écran repasse en paysage. Changer le format ou le sens attend « Publier », comme le choix de la liste (règles 12 et 17 ; rendu : règles 15 à 17 de `players.md`).

16 bis. **Retourner l'image** (maquette `ecrans-remplacer-retourner.html`, validée le 2026-12-07) : deux boutons discrets, icône seule avec infobulle, cumulables, en haut à droite de l'aperçu sur la ligne du mot « Aperçu » (déplacés le 2026-12-08 à la demande de l'utilisateur), en paysage comme en portrait : **Effet miroir** (gauche ↔ droite, pour un écran vu dans un miroir) et **Tête en bas** (haut ↕ bas, pour un écran fixé à l'envers) ; les deux ensemble font un demi-tour. L'aperçu de l'onglet Réglages se retourne aussitôt ; l'onglet Widgets montre l'image à l'endroit pour placer les widgets et masque les deux boutons. Le changement attend « Publier », comme le format et le sens (règle 17). Un nouvel écran n'est pas retourné.

### Publication (demande du 2026-12-01, ADR 0014)
17. Toute modification d'un écran (nom, liste diffusée, format, sens, retournement) et toute modification d'une liste qu'un écran diffuse attend « Publier ». Un écran dans ce cas porte la pastille orange **À publier**. Le bouton orange **Publier** de la page Écrans, à gauche de « Connecter un écran », envoie d'un coup tous les écrans en attente de la personne : leurs réglages et la dernière version des listes qu'ils diffusent. Il n'y a pas d'autre façon de publier. Changer un écran de zone ne demande pas de publication : l'appareil ne voit pas sa zone.
18. Tant que quelque chose attend, le menu Écrans porte une icône orange « À publier » (un point sur la barre du bas, sur téléphone) et le bouton Publier est visible. Ni l'un ni l'autre n'apparaît pour un Lecteur.
19. Un Éditeur ne publie que si aucune liste à envoyer n'est aussi diffusée par un écran hors de ses zones ; sinon Publier est refusé et nomme cet écran : un administrateur doit publier.

### Publication programmée (maquette validée le 2026-12-03, ADR 0017)
20. Le bouton **Publier** a deux niveaux, partout où il apparaît (page Écrans, chiffre « À publier » et ligne « À faire » de l'accueil) : un clic sur « Publier » publie tout de suite, comme avant ; la flèche à sa droite ouvre « Publier maintenant » et « Programmer la publication… ». Ni l'un ni l'autre pour un Lecteur. Quand une liste à publier contient un design Canva encore en préparation, « Publier » prévient d'abord et propose « Attendre » ou « Publier sans lui » (`applications.md`, règle 102).
21. « Programmer la publication… » ouvre une fenêtre avec le **jour** et l'**heure**, dans le fuseau de l'entreprise rappelé dessous, et la liste des écrans concernés : ceux qui attendent « Publier » et que la personne peut publier, sans ceux déjà programmés ni ceux dont la liste part déjà avec un écran programmé (règle 25). Une heure sautée par le passage à l'heure d'été devient la première qui existe (02:30 donne 03:00). Le moment doit être au moins 5 minutes plus tard et au plus 90 jours plus tard, à la minute près ; sinon « Choisissez un moment au moins 5 minutes plus tard. » ou « Choisissez un moment dans les 90 prochains jours. ».
22. Une liste n'a qu'une version publiée : tous les écrans de la personne qui diffusent une liste à envoyer attendent « Publier » et partent donc ensemble. Comme pour « Publier », un Éditeur est refusé si un écran hors de ses zones diffuse aussi cette liste (règle 19) ; la fenêtre le dit dès son ouverture.
23. « Programmer » ferme la fenêtre et affiche « Publication programmée {jour} à {heure} sur N écrans. ». Les écrans concernés portent une pastille bleue avec le moment (« mer. 24 déc. 08:00 ») à la place de « À publier » ; un bandeau bleu en haut de la page Écrans rappelle la publication, ses écrans et son auteur, avec « Modifier », « Publier maintenant » et « Annuler » (pas de boutons pour un Lecteur). Plusieurs programmations peuvent attendre ; un écran n'en a qu'une.
24. Ce qui part est l'état des écrans et de leurs listes **au moment voulu** : les modifications faites d'ici là partent aussi.
25. « Publier » et « Publier maintenant » du bouton laissent de côté les écrans programmés, et ceux qui diffusent une liste qu'un écran programmé diffuse aussi ; le message le dit. « Publier maintenant » du bandeau publie tout de suite la programmation, qui disparaît. Après « Publier maintenant », le message est celui de « Publier » (« Publié sur 3 écrans. »).
26. « Modifier » rouvre la fenêtre pour changer le jour et l'heure ; « Annuler » rend aux écrans leur pastille « À publier ». Modifier, avancer ou annuler : l'auteur, le propriétaire, les administrateurs, ou un Éditeur dont les zones contiennent tous les écrans de la programmation.
27. Au moment voulu, le serveur publie comme « Publier », avec les droits qu'a l'auteur à ce moment-là, dans la minute qui suit. Les écrans hors ligne reçoivent la nouvelle version à leur retour. Un serveur arrêté à l'heure dite rattrape la publication à son redémarrage.
28. Tout ou rien : si l'auteur ne peut plus publier un des écrans (compte supprimé ou désactivé, devenu Lecteur, zones changées, liste partagée hors de ses zones), rien n'est publié ; les écrans retrouvent « À publier » et l'accueil montre une ligne rouge « La publication programmée de {heure} n'a pas pu se faire » avec la raison, jusqu'à ce qu'un de ses écrans soit publié. L'échec est noté au journal au nom de l'auteur, même si son compte a été supprimé.
29. L'accueil compte les écrans programmés dans « À publier » (« programmés le 24 déc. à 08:00 ») ; « À faire » a une ligne bleue par programmation (« 3 écrans seront publiés mercredi 24 décembre à 08:00 », les écrans, l'auteur, « Modifier »).
30. Le journal note : publication programmée, modifiée, annulée, faite (« a publié 3 écrans (programmé) ») et échouée.

### Programmation des listes (maquette `ecrans-programmation-listes.html` validée le 2026-12-03, 10 décisions telles que recommandées, ADR 0020)
31. La **liste diffusée** d'un écran est ce qu'il montre « le reste du temps ». Une **programmation** remplace cette liste par une autre sur certains écrans, certains jours, à certaines heures, pendant une période ; quand elle ne s'applique pas, l'écran revient seul à sa liste. Un écran sans liste diffusée revient à l'écran neutre.
32. Une programmation a cinq réglages, chacun avec un choix « tout » par défaut : **Liste** (obligatoire) ; **Sur** : tous les écrans, des zones (une zone suit ses écrans, y compris ceux ajoutés plus tard) ou des écrans ; **Jours** : les sept jours, ou certains jours (au moins un) ; **Heures** : toute la journée ou de… à…, à la minute ; une fin plus tôt que le début passe minuit (20:00 à 07:00 : le soir des jours choisis et le matin du lendemain) ; début et fin égaux sont refusés ; **Période** : sans fin ou du… au… (les deux inclus, la fin pas avant le début), qui compte au jour où le créneau commence. Les heures sont celles du fuseau de l'entreprise.
33. La page **Programmation** (menu Diffusion, sous Écrans) montre la semaine d'un écran choisi (le premier écran que la personne voit, par défaut) : sa liste diffusée en hachures, les programmations en blocs de couleur (une couleur par programmation), l'heure actuelle en rouge. Dessous, toutes les programmations que la personne voit, de la plus prioritaire à la moins prioritaire : couleur, liste, jours et heures en clair, période, écrans visés, un interrupteur **En pause** et un menu (Modifier, Monter, Descendre, Supprimer). Sans programmation : un état vide qui explique et « Programmer une liste ». Sur téléphone, la semaine devient un agenda de trois jours (aujourd'hui, demain, après-demain).
34. Chevauchement : quand deux programmations visent le même écran au même moment, la plus haute dans la liste passe ; une nouvelle programmation se place en haut. La ligne de la moins prioritaire le dit (« Chevauche « Message du lundi », qui passe avant. »), et le message de confirmation aussi. On ne mélange jamais deux listes.
35. « Programmer une liste » ouvre une fenêtre : réglages à gauche, à droite la semaine d'un écran visé (les autres programmations comprises) et une phrase qui redit le choix en clair. « Programmer » enregistre et affiche « Programmation enregistrée. Publiez pour l'envoyer aux écrans. ». « Modifier » rouvre la même fenêtre.
35 bis. Fenêtre allégée (maquette `programmation-allegee.html` validée le 2026-12-08, 8 décisions telles que recommandées). Elle a la même taille fixe que la fenêtre d'un écran (jusqu'à 1320 × 860, 86 % de la hauteur) ; seule la colonne de réglages défile. « Que faire » est un bouton à deux choix avec icônes, sans phrase d'aide. « Sur » est un bouton à trois choix, puis une liste déroulante à cases (la zone de chaque écran à droite) dont les choix s'affichent en étiquettes ; une étiquette se retire d'un clic. Les sept jours sont toujours visibles en pastilles, toutes allumées par défaut, avec les raccourcis « Tous », « Lun–ven » et « Week-end ». « Toute la journée » et « Sans fin » sont des interrupteurs : les heures et les dates n'apparaissent que s'ils sont coupés ; une fin plus tôt que le début affiche l'étiquette « le lendemain ». Le pied de la fenêtre porte une seule ligne de résumé (la programmation en clair quand on la modifie, les heures de veille par semaine) ; « Publiez pour l'envoyer aux écrans » reste dans le message de confirmation. Dans la semaine, la programmation modifiée est entourée en orange et les autres sont estompées, avec une légende dessous ; quand la programmation vise plusieurs écrans, une liste choisit l'écran dont on voit la semaine (les 12 premiers par ordre alphabétique).
36. Créer, modifier, mettre en pause, reprendre, monter, descendre ou supprimer une programmation met « À publier » sur les écrans dont l'agenda change, comme changer la liste diffusée (règle 17). « Publier » envoie à l'écran tout son agenda : sa liste, ses créneaux et les listes programmées, avec le fuseau de l'entreprise ; une liste programmée modifiée attend aussi « Publier ». L'écran change de liste seul, à la minute, **même sans réseau** ; un player qui ne connaît pas les créneaux garde sa liste diffusée.
37. La carte d'un écran dit ce qui passe maintenant d'après ce qui est publié (« Offres du moment jusqu'à 14:00 », ou sa liste) et la prochaine programmation des 24 heures (« Puis Bienvenue · Hors horaires à 20:00 »). La fenêtre d'un écran garde « Liste diffusée », montre la journée en une ligne et « N programmations touchent cet écran » avec un lien vers la page Programmation de cet écran.
38. La page d'une liste a un bouton **Programmer** qui ouvre la fenêtre avec cette liste choisie (rôles qui modifient les écrans). Une liste programmée compte comme diffusée sur ses écrans (pastille « Sur N écrans », règle 17 de `listes.md`) et ne se supprime pas tant qu'une programmation active la place sur un écran (même message que pour une liste diffusée). Une liste dont la seule programmation est en pause peut être supprimée : la programmation disparaît avec elle.
39. Une programmation dont la période est finie reste en gris avec « Terminée » pendant 30 jours, sans interrupteur, puis disparaît ; elle ne compte plus dans l'agenda envoyé. Une programmation qui s'applique en ce moment sur un écran porte « En cours jusqu'à 14:00 ».
40. Droits : le propriétaire et les administrateurs programment sur tous les écrans ; un éditeur programme sur des zones ou des écrans de ses zones seulement (pas « Tous les écrans »), et ne modifie, ne met en pause, ne déplace ni ne supprime que les programmations qui ne visent que ses zones ; un lecteur voit sans rien changer. Une personne ne voit que les programmations qui touchent au moins un écran de ses zones.

### Veille des écrans (maquette `ecrans-veille.html` validée le 2026-12-03, 11 décisions telles que recommandées, ADR 0021)
41. Une programmation peut **mettre en veille** au lieu d'afficher une liste. La fenêtre « Programmer » commence par « Que faire » : **Afficher une liste** ou **Mettre en veille** ; le reste ne change pas (Sur, Jours, Heures, Période, règles 32 à 36), ni l'ordre de priorité (règle 34) : une liste placée plus haut qu'une veille rallume l'écran pendant son créneau.
42. Pour la veille, la fenêtre propose trois **modèles** qui remplissent jours et heures : « Soirs et week-end » (du lundi au vendredi, de 20:00 à 06:30 le lendemain, puis une seconde programmation samedi et dimanche toute la journée), « Nuits » (tous les jours, de 22:00 à 06:00 le lendemain), « Week-end » (samedi et dimanche, toute la journée). Une phrase redit le nombre d'heures de veille par semaine et le nombre d'écrans visés. Aucune estimation d'énergie en kWh (demande du 2026-12-03).
43. La page Programmation montre la semaine de l'écran à gauche et la liste des programmations à droite, sans faire défiler ; sur téléphone, la journée de l'écran en une ligne, puis la liste. Une veille s'affiche en gris foncé avec une lune, dans la semaine, la journée et la liste ; son nom est « Veille ».
44. Pendant la veille, l'écran n'affiche rien (noir) et ne télécharge rien ; il garde le contact avec le serveur toutes les 5 minutes et reste à l'écoute de « Publier ». Il quitte la veille seul, à la minute, même sans réseau. Le player web ne peut pas éteindre un téléviseur : la fenêtre d'un écran web le dit (« Ce navigateur affiche du noir ; réglez aussi la veille du téléviseur. »). Les coquilles Raspberry Pi, Android TV et Windows éteindront vraiment l'écran (HDMI-CEC, veille du moniteur), à leur arrivée.
45. Un écran dont l'agenda publié dit « veille » maintenant et qui a donné signe de vie depuis moins de 6 minutes est **En veille** : pastille grise avec une lune, vignette noire, « En veille jusqu'à demain 06:30 ». Il n'est ni hors ligne ni dans « À faire ». Au-delà de 6 minutes sans signe de vie, il est hors ligne.
46. **Rallumer** : la fenêtre d'un écran en veille propose « Rallumer jusqu'à 22:24 » (deux heures). L'écran se rallume tout de suite, sans « Publier », et montre ce qu'il montrerait sans la veille ; la veille reprend d'elle-même à l'heure dite. La carte dit « Rallumé jusqu'à 22:24 ». Mêmes droits que pour modifier l'écran.
47. L'accueil ajoute le chiffre **Économie d'énergie** : le nombre d'écrans en veille en ce moment, et « en veille jusqu'à … » (`accueil.md`, règle 7 bis).
48. Droits : ceux de la programmation (règle 40).

### Widgets (maquette `widgets-par-ecran.html`, validée le 2026-12-04 ; `applications.md`, règles 20 à 32)
49. La fenêtre d'un écran a deux onglets à gauche : **Réglages** (nom, zone, liste, format…) et **Widgets**. L'onglet Widgets liste les widgets activés pour l'entreprise, chacun avec un interrupteur « sur cet écran », sous un bouton « Gérer les widgets » (propriétaire et administrateurs), sans phrase d'aide ; sans widget activé, il l'explique et mène à Réglages > Widgets (bouton pour le propriétaire et les administrateurs). Un clic sur un widget, dans la liste ou sur l'aperçu, le choisit : il est entouré sur l'aperçu, les places libres s'y montrent en pointillé et une barre sous l'aperçu règle son affichage, sa taille (S, M, L) ou, dans un bandeau, son alignement, et son apparence ; ce qui s'écrit (texte, étiquette) reste sous le widget, à gauche. On le **glisse** sur l'aperçu vers une place libre, ou on clique la place ; une place prise par un autre widget est rouge avec l'icône « interdit » et refuse le widget. « Copier sur d'autres écrans » enregistre la fenêtre puis ouvre le choix des écrans. Mêmes droits que pour modifier l'écran.
50. Les widgets publiés font partie de ce que l'écran montre : nom, réglages, place, taille et apparence de chacun. Ils changent avec « Publier » (règle 17) ; un widget ajouté, modifié, coupé ou supprimé rend « À publier » les écrans concernés.
51. Pendant la veille, les widgets disparaissent avec le reste ; ils reviennent avec l'écran (décision 8). L'alerte d'urgence, à son arrivée, passera aussi devant eux.

### Piloter un écran à distance (maquette `ecrans-piloter-a-distance.html`, validée le 2026-12-23 ; ADR 0051)
52. **Où** : la fenêtre d'un écran a un troisième onglet, **À distance**, après Réglages et Widgets. Le menu « … » de la carte d'un écran (Voir l'aperçu, Mettre en veille ou Réveiller, Redémarrer le player, Forcer publier) fait la même chose sans ouvrir la fenêtre ; celui d'une zone (Mettre en veille, Réveiller, Redémarrer les players, Forcer publier) agit sur tous ses écrans en ligne. L'onglet se termine par les trois dernières actions : l'heure, l'action, la personne.
53. **Mettre en veille** à la main : « Jusqu'à ce que je le réveille » (par défaut) ou « Jusqu'à demain 07:00 » (heure de l'entreprise). La veille est immédiate, sans « Publier », et passe avant toute programmation ; à son heure de fin, l'écran reprend seul ce que disent ses programmations. La carte et la fenêtre disent depuis quand et qui l'a demandée : « En veille depuis 13:20, par Claire Martin ». Ce qu'on publie pendant la veille est là au réveil.
54. **Réveiller** : met fin à une veille demandée à la main. Pendant une veille programmée, c'est « Rallumer » (règle 46) : deux heures, puis la programmation reprend.
55. **Ce que montre la veille**, programmée ou demandée à la main : écran noir sur Android et dans un navigateur ; sur Raspberry Pi, l'écran est vraiment éteint (`players.md`, règle 45), le Pi reste allumé et joignable.
56. **Redémarrer le player** : une dizaine de secondes d'interruption, rien n'est effacé. Dans un navigateur, la page est rechargée.
57. **Forcer publier** (bouton orange) : publie cet écran tout de suite, même s'il est à jour, et lui fait reprendre tous ses fichiers ; ses contenus continuent de passer pendant ce temps et l'onglet montre l'avancement (« Envoi à l'écran… 40 % »). Si des changements attendent « Publier », une fenêtre les énumère d'abord : ils partent avec, et elle nomme les autres écrans qui montrent une liste à envoyer, puisqu'ils la recevront aussi (règle 22). Un Éditeur est refusé dans le cas de la règle 19. Un écran qui attendait une publication programmée n'en fait plus partie.
58. **Voir l'aperçu** : à droite de l'onglet, un clic demande une image de ce que l'écran montre à cet instant, avec son heure (« Image prise à 14:02:31 ») ; « Nouvel aperçu » en demande une autre. Jamais d'image automatique ni de flux (demande du 2026-12-23 : ne pas charger le réseau). L'image est réduite sur l'appareil avant l'envoi (960 pixels au plus grand côté) et n'est pas enregistrée. Pas d'aperçu pour un navigateur, un écran en veille ou hors ligne : la fenêtre dit pourquoi.
59. **Une minute, pas plus** : une action que l'écran n'a pas reçue en une minute est abandonnée et Linkivi le dit (« pas reçue par l'écran ») ; rien ne se déclenche des heures plus tard. Une veille ou un réveil abandonné laisse l'écran comme avant. Pour « Forcer publier », la version publiée le reste (l'écran la prendra à son retour, comme avec « Publier »), seule la reprise de tous les fichiers est abandonnée. Hors ligne, les boutons sont grisés ; l'action d'une zone laisse de côté ses écrans hors ligne et le message le dit.
60. **Droits** : le propriétaire et les administrateurs sur tous les écrans, un éditeur sur ceux de ses zones ; un lecteur peut demander un aperçu, rien d'autre.
61. **Offre** : Pro, l'essai et On premise (`facturation.md`, règle 26). En Essentiel, l'onglet dit que le pilotage est réservé à Pro et les menus « … » n'apparaissent pas. « Rallumer » (règle 46) reste dans toutes les offres, et un écran mis en veille à la main avant un passage à Essentiel peut toujours être réveillé.

### Après la tranche
14. Associer un nouveau code à un écran existant (changer d'appareil) garde le nom, la zone et la liste ; l'ancien appareil revient à l'écran du code.

## Parcours
### P1 — Connecter un écran dans un navigateur
Administrateur : ouvrir `/player` dans un autre onglet → le code s'affiche → Écrans → Connecter un écran → code (coche verte, « Écran trouvé · Navigateur · 1280 × 720 »), nom « Accueil 1 », zone « Accueil » → Connecter → la fenêtre confirme « « Accueil 1 » est connecté. » → l'onglet du player quitte le code et affiche l'écran neutre → Terminé → la page Écrans montre « Accueil 1 » En ligne. Un code faux montre la croix rouge et garde « Connecter » grisé.

### P2 — Supprimer un écran
Administrateur : Écrans → menu de « Accueil 1 » → Supprimer → confirmer → l'onglet du player revient au code.

### P3 — Faire diffuser une liste
Éditeur : Écrans → « Accueil 1 » → Liste diffusée : « Bienvenue » → Enregistrer → la carte porte « À publier », le menu Écrans son icône orange → Publier → l'écran passe en Mise à jour, puis En ligne, et diffuse les images de la liste.

### P5 — Programmer une publication
Administrateur : la liste « Noël » d'« Accueil 1 » est modifiée → Écrans → flèche de Publier → Programmer la publication… → jour et heure → Programmer → « Publication programmée … sur 1 écran. », pastille bleue et bandeau → au moment voulu, l'écran reçoit la liste, la pastille et le bandeau disparaissent, l'activité dit « a publié 1 écran (programmé) ».

### P6 — Programmer une liste
Administrateur : Programmation → Programmer une liste → « Offres du moment », zone Accueil, du lundi au vendredi, de 11:30 à 14:00 → Programmer → « Programmation enregistrée… », les écrans de l'accueil portent « À publier » → Publier → le jour et l'heure venus, l'écran passe sur « Offres du moment », puis revient à sa liste à 14:00, même sans réseau.

### P7 — Mettre les écrans en veille
Administrateur : Programmation → Programmer → Mettre en veille → modèle « Nuits » → Programmer → Publier → la nuit venue, l'écran devient noir et la carte porte « En veille jusqu'à 06:00 » → Rallumer jusqu'à … → l'écran rejoue sa liste tout de suite.

### P4 — Publier une liste modifiée
Éditeur : Listes → « Bienvenue » → ajouter une image → Écrans : le bouton Publier et l'icône du menu apparaissent, « Accueil 1 » porte « À publier » → Publier → « Publié sur 1 écran. » et l'écran reçoit la nouvelle liste.

### P8 — Piloter un écran à distance
Administrateur (offre Pro) : Écrans → « Accueil 1 » → À distance → Mettre en veille → « Jusqu'à ce que je le réveille » → l'écran devient noir, la carte dit « En veille depuis 13:20, par Claire Martin » → Réveiller → l'écran rejoue sa liste → Redémarrer → l'action passe de « envoyée » à « reçue » → Forcer publier → l'avancement va jusqu'au bout → Voir l'aperçu → une image avec son heure.

## Cas limites et erreurs
- Player d'une version d'avant le pilotage : la veille et le réveil marchent (la page du player vient du serveur) ; sur Android, « Forcer publier » publie sans reprendre les fichiers déjà gardés, l'aperçu demande la nouvelle application et la fenêtre le dit, et « Redémarrer » recharge la page.
- Deux personnes demandent un aperçu en même temps : l'écran n'envoie qu'une image, montrée aux deux.
- Code saisi deux fois en même temps par deux personnes : un seul écran est créé ; l'autre personne voit « Ce code n'est pas valable ».
- Onglet du player fermé avant la fin de l'appairage : l'écran existe dans le back-office, Hors ligne ; il faudra un nouveau code (règle 14, après la tranche) ou le supprimer.
- Appareil dont l'écran a été supprimé pendant qu'il était hors ligne : à son retour, il affiche un nouveau code.
- Éditeur limité à des zones : il ne peut connecter un écran que dans une de ses zones ; il ne voit pas les autres écrans.
- Zone supprimée : ses écrans passent dans « Défaut » (règle 21 de `organisations.md`).
- Le serveur ne répond pas pendant l'affichage du code : le player affiche « Pas de connexion Internet » sous le code et réessaie.

## Droits
Propriétaire et Administrateur : tous les écrans. Éditeur : connecte, renomme, déplace entre ses zones, supprime les écrans de ses zones, choisit leur liste et publie (règle 19). Lecteur : voit les écrans de ses zones, sans rien modifier.

## Dépendances
Dépend de : `organisations`, `listes` (liste diffusée), `players` (contrat d'appairage et de révision). Expose : état des écrans aux modules `notifications`, `statistiques`, `administration`.

## Hors périmètre
- Programmation : glisser une programmation pour changer son ordre (« Monter » et « Descendre » suffisent pour commencer), luminosité de l'écran, jours fériés, allumage par le réseau (Wake-on-LAN), programmation propre à un contenu (déjà faite par la période de diffusion d'un contenu, `applications.md` règle 8).
- Publication programmée : envoyer la version à l'avance aux écrans avec une heure d'activation (un écran hors ligne à l'heure dite la reçoit à son retour) ; choisir les écrans un par un ; e-mail en cas d'échec.
- Paysage à l'envers (écran fixé tête en bas) : ajouté si un client le demande.
- Réglage « l'appareil tourne déjà l'image » et taille de l'image envoyée par l'appareil : prévus pour un mode Expert que Linkivi n'a pas (décision du 2026-12-01). Le player s'en passe : il ne tourne rien quand l'appareil envoie déjà une image portrait.
- Écran découpé
- Murs
- Lecture synchronisée
- À distance (règles 52 à 61) : éteindre complètement l'appareil, voir l'écran en continu, garder les images des aperçus, programmer un redémarrage

## Écarts avec la maquette et les specs (tranche verticale)
- Pas de langue d'organisation : le player suit la langue du navigateur, avant comme après l'appairage (règle 13 de `players.md`). Après l'appairage, il n'affiche de toute façon aucun texte (écran neutre ou images).
- Zone supprimée : l'écran s'affiche dans « Défaut » dès la suppression ; sa zone enregistrée est corrigée à sa prochaine modification.
- Les messages de confirmation (« L'écran a été enregistré. ») s'affichent en haut de la page et partent seuls après 5 secondes (8 pour une erreur) ; un message qui contient un lien ou un bouton reste jusqu'à ce qu'on le ferme. Pas de maquette pour ces retouches du 2026-12-01 : la charte les décrit.

- Veille sur téléphone : la page Programmation garde l'agenda de 3 jours (déjà codé pour les listes, veille en gris foncé) au lieu de la journée en une ligne de la maquette `ecrans-veille.html`.
- Veille : l'aperçu de la semaine dans la fenêtre « Programmer » montre les programmations enregistrées, pas encore celle qu'on est en train de régler (comme pour les listes).

## Vérifications réelles
- Veille sur un vrai téléviseur branché à un navigateur : écran noir, signe de vie toutes les 5 minutes, réveil à l'heure sans réseau, « Rallumer » immédiat
- Écran portrait sur une vraie télévision posée de côté : sens de l'image, lisibilité de la pastille et de la note de chargement
- Appairage sur un vrai boîtier Android TV
- Passage Hors ligne puis En ligne après une vraie coupure réseau
