# Médias, médiathèque, dossiers, partage

- **Statut** : validée le 2026-11-30 (images), complétée le 2026-12-02 (visionneuse et retouche)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert
- **Maquettes** : `maquettes/medias-mediatheque.html` (validée le 2026-11-30), `maquettes/medias-visionneuse-retouche.html` (validée le 2026-12-02)

## But
Importer ses images et vidéos une fois, les retrouver facilement et les utiliser dans toutes ses listes.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Import d'images (jpg, png, gif, webp, svg) par bouton ou glisser-déposer, progression par fichier | garder | Tranche verticale n° 1 : l'image. |
| Vidéos de presque tous formats converties en MP4 H.264, 1080p maximum | garder | ffmpeg seulement. |
| Vignettes des vidéos, dimensions et format affichés | garder |  |
| Import par adresse web, téléchargé par le serveur (2 Go max, jamais le réseau interne) | garder | Derrière la protection des appels sortants. |
| Fichiers rangés par organisation et par membre | garder | Sur le disque du serveur (ADR 0001), ou dans un stockage objet S3 (ADR 0041), derrière une interface de stockage. |
| Filtre par type et recherche | garder |  |
| Dossiers, sous-dossiers, déplacer, glisser-déposer | simplifier | Repris le 2026-12-11 : dossiers d'un seul niveau, glisser-déposer, « Déplacer vers… » (`interface.md`, règles 17 à 30). Pas de sous-dossiers. |
| Propriétaire de chaque élément ; partage à des personnes ou à toute l'organisation, « peut utiliser / peut modifier », lien vivant | abandonner | Hors V1 (décision du 2026-11-30). Tout est à l'organisation. |
| Racine de la médiathèque réservée aux administrateurs | abandonner | Hors V1, suit le partage fin. |
| Le média importé « rebondit » là où il est rangé | abandonner | Définitif : effet de confort. |
| Pack d'exemples et images de démonstration | simplifier | Quelques images libres de droits, neutres, pour les premiers pas. |
| Présentations (PowerPoint, Google Slides, Docs) converties en images | abandonner | Hors V1 ; jamais essayé sur de vrais fichiers. |
| PDF affiché page par page | abandonner | Hors V1 ; premier candidat au retour parmi les documents. |
| Import de documents depuis l'ordinateur (LibreOffice) | abandonner | Hors V1. |
| Orientation des photos corrigée (EXIF) | garder | Petit et utile. |
| Analyse des images par l'IA (description, mots-clés) | abandonner | Hors V1, voir `ia.md`. |
| Origine d'un média synchronisé (Drive, Canva) et dossier « nom_médias » | abandonner | Hors V1, voir `connexions.md`. |

## Questions ouvertes
1. ~~Quota de stockage par offre~~ : tranché le 2026-12-22, trois limites par offre (`facturation.md`, règle 19).

## Règles
Première PR de la tranche verticale (découpage dans `players.md`) : règles 1 à 10, images seulement. Les vidéos (règle 11) sont codées depuis le 2026-12-01 (ADR 0012) ; l'import par adresse web (règle 12) viendra plus tard.

### Import
1. On importe des images JPEG, PNG, GIF et WebP depuis son ordinateur, jusqu'à 20 fichiers à la fois, 25 Mo au plus par fichier.
2. Le type est reconnu au contenu du fichier, pas à son extension. Un fichier refusé n'empêche pas les autres : la page dit, pour chacun, « importé » ou la raison du refus (« type non pris en charge », « fichier trop lourd », « fichier illisible », « vidéo de plus de 2 heures », ou une limite de l'offre, règles 10 à 10 quater).
3. Les SVG sont refusés en V1 : ils peuvent contenir du code.
4. À l'import, l'orientation de la photo est corrigée (EXIF), les dimensions sont relevées et une vignette est créée.
5. Le nom d'un média est le nom du fichier sans son extension, 100 caractères au plus. On peut le renommer. Deux médias peuvent avoir le même nom ; importer deux fois le même fichier crée deux médias.

