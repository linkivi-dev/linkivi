# Scènes

- **Statut** : validée le 2026-12-08 (maquette `scenes-decoupage-widgets.html`, 12 décisions, menu placé après Listes)
- **Plan minimum** : Essentiel (pas dans Free, `facturation.md` règle 3)
- **Mode** : pas de mode Simple / Expert
- **Maquettes** : `maquettes/scenes-decoupage-widgets.html`

## But
Un écran diffuse une liste ou une **scène**. Une scène découpe l'écran en 1 à 3 **parties**, chacune avec sa liste, et porte des **widgets** réglés une seule fois pour tous les écrans qui la diffusent.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Écran découpé : plein, 1/3 + 2/3, 1/2 + 1/2, 2/3 + 1/3, trois tiers ; colonnes en paysage, rangées en portrait | garder | Le découpage passe de l'écran à la scène, réutilisable. |
| Séparation sombre entre les zones, 4 px en Full HD | garder | Proportionnelle au petit côté de l'image. |
| Une liste par zone, la zone 1 tient le planning | simplifier | La programmation diffuse une liste ou une scène entière. |
| Découpage choisi dans la fiche de l'écran | abandonner | Remplacé par la scène. |
| Tablette et téléphone sans les 3 zones | abandonner | Pas de type d'appareil dans Linkivi. |
| Compositions par zone, murs d'écrans | abandonner | Plus tard. |

## Règles
1. **Visibilité** (utilisateur, 2026-12-08, remplace la règle précédente) : Scènes est un menu de base, **toujours visible**, comme l'onglet Scènes des choix d'un écran ou d'une programmation. Il ne dépend ni des widgets ni d'une application. En offre Free, le menu porte un cadenas et la page présente les scènes sans permettre d'en créer (`facturation.md`, règle 3).
2. **Découpage selon l'offre** (utilisateur, 2026-12-09, remplace « inclus pour toutes les offres ») : découper une scène en 2 ou 3 parties est inclus dans Essentiel et Pro, pas dans Free. L'application « Découpage d'écran » n'existe plus (ni Store ni Réglages › Applications).
3. Le menu **Scènes** est dans le groupe Contenu, après Listes (`/scenes`). Une carte par scène : découpage dessiné, format, nombre de parties et de widgets, écrans qui la diffusent (« Aucun écran » sinon). Recherche par nom. État vide : une phrase et « Nouvelle scène ».
4. Une scène a un nom (60 caractères au plus, obligatoire, pas forcément unique ; « Scène 1 », « Scène 2 »… proposé), un format (paysage ou portrait), un découpage et, pour chaque partie, une liste, un média fixe (règle 7 bis) ou rien.
4 bis. **Dupliquer** (bouton du pied de la fenêtre) crée « {nom} (copie) », même format, découpage, listes, médias fixes et widgets ; la copie n'est diffusée ni programmée nulle part et s'ouvre dans sa fenêtre.
5. **Découpages** : Plein (1 partie), 1/3 + 2/3, 1/2 + 1/2, 2/3 + 1/3, Tiers (3 parties). En paysage les parties sont des colonnes (Gauche, Centre, Droite), en portrait des rangées (Haut, Milieu, Bas). Les cinq sont proposés à tous.
6. Une nouvelle scène : paysage, 1/2 + 1/2, sans liste.
7. Changer de découpage garde les listes et médias fixes déjà choisis, dans l'ordre des parties ; ceux en trop sont oubliés.
7 bis. **Partie fixe** : le choix au milieu d'une partie a deux onglets, Listes et Médias. Dans Médias, une image ou une vidéo prête de la médiathèque (les 200 plus récentes) est montrée **en permanence** dans la partie (logo, QR code, plan…), à la place d'une liste : l'image reste, la vidéo tourne en boucle, sans son. Le média est alors « utilisé » : la médiathèque nomme la scène et refuse de le supprimer ; une image retouchée prend sa place. Un troisième onglet, **Compositions**, propose les compositions de la bibliothèque (si l'application Composition est active) : la composition est montrée en permanence de la même façon, et sa suppression est refusée tant qu'une scène l'affiche en partie fixe (la fenêtre de suppression nomme la scène). Elle reste la même partout : la modifier change la scène au prochain « Publier » (utilisateur, 2026-12-08).
7 ter. **Pas de boucle** : une liste qui contient une scène (règle 18) ne peut pas passer dans une partie ; elle n'est pas proposée et l'enregistrement est refusé en la nommant. À l'inverse, ajouter une scène à une liste qui passe dans une partie d'une scène est refusé en nommant cette scène.
8. **Fenêtre d'une scène** : même forme que celle d'un écran (taille fixe, réglages à gauche, aperçu à droite). Onglet Réglages : nom, format (deux choix Paysage / Portrait, comme dans la fenêtre d'un écran), découpage (5 choix dessinés). Pas de liste des parties dans la colonne, ni de titre « Aperçu » ni de taille en pixels au-dessus de l'aperçu (utilisateur, 2026-12-08) ; la liste de chaque partie se choisit au milieu de la partie, dans l'aperçu. Pied : Supprimer (rouge) et Dupliquer, Annuler, Enregistrer. Une partie propose aussi « + Créer une composition » ou « + Ajouter une composition », et signale une composition d'une autre forme (`compositions.md`, règles 2 ter et 2 quater).
9. **Widgets de la scène** : onglet Widgets, comme celui d'un écran (interrupteur, place, taille S/M/L, alignement, apparence). Un widget couvre toute la scène ; un bandeau réduit la hauteur de toutes les parties.
10. **Diffuser une scène** : dans la fenêtre d'un écran, le bouton au milieu de l'aperçu propose deux onglets, Listes et Scènes. Seules les scènes du format de l'écran sont proposées. Un écran diffuse une liste ou une scène, jamais les deux.
11. Quand un écran diffuse une scène, **les widgets de la scène remplacent ceux de l'écran** ; ceux de l'écran reviennent quand il diffuse une liste. L'onglet Widgets de l'écran le dit et mène à la scène.
12. Passer un écran à l'autre format alors qu'il diffuse une scène est refusé : il faut d'abord choisir autre chose.
13. **Programmation** : « Programmer » peut diffuser une scène ; seules les scènes du format de tous les écrans visés sont acceptées.
14. **Publier** : modifier une scène, ou une liste d'une de ses parties, rend « À publier » les écrans qui la diffusent ou la programment ; « Publier » de la page Écrans fige la scène sur ces écrans (découpage, listes, widgets) et publie ses listes.
15. **Player** : les parties sont séparées par un trait noir de 4 px en Full HD (proportionnel au petit côté). Chaque partie tourne sa liste à son rythme ; une partie sans liste ou vide reste noire. Le son des vidéos ne vient que de la partie 1. Hors ligne, les médias de toutes les parties sont gardés.
16. **Supprimer** une scène diffusée, programmée ou contenue dans une liste est refusé et nomme les écrans, listes et programmations concernés.
17. Désactiver un widget porté par une scène n'est pas refusé : il quitte la scène comme il quitte les écrans (Réglages › Widgets).
18. **Une scène dans une liste** (utilisateur, 2026-12-08) : la colonne Applications d'une liste a un groupe « Scènes » avec « Scène », toujours proposé (ce n'est pas une application du Store). « + » ou un glisser ouvre une fenêtre qui montre les scènes (dessin, format, nombre de parties) ; la scène choisie devient un contenu de la liste, avec la durée par défaut de l'entreprise, réglable dans sa ligne. Elle passe pendant sa durée, puis la liste continue : on alterne ainsi plein écran et écran partagé sans programmation. Cliquer sur la ligne ouvre la scène. Une scène supprimée entre-temps s'affiche « Scène supprimée » et n'est pas diffusée.
19. Pendant ce contenu, chaque partie joue sa liste depuis le début, découpée selon le format de l'écran ; seuls les widgets de l'écran restent (ceux de la scène ne s'appliquent que quand l'écran diffuse ou programme la scène). « Publier » fige aussi les scènes contenues dans les listes de l'écran et publie les listes de leurs parties.

