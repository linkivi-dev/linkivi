# Compositions et outil de composition

- **Statut** : validée le 2026-12-04 (maquette `compositions-editeur.html`, « oui pour tes recommandations, tu peux coder »)
- **Plan minimum** : Essential
- **Mode** : pas de mode Simple / Expert (décision de l'utilisateur)
- **Maquettes** : `maquettes/compositions-editeur.html` (validée le 2026-12-04, 10 décisions telles que recommandées), `maquettes/compositions-bibliotheque.html` (validée le 2026-12-04, 10 décisions telles que recommandées)
- **Décisions techniques** : ADR 0022

## But
Créer une affiche pour les écrans sans être graphiste et sans outil externe : un titre, une image, un QR code, et c'est prêt. L'outil prend tout l'écran du PC ; ce qu'on ajoute est à gauche, la page au centre, ce qu'on règle à droite.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Éditeur : textes, formes, flèches, images, vidéos, QR code, icônes, calques, annuler/rétablir, aimantation | garder | Rangé par la règle de place (règles 4 à 7). |
| Un seul moteur de rendu pour l'éditeur, l'aperçu et le player | garder | ADR 0022. |
| Le serveur nettoie le document (taille, types, couleurs, polices en liste fermée) et remplace les médias par leur adresse pour le player | garder | Règles 25 à 27. |
| Formats paysage, portrait, taille libre | garder | Règle 2. |
| Polices embarquées en liste fermée | garder | Cinq polices libres servies par Linkivi (règle 12). |
| Modèles, « Mes modèles », galerie par secteur | simplifier | Huit modèles génériques par usage, plus « Mes modèles » (règles 3 et 21). |
| Assistant de création en 4 étapes (écran, découpage, zone, contenu) | simplifier | Une seule fenêtre « Nouvelle composition » (règle 2). |
| Barre au-dessus de la page et menu « Plus ▾ » | simplifier | Tout est visible dans la colonne de droite (règle 6). |
| Menu « Enregistrer ▾ » | simplifier | Enregistrement automatique, « Terminé » (règle 18). |
| Dynamique : date et heure, bandeau, compte à rebours, compteur, applications, graphiques, indicateurs, salles, Home Assistant | simplifier | Onglet « Dynamique » avec Flux RSS (2026-12-05) et Météo (2026-12-11) ; le reste plus tard. |
| Données : champs reliés, listes, « Noms des champs », « Afficher si… », formats de nombres | abandonner | Plus tard. |
| « Améliorer » le texte par l'IA, forme qui clignote | abandonner | Hors V1. |
| Compositions par zone d'un écran découpé | abandonner | Suit l'écran découpé. |
| Dossiers de compositions, page « Compositions » à part | abandonner | Une composition est un contenu de sa liste (règle 1). |

## Règles

### Où vit une composition
1. Une **composition** est une affiche de l'entreprise, rangée dans la page **« Compositions »** du menu de gauche (sous Contenu, entre Médias et Listes, icône des compositions). Elle vit **hors des listes** : on la crée, la modifie et la fait évoluer sans liste. Une liste l'**utilise** comme elle utilise une image : la **même composition** peut servir dans plusieurs listes, et la modifier la change partout, sur les écrans au prochain « Publier » (décision du 2026-12-04).
1 bis. La page **Compositions** montre les compositions en cartes, comme la médiathèque : aperçu dessiné, nom, format (Paysage, Portrait, le nom d'un format de partie ou la taille), « Dans 2 listes » ou « Dans aucune liste », « Modifiée il y a … ». Recherche par nom, filtres Format (Paysage, Portrait, Parties de scène) et Utilisation, les plus récemment modifiées d'abord. Page vide : « Aucune composition pour l'instant » avec « Nouvelle composition ».
1 ter. **« Nouvelle composition »** (en haut de la page) ouvre l'outil tout de suite, sur la fenêtre « Nouvelle composition » (règle 2) ; elle n'existe qu'au premier enregistrement. Un clic sur une carte ouvre l'outil. Le menu ⋯ d'une carte propose **Modifier**, **Dupliquer** (« Copie de … », 60 caractères au plus, ouverte tout de suite), **Ajouter à une liste…** (choix de la liste, ajoutée à la fin avec la durée par défaut), **Aperçu**, **Supprimer** (rouge).
1 quater. **Supprimer** une composition utilisée demande confirmation en nommant les listes : elle en est retirée (les listes passent « À publier ») et disparaît des écrans au prochain « Publier ». Une composition dans aucune liste demande une confirmation simple.
1 quinquies. Dans une liste, l'application **« Composition »** (clic ou glisser dans la liste) ouvre une **fenêtre de choix** : « Nouvelle composition » en premier (ouvre l'outil ; la composition est ajoutée à la liste, à l'endroit choisi, à son premier enregistrement), puis les compositions de l'entreprise (recherche, Toutes / Paysage / Portrait) ; un clic choisit, « Ajouter » ou un double-clic ajoute. La durée se règle dans la liste, sur la ligne, comme pour une image : la même composition peut durer 10 s dans une liste et 20 s dans une autre.
1 sexies. La ligne d'une composition dans une liste montre son aperçu, son nom, « Composition » et les autres listes qui l'utilisent (« aussi dans « Siège » ») ; « Modifier » ou un clic sur la ligne ouvre l'outil, et « ← <liste> » y ramène. Dans l'outil, une pastille dit « Dans 2 listes : Accueil, Siège · part au prochain « Publier » » ; ouverte depuis la page Compositions, l'outil y ramène.
1 septies. Les compositions faites dans les listes avant la bibliothèque y sont reprises avec leur nom ; rien ne change sur les écrans.

### Commencer
2. Une composition neuve ouvre la fenêtre **« Nouvelle composition »** par-dessus l'outil : à gauche le **format**, Paysage (1920 × 1080) ou Portrait (1080 × 1920), déjà coché d'après les écrans qui diffusent la liste quand on part d'une liste (portrait si la plupart sont en portrait, sinon paysage), Paysage sinon, et « Autre taille… » (largeur et hauteur de 320 à 7680 px) ; à droite « Commencer par » : **« Page vide » seule sur la première ligne**, puis les modèles à partir de la ligne suivante, filtrés par rubrique (Tous, Information, Accueil, Événement, Promotion, Signalétique, Mes modèles). Un clic sur « Page vide » ou sur un modèle ferme la fenêtre et ouvre la page ; aucun bouton « Suivant ». Fermer la fenêtre (×, Annuler, Échap) garde une page vide au format choisi.
3. Un modèle se met au format choisi : ses éléments sont replacés en proportion de la page. Tout reste modifiable. Changer de format puis revenir au précédent sans rien toucher entre-temps rend la page telle qu'elle était.
2 bis. **Formats de partie** (utilisateur, 2026-12-08, maquette `compositions-format-partie.html`) : sous Paysage et Portrait, deux groupes « Partie d'une scène · paysage » et « · portrait » proposent la forme exacte d'une partie de scène : Colonne étroite (639 × 1080, la partie 1/3 de 1/3 + 2/3, qui sert aussi aux Tiers), Colonne moitié (958 × 1080), Colonne large (1277 × 1080), et les mêmes en Rangée, tournées. Les tailles tiennent compte du trait de 4 px entre les parties. Chaque format a une vignette qui montre la partie dans l'écran. Les mêmes formats sont dans les réglages de la page (règle 23). Pas de format « Bandeau » : le bas de l'écran revient aux widgets.
2 ter. **Depuis une scène** : dans la fenêtre d'une scène enregistrée, une partie sans média fixe propose « + Créer une composition » (partie vide) ou « + Ajouter une composition » (partie qui joue une liste), si l'application Composition est active. L'outil s'ouvre au format de la partie, « ← » revient à la scène. Au premier enregistrement, la composition va à la fin de la liste de la partie ; une partie vide joue une nouvelle liste « {scène} · partie {n} » qui la contient (la scène change, ses écrans passent « À publier »). Une **partie fixe** propose aussi « + Créer une composition » : la composition enregistrée devient le contenu fixe de la partie, à la place du média ou de la composition d'avant.
2 quater. **Forme différente** : deux pages ont la même forme quand leurs proportions diffèrent de 10 % au plus. Une composition de même forme remplit sa partie (bords rognés, sans bande) ; sinon elle est montrée entière avec des bandes. Une composition d'une autre forme que sa partie porte « Forme différente » dans la fenêtre de la scène (sur la partie, avec la phrase sous l'aperçu) et dans la liste (sur sa ligne, quand la liste joue dans une partie). « Créer une copie au format de la partie » ouvre l'outil sur une copie au format de la partie (éléments replacés en proportion, règle 3), nommée « {nom} ({format}) » et enregistrée aussitôt : elle remplace l'originale dans cette liste seulement ; l'originale reste dans la bibliothèque et ses autres listes.

### La règle de place
4. **En haut** : retour à la liste (« ← <nom de la liste> »), nom de la composition (modifiable sur place, 60 caractères au plus), état d'enregistrement, Annuler et Rétablir au centre, puis le menu ⋯, « Aperçu » et « Terminé » à droite.
5. **À gauche, ce qu'on ajoute**, dans un rail de cinq onglets, le dernier **Dynamique** (règle 11 bis) : **Modèles** (rubriques et vignettes ; un modèle remplace la page, Annuler revient en arrière), **Texte** (Titre 96 px, Sous-titre 56 px, Corps de texte 36 px), **Médias** (« Importer… », Images / Vidéos de la médiathèque, recherche par nom ; le média déjà sur la page choisie est cerclé), **Éléments** (formes et flèches : rectangle, rectangle arrondi, cercle, pastille, cadre, ligne, six flèches ; QR code ; icônes avec recherche et rubriques). Un clic pose l'élément au centre et le choisit ; glissé sur la page, il se pose là où on le lâche. Cliquer sur l'onglet ouvert replie le panneau pour agrandir la page.
6. **À droite, ce qu'on règle**, toujours visible, deux onglets **Réglages** et **Calques**. Rien de choisi : la **page** (format, fond, repères d'alignement). Un élément choisi : ses réglages en blocs tous ouverts, sans menu caché ; ce qui ne s'applique pas à l'élément n'apparaît pas. Plusieurs éléments choisis : aligner, répartir, écart, grille, même taille, dupliquer, supprimer.
7. **Au centre, la page**, ajustée à la place libre, sur un fond neutre. Au-dessus de l'élément choisi, une petite barre : Dupliquer, Premier plan, Arrière-plan, Verrouiller, Supprimer (rouge). En bas au centre : zoom −, pourcentage, +, « Ajuster », raccourcis clavier. Page vide : « Votre page est vide » avec trois boutons (Un titre, Une image, Un modèle).