### Médiathèque
6. La page Médias montre les médias de l'organisation en cartes de la même taille que celles des listes (240 px de large au moins ; deux par ligne sur téléphone), les plus récents d'abord, avec le nom, les dimensions et le poids, 60 à la fois puis « Afficher plus ». On cherche par nom et on filtre avec le panneau « Filtres » (`interface.md`, règles 6 à 11) : Type (Images, Vidéos), État (Prêt, En conversion, Échec), Utilisation (Dans une liste, Dans aucune liste), Format (Paysage, Portrait, Carré), Ajouté (7 derniers jours, 30 derniers jours) ; Trier par : Plus récents (par défaut), Nom, Taille. Cliquer une vignette ouvre la visionneuse (règle 13).
7. Les fichiers sont rangés par organisation sur le disque du serveur, ou dans un stockage objet compatible S3 une fois branché dans la console (`administration.md`, règles 24 à 27), derrière une interface de stockage. Ils ne sont jamais publics : le back-office les sert à un membre connecté de l'organisation, le player à un écran de l'organisation par son jeton.

### Supprimer
8. Supprimer un média demande une confirmation et efface le fichier.
9. Un média utilisé dans une liste (brouillon ou version publiée, y compris dans un diaporama) ne peut pas être supprimé : la fenêtre nomme les listes qui l'utilisent.

