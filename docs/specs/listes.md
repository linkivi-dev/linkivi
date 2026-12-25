# Listes de lecture et publication

- **Statut** : validée le 2026-11-30 (tranche verticale)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert
- **Maquettes** : `maquettes/listes-lecture.html` (validée le 2026-11-30)

## But
Composer ce qui passe sur les écrans, le vérifier, puis le publier explicitement : rien ne s'affiche tant qu'on n'a pas publié.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Brouillon et version publiée ; le player ne lit jamais le brouillon | garder |  |
| Contenus ordonnés, glisser-déplacer, durée en minutes et secondes, durée de la boucle | garder |  |
| Bouton « Publier » explicite, orange avec le nombre d'écrans quand il y a quelque chose à publier | garder |  |
| Publication par écran, par zone, par aire, programmée, depuis plusieurs pages | simplifier | Un seul modèle : publier une liste la publie sur tous ses écrans ; une seule fenêtre de publication. |
| Publication programmée | garder | Au niveau des écrans, comme « Publier » (demande du 2026-12-03) : `ecrans.md`, règles 20 à 30. |
| Période de diffusion d'un contenu (du… au…) | garder |  |
| Transitions entre contenus (catalogue) | simplifier | Un fondu ; pas de catalogue en V1. |
| Page d'une liste en trois onglets : fil, aperçu, publication | garder |  |
| Aperçu (simulateur) avec le même rendu que le player | garder | Réutilise le player web ; sert aussi aux tests E2E. |
| Dossiers de listes | simplifier | Repris le 2026-12-11 : un niveau, comme Médias (`interface.md`, règles 17 à 30). |
| « Ajouter au fil » : seulement les applications installées, import d'un média depuis le fil | garder |  |
| Copie d'un contenu d'application, durée par défaut | garder |  |
| Liste au format portrait (carrousel portrait, aperçu au format) | garder |  |
| Relecture par l'IA avant publication | abandonner | Hors V1, voir `ia.md`. |
| Pastilles « à publier » dans le menu, rebond de ce qui est nouveau | simplifier | Un seul indicateur « N écrans à publier ». |
| Approbation avant publication | abandonner | Hors V1, voir `approbation.md`. |

## Règles
Deuxième PR de la tranche verticale (découpage dans `players.md`) : règles 1 à 12, avec l'application Image comme seule application. L'application Vidéo est arrivée le 2026-12-01 (ADR 0012). Les règles 13 à 15 viennent plus tard.

