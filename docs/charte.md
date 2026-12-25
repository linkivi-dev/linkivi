# Linkivi — Charte graphique « Corporate 2 »

> Corporate validée le 6 octobre 2026 ; refonte « Corporate 2 » validée le 1er décembre 2026 (maquette `maquettes/identite-visuelle.html`). Ton : rigoureux, institutionnel, sobre. Objectif de l'utilisateur : épuré, aéré, moins de clics, actions groupées, tout harmonieux.

## Principes
1. **Épuré** : une seule couleur forte par vue, le bouton principal. Le reste en Nuit, Acier et blanc. Icônes au trait, aucune décoration.
2. **Aéré** : grille de 8 px ; 32 px autour des pages, 24 px entre les blocs, 16 px dans les cartes.
3. **Moins de clics** : on modifie sur place, on enregistre seul ce qui se rattrape.
4. **Groupé** : les actions d'un objet sont réunies (barre d'outils, menu « Plus », barre de sélection).
5. **Aucun contrôle du navigateur** : listes déroulantes, champs numériques, cases, import de fichiers, barres de défilement sont dessinés par Linkivi, identiques sur Windows, Mac, Android, en clair et en sombre.

## Logo
- Wordmark minuscule `linkivi` repris du POC le 2026-12-04 (`Branding/Logo/linkivi-logo-nuit.png`, demande de l'utilisateur) : lettres droites sans empattement, points ronds sur les trois i, seul le dernier orange (`#CC8400` sur fond clair, `#F2A81D` sur fond sombre). Dessiné en SVG (`Linkivi.Ui/Wordmark.razor`) : un tracé par lettre, les points en cercles, couleur du texte autour ; même logo partout : back-office, connexion, player, vignettes d'écran.
- Les points peuvent flotter (écran d'attente, `interface.md`) ou tomber (démarrage du player, règle 18 de `players.md`).
- Icône d'app et du navigateur (repris du POC le 2026-12-04) : « li » blancs sur carré Nuit, point rond orange `#F2A81D` sur le i (`wwwroot/app-icons/` : `favicon.svg`, `icon-192.png`, `icon-512.png`, `apple-touch-icon.png`).
- **Signature** : le petit carré orange marque l'élément actif du menu latéral et l'onglet en cours de la barre du téléphone. C'est le seul usage de l'orange hors du logo.

## Couleurs (jetons de `src/Linkivi.Host/wwwroot/app.css`)

| Jeton | Clair | Sombre | Usage |
|---|---|---|---|
| `--text` | `#0B1F3A` Nuit | `#E8EEF5` | Texte principal |
| `--text-2` | `#5A6B80` Acier | `#9AAABD` | Texte secondaire, libellés |
| `--text-3` | `#8795A7` | `#6F8199` | Légendes, titres de groupe |
| `--border` | `#E3E8EE` Brume | `#1F3657` | Séparateurs, cartes |
| `--border-strong` | `#C5CED9` | `#2D4A70` | Contour des champs et boutons secondaires |
| `--bg` | `#F5F7FA` | `#081628` | Fond de page |
| `--surface` | `#FFFFFF` | `#0F2340` | Cartes, menus, fenêtres |
| `--surface-2` | `#F0F3F7` | `#13294A` | Élément actif, aperçus, pastilles neutres |
| `--primary` | `#0B1F3A` | `#E8EEF5` | Bouton principal (texte `--primary-text`) |
| `--accent` | `#2F6FAD` Signal | `#6AA8E0` | Liens |
| `--focus` | `#3B82C4` | `#6AA8E0` | Anneau de focus, sélection |
| `--brand` | `#CC8400` | `#F2A81D` | Point du logo, signature |

États (pastille avec point) : en ligne `--ok` (`#1E8E5A`, fond `#E1F0E8`, texte `#155A38`) ; mise à jour / à publier `--warn` (`#B7791F`, `#FBF0DC`, `#7A4F12`) ; synchronisation `--info` (`#E3EEF8`, `#1F5A8F`) ; hors ligne / erreur `--danger` (`#C8372D`, `#FBE4E2`, `#8A231C`). Chaque état a son équivalent sombre.

## Thème
Clair, Sombre ou « Comme mon appareil » (par défaut), au choix de chaque personne dans le menu du compte, gardé sur le compte (spec `comptes.md`, règle 3 bis). Tous les composants n'utilisent que les jetons : rien n'est écrit en couleur fixe, sauf le player et les aperçus d'écran (fond noir).

## Typographie
- **IBM Plex Sans** 400 et 500, **JetBrains Mono** 500 pour les codes et les durées. Polices servies par Linkivi (`wwwroot/fonts`, licence SIL OFL).
- Échelle : titre de page 26 (22 sur téléphone) · titre de bloc 16 à 18 · corps 15 / 14 · libellé 13 · légende 12.
- Casse de phrase partout.

## Icônes
Trait de 1,75 px, coins arrondis, 18 px (16 px dans les lignes compactes), sprite `wwwroot/icons.svg`, composant `<Icon Name="…" />`. Une icône accompagne un texte ; seule, elle a un nom accessible.

## Composants
- **Rayons** : 6 px champs et boutons, 10 px cartes, menus et fenêtres, 4 px petites pastilles carrées.
- **Hauteurs** : 36 px (normal), 28 px (compact, dans les lignes).
- **Ombres** : seulement sur ce qui flotte (menus, listes ouvertes, fenêtres). Les cartes n'en ont pas.
- **Boutons** : principal (fond `--primary`, un seul par vue), secondaire (fond surface, contour), discret (sans fond), danger (voir ci-dessous).
- **Enlever des données = rouge** (validé le 2026-12-01, `maquettes/listes-applications-videos.html`). Tout bouton qui retire, supprime ou efface quelque chose porte le rouge `--danger` et l'icône corbeille :
  - dans une ligne ou une barre d'outils : `btn btn-danger-ghost` (texte rouge, fond rouge pâle au survol) ;
  - dans un menu : `a.danger`, séparée des autres actions par un trait ;
  - en bas à gauche d'une fenêtre : `btn btn-danger-outline` ;
  - dans la fenêtre de confirmation, le bouton final : `btn btn-danger` (plein, un seul par vue).
  Ce qui ne perd rien n'est pas rouge : Annuler, Fermer, Se déconnecter, Désélectionner, Désactiver un membre (réversible).
- **Publier = orange** (demande du 2026-12-01) : `btn btn-publish`, fond `#B45309` (survol `#92400E`), texte blanc, icône « envoyer ». Un seul, en tête de la page Écrans, à gauche de l'action principale ; il n'apparaît que lorsque quelque chose attend. Ce qui attend porte la pastille orange « À publier » (`screen-pending`, en haut à droite de la carte), et le menu Écrans un rond orange avec la même icône (`nav-mark`) ; sur la barre d'onglets du téléphone, un point orange.
- **Suivi d'un travail long** (`copy-tray`, 2026-12-22) : quand un travail continue après la fermeture de sa fenêtre, un panneau en bas à droite le suit sur toutes les pages (au-dessus de la barre d'onglets sur téléphone), avec avancement, « Réduire » et « Annuler », jusqu'à ce qu'on le ferme. Un message de 5 secondes ne suffit pas pour un travail de plusieurs minutes.
- **Messages (pop-up)** (demande du 2026-12-01) : les confirmations et erreurs d'une page (`alert-success`, `alert-error`…) apparaissent en haut au centre, par-dessus la page, dans la pile `toasts` (420 px au plus, ombre, entrée par un léger glissement), avec un bouton × pour fermer. Elles partent seules après 5 secondes, 8 pour une erreur ; le survol ou le focus les retient. Un message qui contient un lien ou un bouton reste jusqu'à ce qu'on le ferme. Sans script, le message reste en haut de la page. Les erreurs de champ restent sous leur champ, dans la fenêtre.
- **Animation d'une action** (`action-show`, validée le 2026-12-23, `maquettes/animations-boutons.html`) : toute action qui enregistre, supprime, publie, teste, copie, ajoute, installe ou envoie montre une carte au centre de l'écran, sur la page assombrie. Carte de 260 px, rayon 14 px, ombre forte ; repère de 84 px (anneau qui tourne et dessin animé de l'action), texte 16. Couleurs : Nuit pour enregistrer, rouge pour supprimer, orange pour publier, bleu pour tester et copier ; fin en rond vert avec coche (1,2 s) ou rond rouge avec croix (jusqu'à « Fermer »). Le message en haut de la page reste. La ligne ou la carte changée devient vert pâle un instant (`just-changed`). Une nouvelle action réutilise ce composant : `data-show="save"` (ou `remove`, `publish`, `test`, `check`, `copy`, `add`, `install`, `send`, `none`) sur le bouton quand son aspect ne suffit pas, et un message de fin dans la page.
- **Champ numérique** `<Stepper>` : − valeur + dans une seule boîte, unité dans la boîte ; flèches du clavier et molette ; maintenir un bouton fait défiler. Une durée s'écrit « 1:30 » ou « 90 ».
- **Liste déroulante** : bouton Linkivi et liste dessinée (clavier, recherche par lettres) ; filtre en tête au-delà de 10 choix. La liste du navigateur reste cachée dans la page et garde la valeur envoyée.
- **Choix segmenté** (`SegmentedChoice`) : deux à quatre choix courts côte à côte, le choix fait sur fond principal. Dans la colonne de réglages d'une fenêtre d'application, il prend **toute la largeur de la colonne**, à parts égales tant que les textes rentrent ; une étiquette sur la même ligne (« Vitesse ») garde sa place et les boutons prennent le reste (demande du 2026-12-23).
- **Cases et boutons radio** dessinés ; un choix riche est une carte cliquable (`choice-option`).
- **Import de fichiers** : zone où l'on dépose, bouton « Choisir… », noms des fichiers choisis.
- **Menus** : menu « Plus » et menu du compte sous forme de liste flottante avec icônes ; fermés par un clic ailleurs ou Échap. Le menu « … » d'une carte, d'une ligne ou d'une zone est partout celui de la carte Composition (`row-menu`, `icon-btn` sans contour, `menu` de 220 px ; demande du 2026-12-23).
- **Fenêtres** : modales centrées, réglages à gauche, aperçu à droite, action principale en bas à droite.
- **Fenêtre d'aperçu** (modèle de toutes les fenêtres qui montrent un rendu : médias, écrans, contenus, et les prochaines applications) : classe `modal modal-preview`, presque toute la largeur de l'écran (jusqu'à 1320 px) ; colonne de réglages fixe de 380 px à gauche, `modal-split-media` ; aperçu à droite sur fond `--surface-2`, titre « Aperçu », puis la scène `preview-stage` (16:9, fond noir, rayon 6 px) qui prend toute la place restante, en hauteur jusqu'au bas de la fenêtre. Sur téléphone, l'aperçu passe sous les réglages.
- **Fenêtre d'ajout** (modèle de toutes les applications à médias : Image, Vidéo, puis PDF, Google Slides…) : classe `modal modal-picker`, même largeur que la fenêtre d'aperçu ; barre du haut (recherche, tri, nombre, « Importer… ») ; grandes vignettes (200 px) numérotées dans l'ordre des clics, cet ordre est celui de l'ajout ; pied qui dit combien, où et quelle durée, bouton principal qui compte (« Ajouter 3 images »). Une application sans médias (page web…) ouvre directement la fenêtre d'aperçu.
- **Glisser-déposer** : poignée `grip` à gauche de chaque ligne ; la ligne saisie se soulève (ombre) et suit le pointeur ; les autres lignes glissent pour lui faire place pendant le survol, sans trait d'emplacement. Une application glissée depuis la colonne écarte de même les lignes là où elle tombera. Près du haut ou du bas de la fenêtre, la page défile. Au clavier : Espace sur la poignée, flèches, Espace pour poser. Sur téléphone, on maintient la poignée.
- **Colonne d'applications** (`app-panel`, 320 px) : toute la hauteur de la fenêtre, collée au bord droit, comme le menu latéral de gauche en plus large (trait à gauche, fond surface) ; elle reste en place quand la liste défile. Applications installées avec leur pastille, un bouton + par application ; on peut aussi les glisser dans la liste. Sur téléphone et en dessous de 960 px, elle passe sous la liste.
- **États vides** : icône dans un carré, une phrase, une seule action.

## Coquille
- **Pages** : le contenu prend toute la largeur à droite du menu latéral (pas de largeur maximale ; une page avec colonne d'applications la garde à droite, pleine hauteur) ; seuls les textes et les champs de formulaire gardent une largeur de lecture.
- **Ordinateur** : menu latéral (logo, organisation, Accueil, groupes « Contenu » et « Diffusion », puis Organisation et le menu du compte en bas). Plus d'en-tête.
- **Téléphone** : barre du haut (logo, menu ☰) et barre d'onglets en bas (Accueil, Médias, Listes, Écrans) ; le reste dans le menu.

## Icônes d'applications (exception colorée)
Chaque application a une **pastille ronde de couleur** avec un pictogramme blanc (traits 2 px), seule exception à « pas d'aplat de couleur ».

| App | Couleur | Pictogramme |
|---|---|---|
| Texte / annonce | `#4F6BED` | Aa |
| Flux RSS | `#F2541B` | ondes RSS |
| Calendrier partagé et sources de calendriers | `#2FA66A` | calendrier |
| Dossier Drive · sources Google Drive | `#0F6CBD` | dossier |
| PowerPoint · Excel · Word | `#C43E1C` · `#107C41` · `#185ABD` (fond) | icône officielle de Microsoft (`wwwroot/app-logos`), telle quelle, sur blanc |
| OneDrive · Calendrier Outlook | `#0F6CBD` (fond) | icône officielle de OneDrive, d'Outlook, telle quelle, sur blanc |
| Microsoft Teams | `#5059C9` (fond) | icône officielle de Teams, telle quelle, sur blanc |
| Horloge | `#0B1F3A` (Nuit) | horloge |
| Météo | `#3D63F2` | soleil |
| Page HTML | `#8A3F7C` (prune) | code « </> » |
| Football | `#2F8F5B` | ballon |
| Image · Diaporama images | `#F0A92E` | image · pile d'images |
| Composition | `#4F6BED` | grille |
| Vidéo · Diaporama vidéos | `#7B5CC4` | lecture |
| Canva | `#00A3B4` (repli) | logo de Canva : rond en dégradé `#00C4CC` → `#7D2AE8` et « C » blanc (`CanvaLogo.razor`), tel quel |
| Google Docs | `#4285F4` (repli) | logo officiel de Google Docs sur un rond blanc (`GoogleDocsLogo.razor`), tel quel |
| Google Sheets | `#34A853` (repli) | logo officiel de Google Sheets sur un rond blanc (`GoogleSheetsLogo.razor`), tel quel |
| Google Drive | `#FFFFFF` (repli) | logo officiel de Google Drive sur un rond blanc (`GoogleDriveLogo.razor`), tel quel |
| Google Slides | `#F4B400` (repli) | logo officiel de Google Slides sur un rond blanc (`GoogleSlidesLogo.razor`), tel quel |
| Autre / inconnue | `#5A6B80` (Acier) | emoji du manifeste |

**Dans le Store seulement** (validé le 2026-12-22, `maquettes/applications-store.html`), la même couleur et le même pictogramme sont sur une **icône carrée aux coins arrondis** (`app-tile`, rayon 24 %) : 68 px sur une carte, 112 px sur la page de l'application ; les logos officiels sont posés sur un carré blanc, Canva remplit le sien. Le fond de la carte est la couleur de l'application à 15 % sur la surface, celui d'« À la une » à 26 % ; une application « Bientôt » garde ces couleurs et porte la pastille d'état grise (`tag`), seule une application verrouillée ou indisponible est atténuée. Diaporama images et Diaporama vidéos y ont une pile d'images et une pile de vidéos. Partout ailleurs, la pastille reste ronde.

## Player (fond Nuit)
Code d'appairage en grand ; cases à rayon fin ; point du logo `#F2A81D` ; texte secondaire `#9AAABD`.