### Limites de l'offre (maquette `medias-limites-par-offre.html`, validée le 2026-12-22 ; `facturation.md`, règles 19 à 25)
10. **Place utilisée** : les vidéos converties, les images, les originaux gardés après une retouche et les copies venues de Canva, d'Immich et de Google, y compris celles gardées avec un contenu, et les pages HTML (`applications.md`, règle 142). Un fichier choisi dans plusieurs contenus Image, Vidéo ou Diaporama compte une fois (`applications.md`, règle 134). Une vidéo en conversion compte pour son poids envoyé. Les vignettes ne comptent pas. Bibliothèque pleine : seuls les nouveaux fichiers sont refusés ; rien n'est supprimé, les écrans, les listes, la publication et la retouche continuent.
10 bis. **Refus dès le choix du fichier** : la fenêtre d'import lit le poids et la durée dans le navigateur, avant tout envoi. Chaque fichier choisi est dans une liste, avec son poids, et la raison s'il est refusé (« Trop lourde : 500 Mo au plus par vidéo avec Essentiel. ») ; les autres partent (« Importer les 2 autres »). Le serveur vérifie toujours : la durée d'un AVI ou d'un MKV, que le navigateur ne lit pas, n'est connue qu'après l'envoi. Même contrôle, par le serveur, pour l'import depuis une liste, l'outil de composition, Canva et Immich ; pour Immich, la durée est vérifiée avant la copie ; pour Canva, qui ne donne ni la durée ni le poids, après son export. Les autres éléments d'un album Immich sont copiés, et la fenêtre du contenu dit combien (« 6 éléments copiés sur 8. »). Une copie Canva vers la médiathèque se fait en arrière-plan : son refus se lit en rouvrant le design.
10 ter. **Ce qui est proposé** : si une offre au-dessus accepte la vidéo, une carte compare les trois offres et le propriétaire a « Passer à Pro » (« Choisir une offre » pendant l'essai) ; les autres rôles lisent « Demandez à <propriétaire>, propriétaire du compte. » Si aucune offre ne l'accepte : conseil d'exporter la vidéo en 1080p ou de la couper. Bibliothèque pleine : « Voir les médias inutilisés » et, pour le propriétaire, « Ajouter du stockage ».
10 quater. **Jauge** : à partir de 80 % de la place utilisée, la page Médias montre « Il reste 2,8 Go sur 20 Go » avec « Ajouter du stockage » pour le propriétaire. Rien en dessous de 80 %, rien sur les autres pages, pas d'e-mail.

### Vidéos
11. Vidéos (maquette `maquettes/listes-applications-videos.html`, validée le 2026-12-01) : on importe images et vidéos dans la même fenêtre. Formats MP4, MOV, WebM, AVI, MKV, M4V, reconnus au contenu ; 2 Go et 2 heures au plus par vidéo, moins selon l'offre (règle 10 bis). Le serveur convertit chaque vidéo en MP4 (H.264, son AAC, 1080p et 30 images par seconde au plus, orientation corrigée), derrière une interface avec un faux convertisseur pour les tests ; ce qui est déjà bon n'est pas converti, pour aller vite et ne rien perdre en qualité : les images H.264 droites, en 1080p et 30 images par seconde au plus, sont copiées telles quelles depuis un MP4, un MOV ou un MKV, et le son AAC aussi ; un son dans un autre format est converti seul. Une vidéo filmée debout, dont l'orientation est à corriger, est toujours convertie. Seule la version convertie est gardée ; après un échec, la vidéo d'origine reste 7 jours sur le serveur, pour que l'équipe Linkivi puisse la relancer (`administration.md`, règle 30). La vignette est prise à la première seconde ; la durée et les dimensions sont relevées. Une bande de 10 images prises à intervalles égaux est faite en même temps, pour la barre de l'extrait (`applications.md`, règle 4 bis ; ADR 0018) ; les vidéos importées avant reçoivent la leur une fois, en arrière-plan, au démarrage du serveur. Si elle ne peut pas être faite, la vidéo reste utilisable. La conversion se fait en arrière-plan : la fenêtre d'import et la vignette montrent son avancement (de 1 % en 1 %, y compris quand le son est vide ou plus court que l'image), la vidéo n'est utilisable qu'une fois prête ; si elle échoue, ou n'avance plus pendant 30 minutes, la vignette le dit et propose de supprimer. Sur les écrans, les vidéos sont jouées sans son (réglage par écran plus tard).
### Visionneuse
13. La visionneuse (maquette `maquettes/medias-visionneuse-retouche.html`, validée le 2026-12-02) remplace la fenêtre du média. À gauche : le nom, les informations (type, dimensions, poids, « Importée le … par … », listes qui l'utilisent), « Retoucher l'image » et « Télécharger ». À droite : le média en grand, une flèche vers le précédent et le suivant, une bande de vignettes (9 au plus) autour de lui, et « 3 sur 24 » en haut. L'ordre et le choix des médias sont ceux de la page : recherche, filtres et tri sont gardés dans l'adresse ; un média que les filtres n'affichent plus s'ouvre sans flèches ni compteur.
    - Clavier : ← et → ouvrent le précédent et le suivant, Échap ferme (sauf quand on écrit dans le nom).
    - Le nom s'enregistre quand on quitte le champ (toast « Nom enregistré. »), sans bouton Enregistrer ni Annuler. Si on suit une flèche, une vignette ou « Fermer » avec un nom changé, le nom est enregistré d'abord, puis le lien est ouvert.
    - « Plein écran » montre le média seul sur fond noir ; ← → y parcourent les médias de la bande, et la visionneuse s'ouvre sur le dernier vu en sortant.
    - « Télécharger » enregistre le fichier sous le nom du média.
    - Sur téléphone, le média est en haut, les informations dessous.

### Retouche
13 bis. Ouvrir la visionneuse, la fermer ou passer au média précédent ou suivant ne recharge pas la page derrière : les vignettes des cartes restent affichées sans clignoter, et l'adresse suit (le bouton Retour du navigateur revient au média vu avant). Le média s'affiche d'un coup, d'abord sous sa vignette déjà chargée puis net, jamais comme un volet qui descend ; ceux d'avant et d'après sont préchargés. Un média prêt ne change jamais sous son adresse (une retouche en crée un nouveau) : le navigateur le garde 30 jours sans redemander. La fenêtre garde la même taille quel que soit le média (jusqu'à 900 px de haut, la hauteur de l'écran moins 64 px) : le média se loge dans la zone d'aperçu avec ses propres proportions, sans jamais la faire grandir. Il y est toujours entier, jamais coupé, quelle que soit sa taille (une vidéo 4K filmée debout aussi) ; c'est la même règle pour les visionneuses de Canva, d'Immich et de Google (règles 19, 24 et 25). Sans script, chaque lien recharge la page comme avant.
14. Retoucher une image (pas une vidéo ni un GIF, qui perdrait son animation) ouvre l'éditeur Linkivi : outils à gauche, résultat à droite.
    - Recadrer : Libre, 16:9 paysage, 9:16 portrait, 1:1, 4:3. Le cadre se déplace et s'agrandit par ses coins en gardant le format choisi ; sans le toucher, c'est le plus grand cadre centré du format.
    - Faire pivoter d'un quart de tour à gauche ou à droite, retourner horizontalement ou verticalement, redresser de −45° à 45° (l'image est agrandie juste assez pour ne laisser aucun coin vide).
    - Ajuster luminosité, contraste et saturation de −100 à 100 ; « Maintenir pour voir l'original » montre l'image d'avant.
    - Le serveur applique la retouche (SkiaSharp, ADR 0009) dans le format du fichier (JPEG, PNG, WebP), avec les mêmes calculs que l'aperçu.
    - « Enregistrer » crée une nouvelle version qui prend la place de l'image dans la médiathèque et dans les brouillons de toutes les listes qui l'utilisent : les écrans qui les montrent passent « À publier » et gardent l'ancienne image jusqu'à « Publier ». L'éditeur prévient : « Utilisée dans 2 listes : les écrans qui les montrent passeront « À publier » ».
    - L'image importée au départ est gardée, cachée : « Revenir à l'original » la remet à sa place, de la même façon. Une version intermédiaire qui n'est ni l'original ni utilisée par une liste publiée est effacée.
    - « Enregistrer une copie » ajoute un média « Façade (copie) » et ne change rien d'autre.