### Liste et contenus
1. Une liste a un nom (obligatoire, 60 caractères au plus) et une suite ordonnée de contenus. Un contenu est une application insérée dans la liste avec ses réglages ; ce sont les applications qui contiennent les médias (décision du 2026-11-30). Un diaporama est un seul contenu qui porte plusieurs médias (`applications.md`, règle 33). Un contenu appartient à sa liste : le modifier ne change pas les autres listes. Les applications sont **Image** (une image de la médiathèque) et **Vidéo** (une vidéo convertie de la médiathèque, jouée sans son).
2. Chaque contenu a une durée, de 1 seconde à 60 minutes, saisie dans un seul champ : « 1:30 » (minutes et secondes) ou « 90 » (secondes) ; les boutons − et + changent la durée de 5 secondes. La durée d'une image se change aussi directement dans sa ligne (champ − valeur +), enregistrée dès qu'on s'arrête ou qu'on quitte le champ ; celle d'une vidéo se règle dans sa fenêtre. Sous la durée, « dès 1:20 » n'apparaît que pour un contenu qui ne commence pas à 0:00 (demande du 2026-12-02). Un contenu Image ajouté prend la durée par défaut de l'organisation ; la durée d'un contenu Vidéo est calculée à partir de son extrait et de son nombre de lectures (règle 4 d'`applications.md`, décision du 2026-12-02).
3. La page d'une liste a, à droite, la colonne des applications activées pour l'entreprise (Image, Vidéo, Diaporama images et Diaporama vidéos ; `applications.md`, règles 15 à 17 et 33), avec en pied « Gérer les applications » pour le propriétaire et les administrateurs. Le bouton + d'une application ajoute à la fin de la liste ; glisser l'application ajoute à l'endroit du dépôt : toute la hauteur de la page reçoit l'application (au-dessus des contenus elle va en premier, en dessous en dernier), pas seulement les lignes (utilisateur, 2026-12-08). Pendant le glisser, l'application suit le pointeur en continu, avec un léger amorti. Sur les 200 premiers pixels après la colonne, sa tuile s'efface et la nouvelle ligne complète apparaît en grandissant depuis la taille de la tuile, puis s'aligne sur la liste. Elle a le dessin des lignes de la liste (poignée, numéro, pastille de l'application à la place de la vignette, titre provisoire « Nouvelle image », « Nouvelle vidéo »…, type, durée « — » et « dès » de sa place), reste horizontale, sans contour, avec une ombre douce. Les contenus glissent d'un cran (0,25 s, courbe douce) pour lui ouvrir la place dès que la ligne est à moitié formée (100 pixels après la colonne), et se renumérotent. Lâchée, elle se pose dans sa place en glissant puis la fenêtre d'ajout s'ouvre ; lâchée plus tôt ou hors de la page, elle disparaît en fondu ; Échap annule ; la page défile près des bords. Le bouton + fait partir la même ligne de la tuile jusqu'à la fin de la liste avant d'ouvrir la fenêtre d'ajout. De retour dans la liste, la nouvelle ligne arrive avec ce même dessin puis se fond dans la liste en 1 s ; elle remplace alors le surlignage vert des éléments changés (`interface.md`). Liste vide : la zone s'allume et la ligne porte le n° 1 (maquettes `listes-glisser-nouvelle-ligne.html` et `listes-glisser-fluide.html`, validées le 2026-12-14 et le 2026-12-25). Le glisser passe par les événements pointeur (souris, stylet, doigt sur tablette). Pour Image et Vidéo, les deux ouvrent la fenêtre d'ajout (médiathèque filtrée sur ce type, grandes vignettes) : on choisit un seul média, qui devient un contenu (règle 2 d'`applications.md`, décision du 2026-12-02). « Importer… » dans cette fenêtre ajoute un fichier à la médiathèque sans quitter la liste, et le choisit. Une vidéo encore en conversion n'est pas proposée. Un même média peut être ajouté plusieurs fois.
4. On réordonne en glissant la poignée d'un contenu (au clavier : Espace, flèches, Espace) ; le brouillon est modifié tout de suite. « Retirer » enlève un contenu sans confirmation. La page montre la durée totale de la boucle.
5. La page Listes montre chaque liste avec sa mosaïque (quatre premières images), son nombre de contenus, la durée de sa boucle et, dans une pastille, le nombre d'écrans qui la diffusent (règle 17). Recherche et panneau « Filtres » (`interface.md`, règles 6 à 11) : Diffusion (Sur au moins un écran, Sur aucun écran), Zone des écrans, Contenu (Avec des vidéos, Vide) ; Trier par : Modifiées récemment (par défaut), Nom, Durée de la boucle.

### Brouillon et publication (demande du 2026-12-01, ADR 0014)
6. Toute modification des contenus d'une liste touche son brouillon ; renommer une liste ne le touche pas. Les écrans ne lisent jamais le brouillon : ils diffusent la dernière version envoyée.
7. Une liste n'a ni bouton Publier ni pastille d'état. Ses modifications partent vers les écrans avec le bouton Publier de la page Écrans (règle 17 de `ecrans.md`), qui fige le brouillon des listes à envoyer.
8. Une liste modifiée qu'un écran diffuse fait apparaître l'icône « À publier » du menu Écrans et le bouton Publier de la page Écrans (règle 18 de `ecrans.md`).
9. Dès sa création, une liste peut être choisie pour un écran, même vide : un écran dont la liste est vide affiche l'écran neutre.
10. Deux personnes qui modifient la même liste en même temps : la seconde modification est refusée avec « Cette liste a changé, rechargez la page. »

### Écrans de la page (maquette validée)
- Le menu s'appelle « Listes » ; les textes disent « liste de lecture ».
- Maquette `maquettes/listes-applications-videos.html` (validée le 2026-12-01) : plus de bouton « Ajouter des images », colonne d'applications à droite ; sur téléphone, un bouton « Ajouter » ouvre la liste des applications en bas de l'écran.
- La durée se change dans la fenêtre du contenu (réglages à gauche, aperçu à droite) ; l'ordre, par glisser-déposer : pendant le survol, les autres contenus s'écartent pour montrer la place, sans ligne d'emplacement (demande du 2026-12-01). Sous chaque durée, le moment où le contenu passe dans la boucle (« dès 0:20 »).
- Renommer et Supprimer sont dans le menu « Plus ».
- La colonne des applications prend toute la hauteur de la fenêtre, collée au bord droit, comme le menu de gauche en plus large ; elle reste en place quand la liste défile (demande du 2026-12-01).

### Supprimer
11. Supprimer une liste demande une confirmation. Une liste diffusée par au moins un écran ne peut pas être supprimée : la fenêtre nomme les écrans.
12. La règle de périmètre de l'Éditeur s'applique au bouton Publier de la page Écrans (règle 19 de `ecrans.md`).

### Format des écrans
16. La fenêtre d'un contenu montre son aperçu au format des écrans qui diffusent la liste : paysage quand aucun écran ne la diffuse ou qu'ils sont tous paysage, portrait quand ils sont tous portrait, et un choix Paysage / Portrait quand la liste passe sur les deux. Une image au mauvais format y est montrée comme sur l'écran, sur une copie floue d'elle-même (règle 17 de `players.md`). Pas d'alerte sur les contenus mal adaptés : l'aperçu suffit.

### Où la liste est diffusée (maquette `listes-medias-utilisation.html`, validée le 2026-12-03, 9 décisions telles que recommandées)
17. Sous le nom de chaque carte de la page Listes, une pastille dit sur combien d'écrans la liste passe : verte « Sur 3 écrans », grise « Sur aucun écran » (elle remplace « · 3 écrans » de la ligne grise). Un écran compte dès qu'il a la liste choisie ou publiée. Au survol, au clavier ou d'un appui sur téléphone, une info-bulle nomme les écrans par ordre alphabétique, avec leur zone et un point d'état : vert en ligne, orange attend « Publier », rouge hors ligne. Cinq noms au plus, puis « et N autres · Voir sur Écrans » (la page Écrans filtrée sur cette liste). Un nom ouvre la fenêtre de l'écran. Un Éditeur ou un Lecteur ne voit nommés que les écrans de ses zones ; les autres sont comptés (« 3 autres écrans hors de vos zones »). Sans écran, pas d'info-bulle (règle 12 d'`interface.md`).

### Programmation
18. Bouton « Programmer » sur la page d'une liste, une liste programmée compte comme diffusée et ne se supprime pas tant qu'elle est programmée : `ecrans.md`, règles 31 à 40.

### Après la tranche
13. Les autres applications (RSS, météo, Canva…), avec leur fenêtre standard ; Image, Vidéo et les deux diaporamas ont leurs réglages complets (`applications.md`).
14. Période de diffusion d'un contenu (du… au…) : faite pour Image et Vidéo (règle 8 d'`applications.md`).
15. Onglet Aperçu, qui réutilise le player web.

## Parcours
### P1 — Créer une liste
Éditeur : Listes → Nouvelle liste « Bienvenue » → + de l'application Image → choisir « Façade » → + de l'application Image → choisir « Hall » → durée de « Hall » à 0:20. La liste peut aussitôt être choisie pour un écran.

### P2 — Modifier une liste diffusée
Éditeur : « Bienvenue » → glisser « Hall » en premier → les écrans diffusent encore l'ancien ordre, le menu Écrans porte l'icône « À publier » → Écrans → Publier → les écrans reçoivent le nouvel ordre.

### P3 — Supprimer une liste
Éditeur : supprimer une liste qu'aucun écran ne diffuse → elle disparaît. Supprimer « Bienvenue », diffusée par « Accueil 1 » → la fenêtre nomme « Accueil 1 » et ne propose pas de supprimer.

## Cas limites et erreurs
- Média supprimé : impossible tant qu'une liste l'utilise (règle 9 de `medias.md`), donc une liste publiée n'a jamais d'image manquante.
- Durée hors limites ou vide : refusée sous le champ, rien n'est enregistré.
- Liste avec un seul contenu : diffusée en continu, sans fondu.

## Écarts avec la maquette (tranche verticale)
- La règle 11 et le parcours P3 sont testés avec de faux écrans.
- Avec deux ou trois images, la mosaïque d'une carte les répartit sur toute la surface au lieu de laisser des cases vides.
- Sur téléphone, la colonne d'applications s'affiche sous la liste au lieu d'une feuille ouverte par un bouton « Ajouter » en bas de l'écran ; le bouton + de chaque application suffit, le glisser-déposer depuis la colonne n'est utile qu'à la souris.

## Droits
Propriétaire, Administrateur, Éditeur : créent et modifient toutes les listes ; la publication se fait dans Écrans (règle 12). Lecteur : voit seulement.

## Dépendances
Dépend de : `medias`, `applications`, `ecrans`. Expose : la liste publiée d'un écran au contrat des players.

## Hors périmètre
- Sous-dossiers de listes
- Catalogue de transitions

## Vérifications réelles
- Délai réel entre « Publier » (page Écrans) et l'affichage sur un vrai boîtier
