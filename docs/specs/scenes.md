# Scènes

- **Statut** : validée le 2026-12-08 (maquette `scenes-decoupage-widgets.html`, 12 décisions, menu placé après Listes)
- **Plan minimum** : Essential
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
1. **Visibilité** (décision de l'utilisateur) : Scènes n'est ni une application ni un widget. Le menu Scènes et l'onglet Scènes des choix n'apparaissent que si l'entreprise a au moins un widget activé (Réglages › Widgets) ou une application qui a besoin des scènes activée ; aujourd'hui seule « Découpage d'écran » en a besoin. Une application future peut le déclarer (« a besoin des scènes »).
2. **Découpage d'écran** est une application de Réglages › Applications, désactivée tant qu'on ne l'installe pas (Store, groupe « Écrans »). Elle n'apparaît pas dans la colonne des listes.
3. Le menu **Scènes** est dans le groupe Contenu, après Listes (`/scenes`). Une carte par scène : découpage dessiné, format, nombre de parties et de widgets, écrans qui la diffusent (« Aucun écran » sinon). Recherche par nom. État vide : une phrase et « Nouvelle scène ».
4. Une scène a un nom (60 caractères au plus, obligatoire, pas forcément unique ; « Scène 1 », « Scène 2 »… proposé), un format (paysage ou portrait), un découpage et une liste par partie (ou aucune).
5. **Découpages** : Plein (1 partie), 1/3 + 2/3, 1/2 + 1/2, 2/3 + 1/3, Tiers (3 parties). En paysage les parties sont des colonnes (Gauche, Centre, Droite), en portrait des rangées (Haut, Milieu, Bas). Sans « Découpage d'écran », seul Plein est proposé, sans phrase pour inviter à l'installer ; une scène déjà découpée garde son découpage.
6. Une nouvelle scène : paysage, 1/2 + 1/2 si le découpage est installé (Plein sinon), sans liste.
7. Changer de découpage garde les listes déjà choisies, dans l'ordre des parties ; celles en trop sont oubliées.
8. **Fenêtre d'une scène** : même forme que celle d'un écran (taille fixe, réglages à gauche, aperçu à droite). Onglet Réglages : nom, format (deux choix Paysage / Portrait, comme dans la fenêtre d'un écran), découpage (5 choix dessinés). Pas de liste des parties dans la colonne, ni de titre « Aperçu » ni de taille en pixels au-dessus de l'aperçu (utilisateur, 2026-12-08) ; la liste de chaque partie se choisit au milieu de la partie, dans l'aperçu. Pied : Supprimer (rouge), Annuler, Enregistrer.
9. **Widgets de la scène** : onglet Widgets, comme celui d'un écran (interrupteur, place, taille S/M/L, alignement, apparence). Un widget couvre toute la scène ; un bandeau réduit la hauteur de toutes les parties.
10. **Diffuser une scène** : dans la fenêtre d'un écran, le bouton au milieu de l'aperçu propose deux onglets, Listes et Scènes. Seules les scènes du format de l'écran sont proposées. Un écran diffuse une liste ou une scène, jamais les deux.
11. Quand un écran diffuse une scène, **les widgets de la scène remplacent ceux de l'écran** ; ceux de l'écran reviennent quand il diffuse une liste. L'onglet Widgets de l'écran le dit et mène à la scène.
12. Passer un écran à l'autre format alors qu'il diffuse une scène est refusé : il faut d'abord choisir autre chose.
13. **Programmation** : « Programmer » peut diffuser une scène ; seules les scènes du format de tous les écrans visés sont acceptées.
14. **Publier** : modifier une scène, ou une liste d'une de ses parties, rend « À publier » les écrans qui la diffusent ou la programment ; « Publier » de la page Écrans fige la scène sur ces écrans (découpage, listes, widgets) et publie ses listes.
15. **Player** : les parties sont séparées par un trait noir de 4 px en Full HD (proportionnel au petit côté). Chaque partie tourne sa liste à son rythme ; une partie sans liste ou vide reste noire. Le son des vidéos ne vient que de la partie 1. Hors ligne, les médias de toutes les parties sont gardés.
16. **Supprimer** une scène diffusée ou programmée est refusé et nomme les écrans et programmations concernés.
17. Désactiver « Découpage d'écran » alors qu'une scène a 2 ou 3 parties est refusé et nomme ces scènes. Désactiver le dernier widget alors que « Découpage d'écran » est désactivé et qu'une scène porte un widget est refusé de même.

## Parcours
### P1 — Créer une scène découpée et la diffuser
Installer « Découpage d'écran » ; Scènes › Nouvelle scène ; choisir 2/3 + 1/3, une liste par partie ; Créer ; ouvrir un écran, choisir la scène dans l'onglet Scènes ; Enregistrer ; Publier. Le player montre deux parties séparées.

### P2 — Partager des widgets
Avec un widget activé et sans découpage : Scènes › Nouvelle scène (Plein) ; onglet Widgets, activer l'horloge ; diffuser la scène sur deux écrans ; Publier.

## Cas limites et erreurs
- Une liste supprimée laisse sa partie vide (noire).
- Une scène de l'autre format n'est pas proposée ; une scène dont le format a changé alors qu'elle est diffusée : le changement de format de la scène est refusé tant qu'elle est diffusée ou programmée.
- Un player qui ne connaît pas les scènes montre la liste de la partie 1 en plein écran.

## Écarts avec la maquette
- « Dupliquer » une scène (pied de la fenêtre dans la maquette) n'est pas codé : hors des 12 décisions, à demander.
- Sur téléphone, la liste de chaque partie se choisit toujours au milieu de la partie dans l'aperçu (passé sous les réglages), pas dans une liste déroulante de la colonne.
- La pastille d'utilisation d'une liste ne dit pas encore « Scène : … » ; une liste d'une partie compte bien sur les écrans de la scène.
- Le menu Scènes est dans le groupe Contenu après Listes (décision de l'utilisateur), pas sous Diffusion.

## Droits
Comme les listes : tout membre qui modifie les listes modifie les scènes ; un Lecteur les voit. Publier suit les règles des écrans (zones).

## Dépendances
Module Écrans (les scènes y vivent, à côté des écrans, des widgets et des programmations). Lit les listes publiées (`IPublishedPlaylists`) et l'état des applications (`IInstalledApplications`). Expose `IApplicationGuard` (contrat Listes) pour refuser la désactivation de « Découpage d'écran ».

## Hors périmètre
Parties fixes (logo, image), fonds, murs d'écrans, scène d'urgence, modèles de scènes, découpages libres, choix de la partie qui a le son.

## Vérifications réelles
Séparation et lecture de trois parties avec vidéos sur un vrai téléviseur et sur Android TV (charge du décodage).