## Parcours
### P1 — Créer une scène découpée et la diffuser
Scènes › Nouvelle scène ; choisir 2/3 + 1/3, une liste par partie ; Créer ; ouvrir un écran, choisir la scène dans l'onglet Scènes ; Enregistrer ; Publier. Le player montre deux parties séparées.

### P3 — Partie fixe, Dupliquer, scène dans une liste
Scènes › Nouvelle scène ; partie 1 : une liste ; partie 2 : onglet Médias, le logo ; Créer ; ouvrir la scène, Dupliquer ; ouvrir une liste, colonne Applications › Scène, choisir la copie ; la mettre en tête ; diffuser la liste sur un écran ; Publier. Le player montre les deux parties pendant la durée de la scène, puis la suite de la liste.

### P2 — Partager des widgets
Avec un widget activé : Scènes › Nouvelle scène (Plein) ; onglet Widgets, activer l'horloge ; diffuser la scène sur deux écrans ; Publier.

## Cas limites et erreurs
- Une liste supprimée laisse sa partie vide (noire).
- Une scène de l'autre format n'est pas proposée ; une scène dont le format a changé alors qu'elle est diffusée : le changement de format de la scène est refusé tant qu'elle est diffusée ou programmée.
- Un player qui ne connaît pas les scènes montre la liste de la partie 1 en plein écran.

## Écarts avec la maquette
- « Dupliquer » est dans le pied de la fenêtre seulement, pas dans un menu de la carte.
- Sur téléphone, la liste de chaque partie se choisit toujours au milieu de la partie dans l'aperçu (passé sous les réglages), pas dans une liste déroulante de la colonne.
- La pastille d'utilisation d'une liste ne dit pas encore « Scène : … » ; une liste d'une partie compte bien sur les écrans de la scène.
- Le menu Scènes est dans le groupe Contenu après Listes (décision de l'utilisateur), pas sous Diffusion.

## Droits
Comme les listes : tout membre qui modifie les listes modifie les scènes ; un Lecteur les voit. Publier suit les règles des écrans (zones).

## Dépendances
Module Écrans (les scènes y vivent, à côté des écrans, des widgets et des programmations). Lit les listes publiées (`IPublishedPlaylists`, qui dit aussi quelles scènes chaque liste contient) et la médiathèque (`IMediaLibrary`). Expose au module Listes le catalogue des scènes (`ISceneCatalog`, contrat Listes) et à la médiathèque l'usage des médias fixes (`IMediaUsage`).

## Hors périmètre
Fonds et habillage (maquette `scenes-habillage.html`, décisions en attente), murs d'écrans, scène d'urgence, modèles de scènes, découpages libres, choix de la partie qui a le son.

## Vérifications réelles
Séparation et lecture de trois parties avec vidéos sur un vrai téléviseur et sur Android TV (charge du décodage) ; passage d'une scène au milieu d'une liste (enchaînement sans noir) ; vidéo fixe en boucle sur plusieurs heures.