### Éléments et réglages
8. Tous les éléments ont : position et taille (en pixels de la page), rotation (−180° à 180°, poignée ronde sous l'élément, par pas de 15° avec Maj), opacité (0 à 100 %), verrouillé, masqué, ordre. Bloc **Position** : aligner sur la page (gauche, centre, droite, haut, milieu, bas), rotation, verrouiller ; « Remplir la page » pour une image, une vidéo ou une forme.
9. **Texte** : on l'écrit sur la page par double-clic (2000 caractères au plus, retours à la ligne gardés). Réglages : police, taille (8 à 1000 px), style Normal / Gras, italique, alignement gauche / centre / droite, espacement des lettres Serré / Normal / Large, couleur. Un texte vide quand on le quitte est supprimé.
10. **Image** et **vidéo** : média de la médiathèque, « Remplacer » (ouvre l'onglet Médias à gauche), cadrage Remplir / Image entière, arrondi des coins (0 à 50 % du petit côté). Une vidéo passe sans son, en boucle, avec un début et une fin en secondes facultatifs.
11. **Forme** : couleur ; contour pour le cadre ; épaisseur pour une ligne ou une flèche ; arrondi pour un rectangle. **QR code** : lien (http ou https, 500 caractères au plus), couleur et fond ; un lien vide ou faux montre un QR code barré et « Lien à corriger ». **Icône** : une des icônes de Linkivi, couleur.
11 bis. **Dynamique** (maquette `applications-flux-rss.html`, validée le 2026-12-05) : 5ᵉ onglet du rail, icône éclair, pour les éléments qui se mettent à jour seuls sur l'écran. Trois tuiles : **Flux RSS** et **Météo**, chacune visible seulement si son application est installée et allumée (`applications.md`, règle 17 bis), puis **Compte à rebours** (règle 11 quinquies), toujours là : l’onglet est donc toujours présent. Date et heure y viendra plus tard.
11 ter. **Flux RSS** (`applications.md`, règles 46 à 57) : réglages flux (adresse et « Vérifier »), présentation « Liste des titres » (par défaut), « Un article à la fois » ou « Défilant sur une ligne », nombre d'articles, durée par article (un article à la fois) ou vitesse (défilant), afficher image / résumé / date / source, texte (police, taille, couleur, alignement, comme un texte), fond transparent (par défaut) ou couleur, position ; « Remplir la page » le met en pleine page. Dans l'outil, l'élément montre les vrais articles ; une adresse vide ou fausse le montre barré avec « Flux à vérifier ». Sur l'écran, les articles se mettent à jour sans « Publier » ; un flux en panne laisse l'élément vide.
11 quater. **Météo** (`applications.md`, règles 61 à 70 et 77 ; maquette `applications-meteo.html`) : réglages **lieu** (champ « Lieu », « Rechercher » puis choix dans la liste, jamais pendant la frappe ; « Changer » ensuite), **afficher** « Maintenant » (par défaut) ou « Et 3 jours », min. et max. du jour (oui), vent (non), **unité** °C · km/h ou °F · mph, texte (police, taille 48 px par défaut, couleur, alignement), fond transparent (par défaut) ou couleur, position ; en bas « Données MET Norway · lieux © OpenStreetMap ». L'élément montre l'icône du ciel, la température, le nom du lieu, puis ce qui est choisi, avec les vraies prévisions ; sans lieu, une icône en pointillés. Sur l'écran, il se met à jour toutes les 30 minutes sans « Publier » et garde les prévisions hors ligne comme le widget ; sans prévision pour l'heure en cours, l'élément reste vide. Un lieu hors de la Terre est oublié à l'enregistrement (l'élément reste, sans lieu).
11 quinquies. **Compte à rebours** (`applications.md`, règles 81 à 84 ; maquette `widgets-qr-compte-a-rebours.html`, validée le 2026-12-12) : de toutes les offres, sans application à installer, même si le widget est coupé. Mêmes réglages que le widget : **titre** (30 caractères), **date et heure** à l’heure de l’entreprise, **afficher** « j h min » (par défaut), « J-12 » ou avec les secondes, **après la date** masquer (par défaut) ou un texte de 40 caractères jusqu’à minuit ; puis texte (police IBM Plex Sans, taille 64 px, alignement à gauche, couleur de l’encre de la page : blanche sur une page sombre, Nuit sur une page claire), fond transparent (par défaut) ou couleur, position. Sans date, l’élément montre « 0 j 00 h 00 min » en exemple. Sur l’écran, il compte seul, sans « Publier » ni réseau ; une fois masqué, l’élément ne montre rien.
12. **Polices** en liste fermée, servies par Linkivi (licence libre) : IBM Plex Sans (par défaut), Montserrat, Merriweather, Bebas Neue, JetBrains Mono.
13. **Couleurs** : d'abord les couleurs déjà utilisées sur la page, puis une palette courte de la charte, puis « + » pour une couleur au choix. Toute couleur s'écrit « #RRGGBB ».
14. **Fond de la page** : une couleur ou une image de la médiathèque (qui remplit la page).

### Gestes
15. Choisir : clic ; ajouter ou retirer de la sélection : Maj + clic ; cadre tracé dans le vide ; Ctrl + A. Déplacer en glissant (Maj : seulement à l'horizontale ou à la verticale), au clavier avec les flèches (1 px, 10 px avec Maj). Redimensionner par les quatre coins (Maj : garder les proportions ; une image et une vidéo les gardent toujours). Un élément verrouillé se choisit (par clic ou dans les calques) mais ne bouge pas.
16. **Repères d'alignement** (activés par défaut, réglage de la page) : en déplaçant, l'élément s'aimante aux bords et au centre de la page et des autres éléments, à 6 px d'écran près, avec un trait rose.
17. **Raccourcis** : Ctrl + Z / Ctrl + Y (ou Ctrl + Maj + Z), Ctrl + D dupliquer, Suppr ou Retour arrière supprimer, Ctrl + C / Ctrl + V (dans la même composition), Échap désélectionner. Le clic droit sur un élément ouvre les mêmes actions que la petite barre. Annuler remonte jusqu'à 100 changements, depuis l'ouverture de l'outil.
18. **Enregistrement automatique** : chaque changement est enregistré 1 seconde après le dernier geste ; l'état dit « Enregistrement… », « Enregistré » ou « Non enregistré » (avec « Réessayer »). « Terminé » enregistre ce qui reste et ramène à la liste. Rien ne part sur les écrans avant « Publier » : la liste passe « À publier » comme pour tout changement de contenu.
19. Quitter l'outil avec un changement non enregistré (fermeture de l'onglet) demande confirmation au navigateur.
20. **Deux personnes** sur la même composition : si elle a changé depuis l'ouverture de l'outil (une autre personne, un autre onglet), l'enregistrement est refusé et un message propose « Recharger » ; rien n'est écrasé.
21. Menu ⋯ : **« Enregistrer comme modèle… »** (nom de 1 à 60 caractères) ajoute la page à « Mes modèles » de l'entreprise ; **« Revenir à l'ouverture »** (rouge, avec confirmation) remet la page telle qu'elle était à l'ouverture de l'outil.
22. **Aperçu** : la page en plein écran sur fond noir, telle que l'écran l'affichera ; Échap ou « Fermer l'aperçu » pour sortir.
23. Le **format** se change dans les réglages de la page : les éléments sont replacés en proportion, comme pour un modèle (règle 3).

### Limites
24. Une composition a au plus 200 éléments et pèse au plus 256 Ko ; au-delà, ajouter est refusé avec un message.

### Ce que garde le serveur
25. Le serveur **nettoie** le document à chaque enregistrement : seuls les types, réglages, polices et couleurs connus sont gardés, les nombres sont ramenés dans leurs bornes, les textes coupés à leur longueur ; un média qui n'existe pas dans la médiathèque de l'entreprise est retiré de l'élément (l'élément reste, vide).
26. Un média posé dans une composition compte comme **utilisé** (par la composition, et par les listes publiées qui la montrent) : il ne peut pas être supprimé de la médiathèque. Une image retouchée remplace l'originale dans les compositions ; les listes qui les utilisent passent « À publier ».
27. À la **publication**, la composition est figée telle qu'elle est dans la liste publiée et part au player avec l'adresse de chacun de ses médias ; le player la dessine avec le même moteur que l'outil, la garde pour passer hors ligne (médias compris) et la montre pendant sa durée.

### Droits
28. Propriétaire, administrateurs et éditeurs créent, modifient, dupliquent, ajoutent et suppriment les compositions ; un lecteur voit la page Compositions et l'aperçu, sans l'outil ni le menu ⋯.

### Ordinateur seulement
29. L'outil prend tout l'écran (sans le menu latéral). Sous 1 100 px de large, il dit « L'outil de composition s'utilise sur un ordinateur » avec un bouton de retour (à la liste ou à la page Compositions).

## Parcours
### P1 — Créer une composition depuis une page vide
Liste > Composition > « Nouvelle composition » > « Page vide » > Texte > Titre > double-clic, écrire > couleur > Terminé : la liste montre la composition avec sa durée, « À publier » sur les écrans qui diffusent la liste.

### P2 — Partir d'un modèle et changer l'image
Compositions > « Nouvelle composition » > modèle « Bienvenue » > clic sur l'image > Remplacer > choisir une image : la page la montre ; Annuler revient à l'image du modèle.

### P3 — Arranger plusieurs éléments
Choisir trois textes (Maj + clic) > Aligner à gauche > Répartir verticalement ; Calques : masquer un élément, verrouiller l'image.

### P4 — Réutiliser une composition
⋯ > Enregistrer comme modèle « Accueil Siège » ; « Nouvelle composition » > Mes modèles > « Accueil Siège ».

### P5 — Voir la composition sur l'écran
Publier : le player montre la composition (texte, image, QR code) pendant sa durée, puis le contenu suivant ; sans réseau, il la montre encore.

### P6 — Une composition dans deux listes
Compositions > ⋯ > Ajouter à une liste… « Accueil », puis dans la liste « Siège » > Composition > choisir la même > Ajouter ; modifier la composition depuis la page Compositions : les deux listes passent « À publier » ; Publier : les deux écrans la montrent à jour. Supprimer la composition : la fenêtre nomme les deux listes ; elle en est retirée.

## Cas limites et erreurs
- Composition supprimée pendant que l'outil est ouvert : l'enregistrement dit « Cette composition n'existe plus » avec le retour.
- Liste supprimée pendant qu'une nouvelle composition est ouverte depuis elle : la composition est enregistrée dans la page Compositions, sans liste.
- Média supprimé de la médiathèque entre deux ouvertures : impossible tant qu'il est utilisé (règle 26).
- Vidéo pas encore convertie : elle n'apparaît pas dans l'onglet Médias.
- Réseau coupé pendant l'édition : « Non enregistré · Réessayer » ; le prochain changement réessaie seul.
- Document envoyé à la main avec des types ou des valeurs inconnus : nettoyé (règle 25), jamais d'erreur 500.
- Lecteur qui tape l'adresse de l'outil : renvoyé à la liste.
- Flux RSS : adresse vide ou mal écrite, lien qui n'est pas un flux, flux injoignable : l'erreur est sous l'adresse et l'élément est barré avec « Flux à vérifier » dans l'outil ; la composition s'enregistre quand même. Sur l'écran, l'élément reste vide tant que son flux n'a pas d'article.
- Application Flux RSS coupée, ou Météo coupée ou désinstallée (même chose pour son élément) : sa tuile disparaît de l’onglet « Dynamique », l’élément reste dans la page (réglages gardés) mais quitte les écrans au prochain « Publier » ; les listes qui diffusent une composition qui l'a passent « À publier ».

## Écarts avec la maquette
- Un élément ajouté par un clic se pose au centre de la page ; si un élément occupe déjà cette place, il se pose juste en dessous (ou à côté s'il n'y a plus de place), pour que deux textes ajoutés de suite ne se cachent pas.
- « Remplacer » une image ou une vidéo garde la place et la taille de l'élément ; le nouveau média s'y cadre selon le réglage Remplir / Image entière.
- Flux RSS : en « Liste des titres », les titres ne sont pas mis en avant à tour de rôle (la liste est fixe, comme la planche C4). En « Un article à la fois », le titre est 1,5 fois la taille réglée et le résumé 0,8 fois, pour qu'en pleine page la taille par défaut (40 px) donne un titre de 60 px. Dans l'outil, rien ne bouge (premier article, ligne arrêtée à son début) ; l'Aperçu fait tourner les articles et défiler la ligne. Les vignettes des modèles et les aperçus du back-office montrent l'élément en lignes grises.
- Sous 1100 px de large, l'outil affiche « L'outil de composition s'utilise sur un ordinateur. » et le retour à la liste, au lieu de la page.

## Droits
Propriétaire, Administrateur, Éditeur : créent, modifient, enregistrent comme modèle. Lecteur : voit l'aperçu.

## Dépendances
Dépend de : `medias` (médiathèque, import, utilisation des médias), `listes` (le contenu), `ecrans` (format proposé d'après les écrans qui diffusent la liste ; publication). Expose : le type de contenu `composition` au player (contrat `player-v1` étendu, compatible).

## Hors périmètre
- Dynamique autre que Flux RSS, Météo et Compte à rebours (date et heure, compteur, graphiques), Données (champs reliés, listes, conditions).
- IA, galerie par secteur, sous-dossiers de compositions (les dossiers d'un niveau sont dans `interface.md`, règles 17 à 30), compositions par zone.
- Utilisation sur téléphone ou tablette.

## Vérifications réelles
- Rendu d'une composition sur un vrai téléviseur (netteté du texte en 4K, polices, QR code scanné avec un vrai téléphone).
- Composition avec vidéo sur un vrai boîtier Android TV.
- Élément Flux RSS sur un vrai téléviseur avec un vrai flux : lisibilité des trois présentations à 3 m, ligne qui défile sans saccade, nouvel article affiché dans les 15 minutes sans « Publier », articles gardés hors ligne.
