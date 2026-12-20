# ADR 0036 — L'export des designs Canva

- **Statut** : proposée (2026-12-13)
- **Date** : 2026-12-13
- **Décidé par** : Ludovic Prieur (maquette `applications-canva.html` validée le 2026-12-12 : pages « cachées, gardées avec le contenu », export en arrière-plan, contrat du player inchangé) ; schéma proposé par Claude

## Contexte
La 2e PR de Canva (`applications.md`, règles 88 à 93) ajoute un design dans une liste. Canva Connect exporte un design de façon asynchrone (`POST /v1/exports`, puis `GET /v1/exports/{id}` jusqu'à `success`), avec une adresse par page valable 24 h. Il faut garder les pages, les montrer aux écrans sans changer le contrat du player, suivre l'export pendant qu'il tourne et redemander le jeton d'accès avec le jeton de renouvellement, que Canva remplace à chaque fois (ADR 0034).

## Décision
- **Export** : table `canva.exports` (une ligne par export : design, titre, vidéo ou non, état `Waiting`/`Running`/`Done`/`Failed`, problème `Down`/`Lost`/`Gone`/`Refused`, nombre de pages annoncé, médias des pages, durée de la vidéo, auteur, dates). `ICanvaDesigns.ExportAsync` crée la ligne ; `StartAsync` ne la met en file qu'une fois le contenu ajouté à la liste (sinon elle est supprimée : rien n'est exporté pour un ajout refusé) ; un `BackgroundService` (`CanvaExportWorker`) les fait une à une, **comme le membre qui l'a demandé** (`IActingPerson`, ADR 0017), et reprend au démarrage celles laissées par un arrêt. Une entreprise suspendue, Canva désinstallée ou coupée, un membre qui n'a plus le droit, une erreur imprévue, plus de 100 pages ou une vidéo de plus de 60 minutes : l'export passe `Failed`. Il attend Canva toutes les 2 s, 30 min au plus.
- **Fichiers de l'export** : téléchargés seulement depuis `canva.com` et ses sous-domaines, en https sur le port normal ; chaque redirection est vérifiée de même (jamais suivie seule, 5 au plus) ; un fichier plus lourd qu'un média (25 Mo une image, 2 Go une vidéo) est coupé dès qu'il dépasse : l'export passe `Failed` (`Refused`).
- **Pages** : chaque fichier exporté entre au module Médias par un nouveau contrat `IAttachedMedia` (même contrôle qu'un import, vidéo convertie par ffmpeg) avec la colonne `media.items.attached` = vrai : la médiathèque, les fenêtres d'ajout, les filtres et le compte des médias les ignorent ; les vignettes, les écrans et `/player/media/{id}` les servent comme les autres.
- **Contenu** : le module Listes garde un contenu `canva` dont les réglages (JSON) portent l'export, le design et, une fois l'export fini, les pages. Il implémente `ICanvaExportListener` (contrat du module Canva) : à la fin d'un export, les pages entrent dans les contenus qui l'attendent et leur liste passe « À publier ». À la publication, un contenu Canva devient une suite d'images (ou une vidéo) exactement comme un Diaporama images (ou vidéos) : **contrat du player inchangé**. Un contenu sans pages est sauté.
- **Jeton** : `CanvaSession` redemande un jeton d'accès avec le jeton de renouvellement, garde **le nouveau jeton de renouvellement** aussitôt (chiffré), garde le jeton d'accès en mémoire jusqu'à 5 min avant son expiration, un renouvellement à la fois par entreprise. Canva qui refuse le renouvellement → `canva.accounts.lost_at` : compte « à reconnecter » ; reconnecter l'efface.
- Le fournisseur reste derrière une interface (`ICanvaDesignSource`) : Canva Connect (`WebCanvaProvider`, fichier séparé) ou le faux Canva (7 designs dessinés, une petite vidéo).

## Options écartées
- Mettre les pages dans la médiathèque avec la provenance « Canva » : refusé par la maquette (décision 10) ; renommer, retoucher ou supprimer une page entrerait en conflit avec « Mettre à jour ».
- Garder les fichiers dans le module Canva et les servir par une autre adresse : il faudrait changer le contrat du player (un contenu donne un média, pas une adresse).
- Lire les pages au moment de publier, par le contrat Canva : la liste ne passerait pas « À publier » quand l'export finit après une publication.

## Conséquences
- Deux migrations : `AddCanvaExports` (module Canva) et `AddAttachedMedia` (module Médias) ; aucune donnée existante ne change.
- Les exports passent un par un : un gros design fait attendre les suivants. À revoir si les clients en lancent beaucoup à la fois.
- Les pages d.un contenu retiré restent sur le disque, hors médiathèque ; le nettoyage vient avec « Mettre à jour depuis Canva » (PR 3), qui remplace les pages.
- Canva Connect ne dit pas qu'un design est une vidéo ni qu'il est animé (`design_types` n'a pas de valeur « video », les pages n'ont ni durée ni animation ; `export-formats` liste les formats possibles, sans dire qu'une page bouge). Mise à jour du 2026-12-14 (`applications.md`, règle 99) : la personne choisit « Image fixe » ou « Animé » ; « Animé » demande `{ type: "mp4", quality: "horizontal_1080p" | "vertical_1080p" }` pour tout le design, et `canva.exports.is_video` suit ce choix. Le choix est gardé dans les réglages du contenu (`Animated`, null pour un contenu d'avant : il suit `IsVideo`) ; `IsVideo` reste ce que sont les pages montrées jusqu'à la fin du nouvel export. Détection automatique écartée : exporter chaque design deux fois (MP4 puis comparaison des images par ffmpeg) coûte du temps et le quota de Canva (75 exports par 5 minutes et 500 par jour et par personne). GIF écarté : 256 couleurs, fichiers lourds, pas de son.
- Le jeton d'accès en mémoire vaut pour un seul serveur ; à revoir si Linkivi tourne sur plusieurs.

## Complément (2026-12-20) : copie dans la médiathèque
« Copier dans la médiathèque » (`medias.md`, règle 22) passe par le même export, marqué `to_library` (colonne de `canva.exports`) : ses fichiers sont importés dans la médiathèque comme un import (médias visibles, non attachés), au lieu d'être gardés avec un contenu. Aucun contenu ne s'y rattache ; la copie ne suit plus Canva. Le parcours des designs dans la page Médias ne garde rien : vignettes et adresse « Modifier dans Canva » (`urls.edit_url`) viennent de Canva à chaque affichage.