15. Les vidéos ne se retouchent pas : la visionneuse dit que l'extrait se règle dans l'application Vidéo d'une liste.

### Où le média est utilisé (maquette `listes-medias-utilisation.html`, validée le 2026-12-03)
16. Sous les dimensions de chaque carte prête de la page Médias, une pastille dit dans combien de listes le média est : verte « Dans 2 listes », grise « Dans aucune liste ». Une liste compte dès que son brouillon ou sa version publiée contient le média (comme la règle 9). L'info-bulle nomme les listes par ordre alphabétique, chacune avec son nombre d'écrans (« sur 3 écrans », « sur aucun écran » en plus pâle) ; un nom ouvre la liste. Cinq noms au plus, puis « et N autres ». Règle 12 d'`interface.md`.

### Comptes connectés (maquette `medias-comptes-connectes.html`, validée le 2026-12-20)
17. La page Médias a des onglets : « Médiathèque » (la page des règles 6 à 16, inchangée), puis un onglet par application liée à un compte, installée et active : « Canva », « Immich » (règle 24) et « Google » (règle 25), chaque future intégration à compte sur le même modèle. Sans application de ce genre, pas d'onglets. L'onglet porte le nom de l'application seulement (pas celui du compte), et aucune des pages n'affiche de compteur de place. L'onglet et le dossier ouvert sont dans l'adresse (`/media/canva?folder=…`).
18. L'onglet Canva parcourt le compte Canva de l'entreprise **sans rien importer** : dossiers et designs comme la fenêtre d'ajout (`applications.md`, règle 100 : chemin, dossiers, dernier dossier ouvert gardé par personne et partagé avec la fenêtre d'ajout, recherche et filtre de type dans tous les designs, « Actualiser »). Les vignettes viennent de Canva à l'affichage et ne sont pas gardées. Chaque design est une carte comme un média (240 px au moins) : vignette, nom, type, nombre de pages, orientation, « modifié le … » dans Canva, et la pastille « Dans N listes » / « Dans aucune liste » avec l'info-bulle de la règle 16 (listes dont le brouillon contient un contenu Canva de ce design). États comme la fenêtre d'ajout : pas de compte (« Connecter Canva » pour le propriétaire et les administrateurs, « Demandez à un administrateur… » pour les autres), compte à reconnecter, Canva ne répond pas (« Réessayer »).
19. Un clic sur un design ouvre sa visionneuse (gabarit de la règle 13) : à gauche le nom, le type et le nombre de pages, le format, « Modifié le … dans Canva », les listes qui l'utilisent (avec leur nombre d'écrans, un nom ouvre la liste), puis les actions ; à droite la première page en grand (Canva Connect ne donne pas l'aperçu des autres pages à une intégration publique) ; flèches et « 2 sur 5 » parcourent les designs montrés.
20. « Ajouter à une liste… » (bouton principal) ouvre une petite fenêtre : la liste (liste déroulante avec vignettes, `interface.md` règle 13) et le type de contenu en deux cartes « Image fixe » / « Animé », rien de coché ; un design que Canva donne comme vidéo est « Animé » d'office. « Ajouter » met le design en fin de liste comme la fenêtre d'ajout (`applications.md`, règles 89 et 99) et ouvre la liste sur la fenêtre « Préparation » (règle 102). C'est seulement là que des pages sont gardées sur Linkivi.
21. « Modifier dans Canva » ouvre le design dans Canva, dans un nouvel onglet. Linkivi ne renomme, ne déplace ni ne supprime rien dans Canva.
22. « Copier dans la médiathèque » (action secondaire, sous un texte qui dit que la copie prend de la place et ne suit plus Canva) exporte le design en arrière-plan, une image PNG par page (une vidéo pour un design que Canva donne comme vidéo), et l'importe dans la médiathèque comme un import (règles 1 à 5, nom « titre N ») ; la copie se suit comme le dit la règle 26. La copie est un média ordinaire : elle ne suit plus Canva.
23. Droits : tout membre voit l'onglet, les designs et la visionneuse ; « Ajouter à une liste… » et « Copier dans la médiathèque » sont réservés au propriétaire, aux administrateurs et aux éditeurs ; connecter et reconnecter au propriétaire et aux administrateurs. L'onglet n'existe que si Canva est installé et actif (`applications.md`, règle 17 bis).
24. **Onglet « Immich »** (maquette `applications-immich.html`, validée le 2026-12-20 ; `applications.md`, règles 103 à 119) : même modèle que l'onglet Canva, pour les **albums** du compte Immich de l'entreprise (les siens et ceux partagés avec lui), les plus récemment modifiés d'abord, recherche par nom, filtre « Dans une liste », « Actualiser ». Carte d'album : mosaïque de trois vignettes, nom, « 128 photos · 6 vidéos », « modifié le … », pastille « Dans N listes ». Un album ouvert (chemin « Albums › nom ») montre ses photos et vidéos, plus récentes d'abord, 60 à la fois puis « Afficher plus », filtre Tout / Photos / Vidéos, et « Ajouter l'album à une liste… » (petite fenêtre : la liste, puis « Les 50 plus récents » ou « Tout l'album »). Visionneuse d'une photo ou d'une vidéo (gabarit de la règle 13) : type, dimensions, date de prise, album, listes qui utilisent l'album, « Ajouter l'album à une liste… », « Ouvrir dans Immich », « Copier dans la médiathèque » (un média ordinaire qui ne suit plus Immich). Rien n'est importé en parcourant : vignettes et aperçus viennent d'Immich à l'affichage, par Linkivi, jamais gardés. États : pas de serveur, à reconnecter, Immich ne répond pas, aucun album. Droits comme la règle 23.
25. **Onglet « Google »** (maquette `applications-google.html`, section 10, validée le 2026-12-22 ; `applications.md`, règles 120 à 130) : un seul onglet pour Google Slides, Docs, Sheets et Drive, dès qu'une des quatre est installée et active. Il montre les fichiers **déjà choisis** par l'entreprise pour les applications installées, les derniers choisis d'abord, sans rien importer. Carte : aperçu donné par Google, logo de l'application, nom, « 6 diapositives · modifiée le … », pastille « Dans N listes ». Filtres « Tous », « Présentations », « Documents », « Tableaux », « Images, vidéos, PDF » (seulement ceux des applications installées) et recherche par nom.
    « **Choisir dans Google…** » ouvre un menu de quatre endroits (maquette `applications-google-choisir.html`, validée le 2026-12-22) : « **Fichiers récents** » et « **Partagés avec moi** » (des vignettes, sans dossiers), « **Mes dossiers** » (Mon Drive depuis la racine, un dossier à la fois) et « **Drive partagés** » (toujours proposé ; en liste). Si plusieurs applications Google sont installées, le menu propose aussi le type : « Tous », « Présentations », « Documents »… La fenêtre de Google s'ouvre à cet endroit, sur les types de fichiers des applications installées, avec le nom de l'endroit et du type en titre ; son dessin reste celui de Google. Les fichiers choisis restent pour toutes les listes. Visionneuse (gabarit de la règle 13) : type, « Le … dans Google », listes, puis « Ajouter à une liste… » (petite fenêtre : la liste ; le fichier va à la fin avec les réglages habituels, une feuille ouvre aussitôt sa fenêtre pour choisir l'onglet), « Ouvrir dans Google », « **Copier dans la médiathèque** » (en arrière-plan : une image par diapositive ou par page, l'image ou la vidéo elle-même ; un média ordinaire qui ne suit plus Google ; pas pour une feuille ; une copie coupée en route reprend à la page suivante au prochain essai, sans doublon) et « **Retirer de Linkivi** » : le fichier n'est plus proposé, rien ne change dans Google, les listes qui le montrent le gardent et continuent de le suivre ; on peut le choisir de nouveau.
    États : pas de compte, à reconnecter ou Google qui ne répond pas (les fichiers restent visibles), aucun fichier choisi : la page dit alors quels fichiers les applications installées permettent de choisir (à qui peut choisir) et, au propriétaire et aux administrateurs, lesquelles installer pour les autres ; une application installée mais désactivée n'y est pas (retour de l'utilisateur du 2026-12-22 : avec Google Slides seul, « Choisir dans Google Drive… » laissait croire que Google Drive était installé). Droits comme la règle 23 ; choisir et retirer sont réservés au propriétaire, aux administrateurs et aux éditeurs.
26. **Suivre une copie vers la médiathèque** (maquette `medias-copie-en-cours.html`, validée le 2026-12-22 ; ADR 0046), depuis Canva, Google ou Immich : elle se fait toujours en arrière-plan, et la personne sait où elle en est jusqu'au bout.
    - **Dans la visionneuse**, à la place du bouton : « Préparation… », « Canva prépare les pages… », « Copie… 42 % » ou « Page 5 sur 12 », puis « Conversion… » pour une vidéo, avec une barre et « Vous pouvez fermer cette fenêtre, la copie continue. ». À la fin : « Dans la médiathèque » (ou « 12 images dans la médiathèque »), « Voir le média » et « Copier à nouveau ». Un fichier déjà copié le dit dès l'ouverture, tant que ses médias existent.
    - **Suivi en bas à droite**, sur toutes les pages, pour la seule personne qui a lancé la copie : une ligne par copie, « Réduire », « Annuler », « Voir ». Il reste jusqu'à ce qu'elle le ferme (7 jours au plus) ; « Voir » retire la ligne. Une fenêtre ouverte passe par-dessus.
    - **Dans la médiathèque**, la carte apparaît tout de suite avec son avancement, pour tous les membres, à la racine sans recherche ni filtre. Dans les onglets Canva, Google et Immich, une étiquette : « Copie en cours », « Copié », « Copie à reprendre ».
    - Une vidéo n'est annoncée prête qu'**après sa conversion**.
    - **Annuler** : seulement la personne qui a lancé la copie, tant que la conversion n'a pas commencé ; rien n'est gardé, pages déjà arrivées comprises (sauf une page déjà utilisée ailleurs).
    - **Échec** : la raison est dite (la source ne répond plus, est à reconnecter, n'a plus le fichier, fichier refusé, limite de l'offre avec « Passer à Pro » pour qui peut l'acheter), avec « Réessayer ». Une copie Google coupée en route garde les pages arrivées et propose « Reprendre » ; pour Canva et Immich, rien n'est gardé.
    - Demandée deux fois, une copie en cours n'est faite qu'une fois. Après un redémarrage du serveur, les copies en cours reprennent.
27. **Onglet « Pages HTML »**, juste après la médiathèque (maquette `applications-page-html.html`, validée le 2026-12-25 ; `applications.md`, règles 139 à 150) : les pages web de l'entreprise, visible quand Page HTML est installée, active et dans l'offre. « Nouvelle page » remplace « Importer ». Les pages ne sont pas des médias : ni dossiers, ni recherche commune.

### Plus tard
12. Import par adresse web, téléchargé par le serveur (2 Go au plus, jamais vers le réseau interne).

## Parcours
### P1 — Importer des images
Éditeur : Médiathèque → Importer → choisir deux photos et un PDF → les deux photos apparaissent en tête de la médiathèque ; le PDF est refusé avec sa raison.

### P2 — Renommer puis supprimer un média
Éditeur : Médiathèque → « IMG_2041 » → Renommer « Façade » → Supprimer → confirmer → le média disparaît.

### P13 — Parcourir la médiathèque
Éditeur : Médiathèque → « Coucher » → → → la visionneuse montre « 2 sur 3 » → change le nom en « Vue sur le lac » → clique « Média suivant » → « Nom enregistré. », « 3 sur 3 » → Échap → la médiathèque.

### P14 — Retoucher une image
Éditeur : visionneuse de « Façade » → Retoucher l'image → 1:1 → Pivoter à droite → Luminosité +20 → « Résultat : 900 × 900 » → Enregistrer → « Image enregistrée. » ; Retoucher → Enregistrer une copie → « Façade (copie) » ; Retoucher → Revenir à l'original → « Image d'origine rétablie. ».

### P15 — Voir un design Canva et l'ajouter à une liste
Éditeur, Canva installé et connecté : Médias → onglet « Canva » → dossier « Communication » → design « Consignes de sécurité » → visionneuse → « Ajouter à une liste… » → liste « Bienvenue », « Image fixe » → Ajouter → la liste « Bienvenue » s'ouvre sur « Préparation » ; de retour dans l'onglet Canva, la carte dit « Dans 1 liste ».

### P16 — Voir un fichier Google et l'ajouter à une liste
Éditeur, Google Drive installé et connecté : Médias → onglet « Google » → « Choisir dans Google… » → « Fichiers récents » → cocher « Façade.jpg » → la carte apparaît → visionneuse → « Ajouter à une liste… » → liste « Accueil » → Ajouter → la liste s'ouvre ; de retour dans l'onglet, la carte dit « Dans 1 liste ».

### P17 — Suivre une copie depuis Immich
Éditeur, Immich connecté : Médias → onglet « Immich » → un album → « IMG_1000.jpg » → « Copier la photo » → « Copie… 49 % » → fermer → le suivi « 1 copie en cours » reste en bas à droite, aussi dans Listes → « Copie terminée » sans recharger la page → « Voir » → la visionneuse du média.

### P3 — Média utilisé par une liste
Éditeur : supprimer « Façade », utilisée par la liste « Bienvenue » → la fenêtre dit « Utilisé par : Bienvenue » et ne propose pas de supprimer.

## Cas limites et erreurs
- Fichier coupé pendant l'envoi ou image corrompue : refusée, « image illisible ».
- Image très grande (plus de 8 000 px de côté) : refusée, « image trop grande ».
- GIF animé : importé ; l'animation est jouée par le player.
- Disque du serveur plein : l'import est refusé avec « Import impossible pour le moment », les médias existants ne bougent pas, une erreur est journalisée côté serveur.
- Deux personnes renomment le même média en même temps : la seconde voit « Ce média a changé, rechargez la page ».
- Retouche d'une image devenue illisible sur le disque : « Cette image n'a pas pu être retouchée. Réessayez, ou importez-la à nouveau. », rien ne change.
- Retoucher une image déjà retouchée : la nouvelle version garde le lien vers l'original importé ; la version d'avant est effacée si plus rien ne l'utilise.
- Supprimer une image retouchée efface aussi ses versions cachées que plus rien n'utilise.
- Une adresse « suivante » envoyée avec le nom qui ne mène pas à la médiathèque est ignorée : la visionneuse reste sur le média.

## Écarts avec la maquette (V1)
- La règle 9 (« Utilisée par ») compte la version publiée d'une liste autant que son brouillon : une image retirée du brouillon reste utilisée tant que la liste n'est pas republiée.
- Le parcours P3 est couvert par des tests d'intégration avec de vraies listes ; il n'a pas de test E2E propre.
- Vidéos (règle 11) : la fenêtre d'import montre une seule barre « Envoi… 38 % » pour l'ensemble des fichiers, pas une ligne par fichier ; dès l'envoi fini, elle se ferme et c'est la vignette de chaque vidéo qui montre « Conversion… 64 % ». Si un fichier est refusé, la fenêtre reste ouverte avec la raison.
- La fenêtre d'une vidéo dit « son conservé » ou « sans son » ; le poids rappelle le format et le poids du fichier d'origine, qui n'est pas gardé.
- Visionneuse : sans script, le nom s'enregistre par un bouton « Enregistrer le nom », et l'éditeur ne propose que le format et les réglages (le cadre est centré, sans rotation ni miroir). Les curseurs sont ceux du navigateur aux couleurs Linkivi, pas ceux dessinés dans la maquette.
- Une version retouchée remplacée alors qu'une liste publiée l'utilisait encore reste cachée sur le disque après la publication suivante : elle n'est effacée qu'avec l'image visible qui l'a remplacée.
- En plein écran, ← → ne vont pas au-delà de la bande de vignettes (9 médias).
- Onglet « Immich » (règle 24) : la carte d'un album montre sa photo de couverture (pas de mosaïque de trois) et « N éléments » (Immich ne donne pas le nombre de photos et de vidéos d'un album sans le relire en entier). La pastille « Dans N listes », le filtre « Dans une liste » et « Ajouter l'album à une liste… » ne sont pas encore faits : un album s’ajoute depuis la liste (application Immich de la colonne). « Copier dans la médiathèque » copie tout de suite, pendant que la personne attend (une vidéo longue peut prendre un moment).

## Droits
Propriétaire, Administrateur, Éditeur : gèrent toute la médiathèque de l'organisation en V1. Lecteur : voit seulement, dans la visionneuse, et télécharge ; il ne renomme, ne retouche ni ne supprime. Le partage fin par élément vient après la V1.

## Dépendances
Dépend de : `organisations`. Expose : médias prêts (adresse, type, dimensions, durée) à `listes`, `applications`, `compositions`.

## Hors périmètre
- Documents (PDF, présentations)
- Sous-dossiers
- Partage fin
- Analyse IA

## Vérifications réelles
- Conversion vidéo sur le serveur de prod (ffmpeg installé, durée de conversion d'un gros fichier)
- Retouche de vraies photos de téléphone (EXIF, 12 Mpx et plus) et plein écran de la visionneuse sur un vrai poste
