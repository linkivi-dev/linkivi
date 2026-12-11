# Applications, widgets, bandeaux, Store

- **Statut** : Image et Vidéo validées le 2026-12-02 (maquette `applications-image-video.html`) ; les autres applications : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert (options avancées en Expert)
- **Maquettes** : `maquettes/applications-image-video.html` (Image et Vidéo, validée le 2026-12-02), `maquettes/applications-video-scenes.html` (images de la vidéo dans l'extrait, validée le 2026-12-03) ; pour les autres applications, à reprendre du POC : `contenus.html`, `detail-contenu.html`, `assistant-ajout-simplifie.html`

## But
Afficher autre chose que des médias (heure, météo, vidéo YouTube, flux, page web…) en remplissant un formulaire, sans code.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Une application = un manifeste (identité, positions, champs) ; formulaire généré et validé par le serveur | garder | Le manifeste devient un contrat versionné. |
| Fournisseur serveur (lecture, test) ; le player ne reçoit que des données prêtes et garde la dernière valeur hors ligne | garder |  |
| Secrets chiffrés, jamais renvoyés au formulaire ni au player | garder |  |
| Appels sortants protégés (pas d'adresse privée ou locale, redirections et DNS compris, taille et durée max) | garder |  |
| Fenêtre standard d'un contenu : source, aperçu, réglages à gauche, aperçu à droite, options avancées | garder | Règle constante de l'utilisateur. |
| Image, vidéo, diaporama d'images, diaporama de vidéos | garder |  |
| Horloge (numérique ou à aiguilles), date et heure (quelques styles), météo, texte | garder | Un seul élément « Date et heure » avec quelques styles, pas une vingtaine. |
| YouTube (muet, sans overlays, jusqu'à la fin de la vidéo, motif affiché si refus) | garder |  |
| Page web | simplifier | Iframe ; aperçu sans capture par navigateur sans tête en V1. |
| Flux RSS (bandeau ou pleine page, sans DTD, HTML retiré) | garder |  |
| QR code, compte à rebours, citation | garder |  |
| Comptage des scans de QR code | abandonner | Hors V1 ; jamais essayé derrière le vrai domaine. |
| Agenda par lien ICS | abandonner | Hors V1 (décision du 2026-11-30). |
| Agenda Google / Microsoft 365 | abandonner | Hors V1, voir `connexions.md`. |
| Positions : pleine page, bandeau haut ou bas, angles ; rien ne se superpose | simplifier | Pleine page + un bandeau + un coin. |
| Bandeaux : une bande pleine largeur, un contenu ; widgets d'écran gérés par écran | garder |  |
| Store, Mes applications, installation par organisation, interrupteurs, « Nouveau » | simplifier | V1 : applications de base activées d'office, désactivables par entreprise ; catalogue des applications prévues marquées « Bientôt » (règles 15 à 19) ; le Store revient avec les applications payantes ou partenaires. |
| Versions d'applications, instances épinglées sur une version | abandonner | Hors V1. |
| Logos officiels des fournisseurs | garder |  |
| Canva, Drives, Immich, PDF, présentations | abandonner | Hors V1, voir `connexions.md` et `medias.md`. |
| Facebook, Instagram, LinkedIn, Microsoft Teams | abandonner | Hors V1 ; API soumises à approbation, jetons courts, jamais essayées en vrai. |
| Célébrations et nouveaux arrivants | abandonner | Hors V1. |
| Football (club, journée, live, « But ! », classement) | abandonner | Hors V1 ; garder comme exemple d'application « événements en direct » pour plus tard. |
| Menu de restaurant, horaires, départs | abandonner | Définitif sous cette forme (déjà retirés du POC) ; vocabulaire générique. |
| Messages plein écran prioritaires (urgence, caméra, minuteur, musique) | simplifier | Seule l'alerte d'urgence passe devant tout, voir `urgence.md`. |

## Décisions
1. Une application est insérée dans une liste de lecture comme contenu, avec ses réglages ; c'est elle qui contient les médias (une image, des vidéos, un diaporama…). Liste → contenus (applications) → médias (décision du 2026-11-30).
2. Ordre : les applications de base passent avant la coquille Android TV (décision du 2026-11-30). La tranche verticale livre l'application Image seule, sans le socle ; puis le socle des applications avec Image et Vidéo, les diaporamas, les applications web (page web, YouTube, RSS), les petites applications (date et heure, météo, texte, QR code, compte à rebours, citation), puis bandeau et coin.

## Questions ouvertes
1. Liste des applications de la V1 : celle ci-dessus (« garder ») te convient-elle ?

## Règles
### Image et Vidéo (maquette `applications-image-video.html`, validée le 2026-12-02)
Toutes les options sont visibles : pas de mode Expert dans ces fenêtres (rappel de l'utilisateur du 2026-12-02).

1. Image et Vidéo sont deux applications. Un contenu de l'une ou de l'autre porte exactement un média de son type. Plusieurs images ou vidéos à la suite : applications Diaporama (brique suivante).
2. La fenêtre d'ajout choisit un seul média : la coche passe d'une vignette à l'autre, un double-clic ajoute tout de suite. Le contenu est ajouté avec les réglages par défaut ; on le règle ensuite en cliquant dessus (décisions 1 et 2).
3. Image : durée de 1 s à 60 min, durée par défaut de l'organisation à l'ajout.
4. Vidéo : pas de durée saisie. Durée = (fin − début de l'extrait) × nombre de lectures, de 1 s à 60 min (décision 5). L'extrait se règle à la seconde, au moins 1 s ; par défaut toute la vidéo, ou ses 60 premières minutes si elle est plus longue. Lire de 1 à 10 fois.
4 bis. La barre de l'extrait (maquette `applications-video-scenes.html`, validée le 2026-12-03, 9 décisions telles que recommandées) montre 10 images de la vidéo prises à intervalles égaux, sur 56 pixels de haut ; ce qui est hors de l'extrait est assombri. En glissant une poignée, une bulle donne le temps à la seconde et l'aperçu s'arrête sur l'image de cet instant (« Début de l'extrait · 0:12 »). Pendant que l'aperçu joue, un trait blanc suit la position. Un clic dans la barre, hors des poignées, place l'aperçu à cet instant sans changer l'extrait. Sans ces images (vidéo dont elles n'ont pas pu être faites, ou pas encore faites), la barre reste un dégradé, sans message.
5. Cadrage : « entière » (par défaut) ou « remplir l'écran ». Entière : fond flouté (par défaut pour une image), noir (par défaut pour une vidéo) ou une couleur, parmi huit couleurs de la charte ou un code `#RRGGBB` (décisions 3 et 9). Remplir : un point à garder, choisi d'un clic sur l'image (par défaut le centre), utilisé par tous les formats d'écran.
6. Mouvement (Image) : aucun (par défaut), zoom avant ou zoom arrière, lent et léger (8 %) sur toute la durée (décision 4).
7. Son (Vidéo) : coupé par défaut ; volume de 1 à 100 % du volume de l'appareil (décision 6). Le player essaie de jouer le son ; si l'appareil le refuse (navigateur sans clic préalable), la vidéo passe sans son.
8. Période de diffusion : du… au…, dates incluses, à l'heure de l'écran (décision 7). Hors période, le contenu est sauté. Si aucun contenu n'est dans sa période, l'écran neutre s'affiche. La page de la liste montre la boucle complète.
9. Nom dans la liste : par défaut le nom du média, 60 caractères au plus ; indépendant de la médiathèque (décision 8).
10. « Changer d'image… » / « Changer de vidéo… » rouvre la fenêtre de choix et garde les autres réglages ; pour une vidéo, l'extrait revient à toute la nouvelle vidéo.
11. La fenêtre d'un contenu enregistre avec « Enregistrer » ; un message s'affiche en haut. « Annuler » ferme sans rien changer (décision 10). Un réglage refusé l'est avec sa raison sous le champ, et rien n'est enregistré.
12. Sous le nom d'un contenu, la liste résume ce qui n'est pas réglé par défaut (Remplir, Zoom avant, extrait, nombre de lectures, son, période).
13. Lecteur : fenêtre en lecture seule, réglages listés, un seul bouton Fermer.
14. Ordre des réglages dans la fenêtre, de haut en bas (demande de l'utilisateur du 2026-12-03). Image : image, nom dans la liste, durée, période de diffusion, mouvement, cadrage. Vidéo : vidéo, nom dans la liste, son, extrait (avec début et fin), lire, période de diffusion, cadrage. La fenêtre en lecture seule suit le même ordre.


### Applications de l'entreprise (maquette `parametres-applications.html`, validée le 2026-12-03, 9 décisions telles que recommandées ; ADR 0019)
15. Réglages > Applications liste les applications installées dans Linkivi, groupées comme dans la colonne des listes (Médias : Image, Vidéo), chacune avec sa pastille de couleur, ce qu'elle fait et où elle sert (« Dans 14 contenus · 4 listes », brouillons des listes).
16. Le propriétaire et les administrateurs activent ou désactivent une application pour toute l'entreprise, avec un interrupteur. Une application activée d'office : toutes, pour une nouvelle entreprise. Les éditeurs et les lecteurs voient la liste avec « Activée » ou « Désactivée », sans interrupteur ni bouton Ajouter.
17. Désactiver une application qui sert déjà demande une confirmation qui donne le nombre de contenus et de listes ; sans contenu, c'est immédiat. Une application désactivée n'est plus proposée dans la colonne des listes et son adresse d'ajout est refusée ; les contenus déjà placés continuent de passer et restent modifiables.
17 bis. **Règle de toutes les applications** (demande de l'utilisateur du 2026-12-05) : ce qu'une application apporte ailleurs que dans la colonne des listes (son widget dans Réglages > Widgets et dans la fenêtre d'un écran, son élément dans l'outil de composition) n'est **visible et activable que si l'application est installée** ; sinon c'est masqué partout, sans ligne « Bientôt ». Flux RSS est installée et activée d'office, comme Image, Vidéo et les diaporamas (même demande).
17 ter. **Applications à installer** (utilisateur, 2026-12-08) : Image, Vidéo, Diaporama d'images, Diaporama de vidéos, Composition et Flux RSS sont installées en standard pour toutes les offres, Free comprise (`facturation.md`, règle 3). Toute autre application s'installe et se désinstalle **dans le Store** seulement (fiche : « Installer », puis « Désinstaller » en rouge), et Réglages > Applications ne montre que les applications installées, chacune avec son interrupteur. La première est **Météo** (règles 61 à 70) ; « Découpage d'écran » a été supprimée, le découpage des scènes étant inclus dans Essentiel et Pro (`scenes.md`, règles 1 et 2). Une scène dans une liste n'est pas une application (`scenes.md`, règle 18).
18. « Ajouter une application » ouvre le **Store** (maquette `applications-catalogue.html`, validée le 2026-12-03, 9 décisions telles que recommandées ; titre « Store » et bouton « Installer » demandés le même jour), dans la grande fenêtre d'ajout :
    - à gauche, la recherche et les rubriques avec leur nombre : Toutes, Installées, puis Médias, Réseaux sociaux, Documents, Web et infos (les widgets ont leur onglet, règle 19) ; sur téléphone, des pastilles qui défilent ;
    - en tête de « Toutes », une application **à la une** (aujourd'hui Flux RSS), changée à chaque nouveauté, jamais payante ni publicitaire ;
    - une carte par application : un **aperçu à l'écran** en miniature sur fond noir (ce qu'elle affiche), sa pastille, son nom, ce qu'elle fait, trois repères courts (hors ligne, compte demandé, fréquence de mise à jour, son) et son état : **Installée** (avec où elle sert), **Disponible** (bouton **Installer**) ou **Bientôt** (sans bouton, carte atténuée). Les applications prévues : diaporama d'images, diaporama de vidéos, LinkedIn, Instagram, Google Docs, Google Slides, page web, YouTube, flux RSS ;
    - un clic sur une carte ouvre sa **fiche** à droite, dans la même fenêtre : grand aperçu, ce qu'elle affiche, repères, réglages proposés ; « Gérer dans Réglages » pour une installée, « Installer » pour une disponible ;
    - « Installer » active l'application pour toute l'entreprise (règle 16 : propriétaire et administrateurs ; les autres voient l'état sans bouton). Une application désactivée est « Disponible » ;
    - une recherche sans résultat le dit.
19. Réglages > Widgets liste les widgets de base comme l'onglet Applications liste les applications (maquette `widgets-par-ecran.html`, validée le 2026-12-04, piste A et 10 décisions telles que recommandées ; elle remplace le Store des widgets) : pastille, nom, ce qu'il fait, où il sert (« Sur 3 écrans sur 7 », « Sur aucun écran ») et un **interrupteur** à droite. Pas de bouton « Ajouter un widget ». Les widgets à venir suivent sous « Bientôt », sans interrupteur. Le Store des applications ne mène pas aux widgets.

### Widgets (maquette `widgets-par-ecran.html`, validée le 2026-12-04)
20. Un **widget** est une petite information posée sur les écrans, par-dessus ce qu'ils diffusent ; il n'est pas dans une liste et reste à l'écran pendant que les contenus passent. Widgets de base : **Date et heure**, **Texte défilant**, **Message** ; **Météo** (règles 66 et 67), montré seulement si l'application Météo est installée ; **Logo**, **QR code** (brique suivante, avec la fabrication des QR codes) ; **Flux RSS** (règles 58 à 60 ; ex « Actualités »), montré seulement si l'application Flux RSS est installée (règle 17 bis) ; **Compte à rebours** plus tard, « Bientôt » d'ici là.
21. **Activer** un widget le propose dans la fenêtre de chaque écran ; aucun n'est activé pour une nouvelle entreprise. On l'**ajoute écran par écran**, dans l'onglet « Widgets » de la fenêtre d'un écran (`ecrans.md`, règle 49) : il n'y a pas de « tous les écrans » ni de zones, et un écran connecté plus tard n'a aucun widget.
22. **Couper** un widget qui sert sur des écrans demande une confirmation qui les nomme ; il quitte ces écrans au prochain « Publier », et ses réglages sur chaque écran sont gardés : réactivé, il revient tel quel. Sans écran, c'est immédiat.
23. Chaque widget se règle **pour l'écran** : un écran a au plus un widget de chaque sorte, et chacun a ses propres réglages. **Place** : un des quatre coins (par-dessus ce qui est diffusé) ou un **bandeau** en haut ou en bas, qui prend sa place : ce qui est diffusé se réduit au-dessus ou au-dessous, rien n'est caché. Une place n'a qu'un widget : on ne peut pas poser un widget sur une place qu'un autre widget de l'écran occupe.
24. **Taille** : S, M (par défaut) ou L, en proportion de l'écran, la même en paysage et en portrait ; un bandeau a une seule taille. Dans un bandeau, la date et l'heure ou le message s'alignent **à gauche** (par défaut), **au centre** ou **à droite** (demande du 2026-12-04) ; le texte défilant défile sur toute la largeur. **Apparence** : sombre (par défaut, fond noir translucide), clair (fond blanc translucide) ou couleur (fond Nuit de la charte).
25. **Date et heure** : numérique ou à aiguilles ; date sans, courte (« jeu. 3 déc. ») ou longue (« jeudi 3 décembre ») ; heure sur 24 h ou 12 h. À l'heure de l'entreprise (son fuseau), même sans réseau. Place : un coin ou un bandeau ; par défaut en bas à droite.
26. **Texte défilant** : texte de 1 à 500 caractères, une ligne vide sépare les messages ; étiquette facultative de 20 caractères au plus (« Infos »), en orange au début du bandeau ; vitesse lente, normale ou rapide. Place : un bandeau seulement ; par défaut le bandeau du bas.
27. **Message** : une phrase fixe de 1 à 80 caractères. Place : un coin ou un bandeau ; par défaut en bas à gauche.
28. Un widget qu'on allume sur un écran prend ses réglages par défaut, à la première place libre qui lui convient (la sienne d'abord). S'il n'y a plus de place libre pour lui, il ne peut pas être allumé et la raison est donnée.
29. **Copier sur d'autres écrans** : depuis un widget d'un écran, on coche d'autres écrans ; le widget y est ajouté (ou remplacé) avec les mêmes réglages. Un écran où sa place est prise par un autre widget est laissé de côté, et le message le dit.
30. Un changement de widget (activer, couper, ajouter sur un écran, régler, copier) attend **« Publier »** comme tout ce qui change sur les écrans : les écrans concernés passent « À publier ».
31. Droits : propriétaire et administrateurs activent ou coupent les widgets dans Réglages ; éditeurs et lecteurs voient la liste avec « Activé » ou « Coupé », sans interrupteur. Ceux qui peuvent modifier un écran ajoutent et règlent ses widgets, et ne copient que vers les écrans qu'ils peuvent modifier.
32. Les widgets réglés avant cette version sont repris : chacun est posé, avec ses réglages, sur les écrans qu'il visait et où il n'était pas coupé (le plus ancien garde une place disputée, et un seul de chaque sorte par écran) ; les sortes ainsi posées sont activées.

### Diaporama images et Diaporama vidéos (maquette `applications-diaporamas.html`, validée le 2026-12-04 avec les 13 recommandations ; réglages par élément : maquette `applications-diaporamas-alignes.html`, validée le 2026-12-11 avec les 12 recommandations)
33. Deux applications du groupe Médias, **Diaporama images** et **Diaporama vidéos**, activées d'office pour toutes les entreprises comme Image et Vidéo (règle 16) ; pour mélanger images et vidéos, la liste suffit. Un diaporama est **un contenu** de la liste : de 1 à 100 médias, **60 minutes au plus** comme tout contenu ; au-delà, c'est refusé (« Le diaporama dure plus de 60 minutes. »).
34. **Ajout en choix multiple** : la grande fenêtre d'ajout laisse cocher plusieurs médias ; l'ordre des clics donne l'ordre du diaporama (un numéro sur chaque média, le pied dit « 3 sélectionnées · 10 s chacune · 0:30 »). « Créer le diaporama » le pose aussitôt avec les réglages par défaut (images 10 s ou la durée de l'entreprise, vidéos entières) et le nomme « Diaporama d'images du 4.12.2026 ». Le bouton « Ajouter » de la fenêtre du diaporama rouvre ce choix : les médias déjà présents sont laissés de côté, les autres vont à la fin.
35. **Ligne dans la liste** : miniature du premier média, nom, étiquettes (« 3 images », « 10 s chacune » tant qu'aucune image n'a sa durée, « Au hasard », transition, mouvement, « Remplir », son, période, « Réglages par élément » dès qu'un élément a un réglage propre) et durée totale ; pas de champ − valeur + dans la ligne, la durée se règle dans la fenêtre.
36. **Images** : une durée de départ pour toutes (de 1 s à 60 min, comme règle 3) ; une image peut avoir la sienne (règle 40 bis). Durée du contenu = somme des durées des images.
37. **Vidéos** : un extrait par vidéo (début et fin, 1 s au moins et la fin de la vidéo au plus) réglé sur la bande d'images avec ses poignées, comme l'application Vidéo (règle 4 bis), et « Lire » de 1 à 10 fois (1 par défaut). Durée du contenu = somme des extraits × lectures. Un extrait vide ou au-delà de la fin est refusé sous le champ de sa vidéo ; la fenêtre s'ouvre sur elle, sa vignette est rouge, rien n'est enregistré.
38. **Ordre** : « Dans l'ordre » (par défaut) ou « Au hasard » ; au hasard, les médias du diaporama sont mélangés à chaque tour de la liste, jamais avec le même premier média que la fin du tour d'avant.
39. **Transition** : images, « Fondu » (par défaut), « Glisser » ou « Aucune » ; vidéos, « Aucune » (par défaut) ou « Fondu au noir ». Pas d'autre transition.
40. **Cadrage et mouvement** de départ : « Image entière » sur un fond (flou, noir, couleur) ou « Remplir l'écran » autour d'un **point à garder par élément**, choisi sur l'élément (vignette ou clic sur l'aperçu) ; mouvement des images : aucun, zoom avant, zoom arrière ou **alterné** (avant, arrière, avant…), « alterné » seulement pour tout le diaporama.
40 bis. **Chaque élément a au moins les réglages de l'application seule** (demande du 2026-12-11) : une vidéo a son, volume, extrait, « Lire N fois », période et cadrage comme l'application Vidéo ; une image a durée, période, mouvement et cadrage comme l'application Image ; pas de nom dans la liste par élément (seul le diaporama en a un). « Tout le diaporama » donne les **valeurs de départ** de durée, son, cadrage et mouvement : un élément les suit (« Comme le diaporama ») jusqu'à ce qu'on en change un sur lui (point orange « Modifié · Rétablir », point orange sur sa vignette) ; changer une valeur de départ change tous les éléments, sauf ceux qui ont ce réglage modifié. « Rétablir » rend la valeur de départ. Ordre, transition et nom restent ceux du diaporama.
40 ter. **Fenêtre** : grande fenêtre, réglages à gauche, aperçu à droite (Paysage / Portrait quand la liste passe sur les deux) ; sous l'aperçu, une **bande de vignettes** : « Tout le diaporama » (nombre et durée totale), chaque élément (numéro, durée, point orange s'il a un réglage propre), puis « + Ajouter ». Un clic sur une vignette ouvre ses réglages à gauche (« ‹ Tout le diaporama » pour revenir) ; on la glisse pour changer l'ordre. Un élément a « Changer de vidéo… » / « Changer d'image… » (le nouveau média prend sa place et ses réglages ; l'extrait revient à toute la nouvelle vidéo, règle 10) et « Retirer du diaporama » en rouge, sans confirmation (« Annuler » suffit) ; « Retirer de la liste » en bas retire le diaporama entier.
41. **Son** des vidéos : coupé au départ, sinon un volume de 1 à 100 % ; une vidéo peut avoir le sien (règle 40 bis).
42. **Nom** dans la liste (facultatif, 60 caractères au plus) et **période de diffusion** (règle 8), comme Image et Vidéo ; mêmes règles de refus (règle 11).
42 bis. **Période d'un élément** : un élément peut avoir ses propres dates ; il passe seulement les jours de sa période et de celle du diaporama, les deux ; hors de ces jours il est sauté et le diaporama continue.
43. **Publication** : un diaporama est publié comme une suite de contenus Image ou Vidéo, un par média et dans l'ordre, que le player lit sans rien savoir du diaporama ; chacun porte ses propres réglages ou les valeurs de départ (durée, extrait × lectures, son, cadrage, mouvement, jours de la règle 42 bis) et la transition de son diaporama, et « au hasard » est dit par un nom de série commun (`shuffle`) que le player mélange (`player-v1`, `transition` et `shuffle`, sans changement du contrat). Le mouvement « alterné » est réglé à la publication (rang pair : zoom avant, impair : zoom arrière).
44. **Même présentation que l'application seule** (remplace la fenêtre compacte du 2026-12-04) : les réglages d'un élément sont les champs mêmes des fenêtres Image et Vidéo, titre au-dessus, dans le même ordre (règle 14) ; « Tout le diaporama » suit la même présentation.
45. Un média d'un diaporama compte comme utilisé (`medias.md`, règle 9) ; « Remplacer » un média le change aussi dans les diaporamas.

### Flux RSS (maquette `applications-flux-rss.html`, validée le 2026-12-05 avec les 15 recommandations ; ADR 0024)
46. Un même **flux RSS** sert de trois façons : l'application **Flux RSS** dans une liste (pleine page), le **widget Flux RSS** en bandeau (règles 58 à 60), l'élément **Flux RSS** de l'onglet « Dynamique » de l'outil de composition (`compositions.md`, règles 11 bis et 11 ter). Partout le même nom, la même pastille orange (#F2541B), la même vérification de l'adresse, les mêmes messages et le même rendu des articles.
47. Flux RSS est **installée et activée d'office** pour toutes les entreprises, comme Image et Vidéo (demande du 2026-12-05), dans le groupe **Web et infos** de la colonne des listes. Dans le Store, elle est « Installée » ; « À la une » passe à Page web (décision 15).
48. **Adresse** : http ou https, 500 caractères au plus, d'un flux RSS 2.0, RSS 1.0 ou Atom. « Vérifier » lit le flux tout de suite et montre son titre, le nombre d'articles et sa dernière mise à jour (« 12 articles · mis à jour il y a 8 min »). Refus sous le champ : « Adresse à corriger. » (mal écrite), « Ce lien n'est pas un flux RSS. », « Flux injoignable. » avec « Réessayer ». Un flux trouvé mais vide est accepté (« Aucun article pour l'instant »). On ne peut pas enregistrer sans adresse correcte ; un flux injoignable au moment d'enregistrer est accepté (il sera relu).
49. **Sécurité** (pas un choix) : le serveur ne lit que des adresses publiques — jamais une adresse privée, locale, de liaison ou de métadonnées, redirections comprises (5 au plus) ; 10 secondes et 2 Mo au plus par flux, 5 Mo par image ; le XML est lu sans DTD ni entité externe ; le HTML des articles est retiré (texte seul). Les flux protégés par mot de passe sont hors V1.
50. **Article** : titre, résumé (texte seul, 300 caractères au plus, coupé au mot), date, nom de la source (titre du flux), lien, image (pièce jointe image, vignette `media:`, sinon la première image du texte). Les plus récents d'abord, 20 au plus gardés. Date montrée en relatif : « à l'instant », « il y a 5 min », « il y a 2 h », « hier », puis « 3 déc. ».
51. **Mise à jour** : le serveur relit un flux au plus toutes les 15 minutes, quand un écran ou le back-office le demande ; les écrans redemandent leurs flux toutes les 15 minutes, **sans « Publier »** (décision 5). Changer l'adresse ou un réglage attend « Publier », comme tout changement.
52. **Sans réseau ou flux en panne**, l'écran garde les derniers articles reçus et leurs images (les 20 derniers, décision 7). Un flux qui n'a jamais rien donné, ou vide : l'application est **sautée** (le contenu suivant passe), le widget se **masque** (le contenu reprend sa place), l'élément de composition reste **vide** (décision 6). Après une heure sans réponse, la ligne de la liste le dit en rouge : « Flux injoignable depuis 2 h ».
53. **Fenêtre de l'application** (grande fenêtre, réglages à gauche, aperçu à droite avec Paysage / Portrait, dans cet ordre) : adresse et « Vérifier » ; nom dans la liste (titre du flux par défaut, 60 caractères) ; **présentation** en trois cartes : « Un article à la fois » (par défaut), « Liste des titres », « Titre sur image » (décision 4) ; **articles** de 1 à 20 (5 par défaut) ; **durée par article** (1 s à 60 min, 10 s par défaut) avec le total « 5 × 10 s = 0:50 » ; **afficher** l'image, le résumé, la date, la source (tous cochés) ; **QR code vers l'article**, coupé par défaut (décision 8) ; **apparence** sombre (par défaut), claire ou couleur (Nuit), comme les widgets ; période de diffusion (règle 8). L'aperçu montre les vrais articles du flux vérifié.
54. **Durée du contenu** = nombre d'articles × durée par article, 60 minutes au plus (décision 10) ; si le flux a moins d'articles, l'écran passe plus tôt au contenu suivant. En « Liste des titres », chaque titre est mis en avant à son tour pendant sa durée. En « Titre sur image », un article sans image passe en texte seul.
55. **Ligne dans la liste** : pastille du flux, nom, étiquettes (« 5 articles », la présentation, « 10 s chacun », QR code, apparence si elle n'est pas sombre, période) et durée ; pas de champ de durée dans la ligne.
56. **Chaque usage garde sa propre adresse** : pas de bibliothèque de flux (décision 9).
57. **Couper l'application** (Réglages > Applications) quand elle sert demande une confirmation qui compte les contenus et les listes, puis nomme les écrans de son widget et les compositions qui ont l'élément ; ses contenus, son widget et ses éléments quittent les écrans au **prochain « Publier »** (les listes et les écrans concernés passent « À publier »), leurs réglages sont gardés pour une réinstallation (décision 14 ; exception à la règle 17). Coupée, son widget et son élément « Dynamique » disparaissent du back-office (règle 17 bis).
58. **Widget Flux RSS** : il apparaît dans Réglages > Widgets seulement si l'application est installée, interrupteur **coupé** au départ comme tout widget (décision 13). **Bandeau seulement**, en bas par défaut, jamais dans un coin (décision 3).
59. Réglages du widget, à gauche dans l'onglet Widgets d'un écran : adresse et « Vérifier », étiquette facultative (20 caractères, en orange au début du bandeau ; sans étiquette, la pastille RSS ouvre le bandeau), nombre de titres (1 à 20, 10 par défaut), séparateur (point •, tiret —, barre |), heure de l'article (non par défaut). Sous l'aperçu : place **En haut / En bas** (décision 12, aussi pour le texte défilant), vitesse lente / normale / rapide, apparence. Les titres défilent sur toute la largeur, puis reprennent au début.
60. Un bandeau déjà pris (par le texte défilant ou un autre widget) est montré rouge et barré, comme pour les autres widgets (règle 23).

### Météo (maquette `applications-meteo.html`, validée le 2026-12-11 avec les 16 recommandations et les icônes du ciel dans le bandeau ; ADR 0030 et 0031)
61. **Installée depuis le Store** (règle 17 ter) : Météo est « Disponible » dans la rubrique Web et infos ; « Installer » sur sa fiche l'installe **pour l'entreprise seulement** (propriétaire et administrateurs). Installée, elle apparaît dans Réglages > Applications avec son interrupteur, et son widget dans Réglages > Widgets, **coupé** au départ comme tout widget. Elle n'a pas encore de contenu dans les listes (page entière : brique suivante).
62. **Pas dans l'offre Free** (`facturation.md`, règle 3) : sa carte et sa fiche disent « Pas dans l'offre Free » avec un cadenas, sans bouton ; une installation forcée est refusée par le serveur (« « Météo » n'est pas dans l'offre Free. »).
63. **Désinstaller** (bouton rouge de la fiche) demande une confirmation : l'application n'est plus proposée et son widget quitte les écrans qui l'ont au **prochain « Publier »** (ces écrans passent « À publier ») ; les réglages du widget sur chaque écran sont gardés pour une réinstallation.
64. **Source** : les prévisions de MET Norway (institut météorologique norvégien, gratuit, usage commercial permis, licence CC BY 4.0) ; Open-Meteo est écarté (gratuit pour un usage non commercial seulement). Le serveur seul interroge MET Norway, jamais l'écran ni le navigateur. Le crédit « Données MET Norway · lieux © OpenStreetMap » figure sous les réglages du widget.
65. **Lieu** : on écrit le nom d'une ville ou d'un village et on clique **« Rechercher »** (ou Entrée) — jamais de recherche pendant la frappe ; 5 lieux au plus, chacun avec sa région et son pays (« Saint-Martin — Valais, Suisse ») ; un clic le choisit, « Changer » en cherche un autre. Messages : « Aucun lieu trouvé. Essayez un autre nom. », « La recherche ne répond pas. Réessayez dans un moment. ». Sans lieu, un widget allumé est refusé : « Choisissez le lieu de la météo (onglet Widgets). ». La recherche passe par Nominatim (OpenStreetMap), une recherche par seconde au plus, les réponses gardées un jour.
66. **Réglages du widget**, à gauche dans l'onglet Widgets d'un écran : lieu ; **nom sur l'écran** (le nom du lieu, modifiable, 20 caractères au plus ; vide : pas de nom) ; **afficher** « Maintenant » (par défaut) ou « Et 3 jours » ; **min. et max.** du jour (oui par défaut) ; **vent** (non par défaut) ; **unités** °C · km/h (par défaut) ou °F · mph. Sous l'aperçu : place (un coin, en bas à droite par défaut, ou un bandeau), taille S, M, L dans un coin, alignement dans un bandeau, apparence.
67. **Ce que l'écran montre** : l'icône du ciel en couleur (8 ciels : dégagé, voilé, nuageux, brouillard, pluie, pluie et neige, neige, orage ; la lune au lieu du soleil la nuit), la température arrondie, le nom, le min. et le max. du jour, le vent. Avec « Et 3 jours », les 3 jours suivants, chacun avec son jour court (« sam. »), **son icône** et sa température maximale. **Dans un bandeau**, tout est sur une ligne et chaque jour garde son icône (demande de l'utilisateur du 2026-12-11).
68. **Mise à jour** : le serveur lit les prévisions d'un point au plus quand MET Norway le permet (son « Expires », entre 10 minutes et 2 heures, 30 minutes par défaut), une fois pour toutes les entreprises qui ont le même point (coordonnées arrondies à 2 décimales, environ 1 km) ; les écrans redemandent leurs prévisions toutes les 30 minutes **sans « Publier »**. Changer le lieu ou un réglage attend « Publier ». Un écran ne reçoit que les prévisions d'un lieu qu'il affiche.
69. **Sans réseau**, l'écran garde les dernières prévisions reçues (48 heures heure par heure, puis par 6 heures jusqu'à 9 jours) et prend l'heure en cours ; rien ne dit « hors ligne » au public. Sans prévision pour l'heure en cours (jamais reçue ou toutes passées), le widget se **masque** et le contenu reprend sa place. MET Norway en panne : le serveur garde les dernières prévisions et réessaie après 10 minutes.
70. **Jours** à l'heure de l'entreprise (son fuseau) : le min. et le max. des heures du jour, le ciel de l'heure la plus proche de 13 h.

## Parcours
### P1 — Régler une image
Éditeur : liste « Bienvenue » → + de l'application Image → choisir « Façade » → Ajouter → ouvrir « Façade » → Remplir l'écran, zoom avant, période du 1er au 31 décembre → Enregistrer → la ligne montre « Remplir », « Zoom avant » et la période.

### P2 — Régler une vidéo
Éditeur : + de l'application Vidéo → choisir « Visite des locaux » (2:15) → ouvrir → extrait de 0:20 à 1:50, lire 2 fois, son à 70 % → Enregistrer → la durée du contenu est 3:00.

### P3 — Faire un diaporama
Éditeur : + de l'application Diaporama images → cocher « Salle », « Façade », « Hall » dans cet ordre → Créer le diaporama (30 s, « 3 images ») → ouvrir → avancer « Façade », 5 s par image, transition « Glisser » → Enregistrer → la ligne dit « 3 images », « 5 s chacune » et dure 0:15 ; l'écran montre les images l'une après l'autre. Avec Diaporama vidéos : un extrait par vidéo, la ligne dure la somme.

### P4 — Ajouter un flux RSS
Éditeur : + de l'application Flux RSS → coller l'adresse → Vérifier (« 12 articles ») → « Liste des titres », 5 articles, 10 s → Ajouter à la liste → la ligne dit « 5 articles », « Liste des titres », « 10 s chacun » et dure 0:50 ; après Publier, l'écran montre les titres, et les nouveaux articles arrivent sans republier.

## Cas limites et erreurs
- Durée d'image hors limites, extrait vide ou inversé, durée de vidéo calculée au-delà de 60 min, date de fin avant la date de début, date mal écrite, couleur mal écrite, nom trop long : refusé sous le champ, rien n'est enregistré.
- Vidéo encore en conversion : visible mais pas proposée dans la fenêtre de choix.
- Diaporama : aucun média gardé, plus de 100 médias, durée totale au-delà de 60 min, extrait invalide : refusé sous la liste ou dans la fenêtre d'ajout, rien n'est enregistré. Un média supprimé de la médiathèque ne peut pas l'être tant qu'un diaporama l'utilise.
- Flux RSS : adresse vide ou mal écrite, pas un flux, nombre d'articles ou durée hors limites, total au-delà de 60 min : refusé sous le champ, rien n'est enregistré. Flux énorme, trop lent, en boucle de redirections ou sur une adresse interne : « Flux injoignable. ». Article sans titre : ignoré. Flux en panne après l'ajout : l'écran garde les derniers articles (règle 52).
- Les dates s'écrivent jour, mois, année (« 1.12.2026 » ; « 1/12/2026 » et « 2026-12-01 » sont acceptés).

## Écarts avec la maquette
- Le flou d'une vidéo est fait d'une image de la vidéo, prise au début de l'extrait, et non de la vidéo qui défile.
- Diaporamas : l'extrait d'une vidéo se règle avec deux champs « début » et « fin » par vidéo, sans la bande d'images de la maquette ; la ligne montre la miniature du premier média, sans mosaïque ni nombre sur l'image ; la pastille « Nouveau » de la colonne n'est pas faite.
- Flux RSS : la pastille « Nouveau » de la colonne et de Réglages > Widgets n'est pas faite (comme pour les diaporamas).
- Météo : la confirmation de « Désinstaller » ne nomme pas les écrans qui ont le widget (le module des listes ne lit pas les écrans) ; ces écrans passent bien « À publier ». Le lieu par défaut (la ville de l'adresse de l'entreprise, décision 5) n'est pas fait : l'entreprise n'a pas encore d'adresse. L'aperçu de la carte du Store reste un dessin fixe.
- Widget Flux RSS : pas de bouton « Vérifier » séparé dans l'onglet Widgets ; l'adresse est contrôlée à « Enregistrer » (pas un flux ou mal écrite : refusée ; injoignable : acceptée) et la ligne d'état (titre du flux, nombre d'articles) s'affiche après l'enregistrement. La confirmation de Réglages > Applications compte les contenus et les listes mais ne nomme pas encore les écrans qui ont le widget ; ces écrans passent bien « À publier ».
- Le réglage du son par écran n'existe pas encore : le son d'un contenu est joué partout où l'appareil le permet.

## Droits
Propriétaire, Administrateur et Éditeur : créent et configurent des contenus d'applications. Lecteur : voit seulement. Seuls Propriétaire et Administrateur gèrent les comptes connectés, qui relèvent des réglages.

## Dépendances
Dépend de : `medias`, `connexions` (pour les applications à compte). Expose : types de contenus à `listes` et `compositions`, rendus au player.

## Hors périmètre
- Réseaux sociaux
- Football
- Versions d'applications

## Vérifications réelles
- Météo réelle (MET Norway et Nominatim) depuis le serveur de prod ; un vrai écran hors ligne 24 h garde la météo ; widget taille S lisible à 3 m
- YouTube : vidéos qui refusent l'intégration
- Flux RSS : de vrais flux (presse, site d'entreprise, Atom) lus depuis le serveur de prod ; hors ligne, un vrai écran garde les articles et leurs images ; la mise à jour arrive en moins de 20 minutes sans republier
- Diaporamas : sur un vrai téléviseur et sur Android TV, les transitions « Glisser » et « Fondu au noir » sont fluides ; un diaporama de dix vidéos s'enchaîne sans noir long ni saccade (lecture matérielle) ; hors ligne, toutes les images et vidéos du diaporama sont déjà sur l'appareil
