# Glossaire

Un terme = un sens, partout : interface, code, specs, tests. Si un terme change, on le change ici d'abord.

| Terme (interface) | Code | Définition |
|---|---|---|
| Organisation | `Organization` | Un client de Linkivi. Toutes les données lui appartiennent. |
| Revendeur | `Reseller` | Partenaire qui vend Linkivi et gère plusieurs organisations. |
| Membre | `Member` | Personne qui a accès à une organisation, avec un seul rôle : Propriétaire, Administrateur, Éditeur ou Lecteur. |
| Propriétaire | `Owner` | Rôle du membre qui a tous les droits, y compris l'abonnement et la suppression de l'organisation. Exactement un par organisation, transférable. |
| Administrateur | `Admin` | Rôle : tout sauf l'abonnement et la suppression de l'organisation. |
| Éditeur | `Editor` | Rôle : crée et publie des contenus sur les écrans de son périmètre. |
| Lecteur | `Viewer` | Rôle : voit les écrans et contenus de son périmètre, sans rien modifier. |
| Périmètre | `Scope` | Zones auxquelles un Éditeur ou un Lecteur a accès : des zones choisies ou toute l'organisation. |
| Zone | `Zone` | Regroupement d'écrans (un site, un bâtiment, un étage…). Tout écran est dans une zone ; chaque organisation a une zone **Défaut**. Sert de périmètre aux Éditeurs et Lecteurs. |
| Scène | `Scene` | Ce qu'un écran peut diffuser à la place d'une liste : un découpage en 1 à 3 **parties** (une liste ou un média fixe chacune) et des widgets réglés une seule fois pour tous les écrans qui la diffusent. Menu toujours visible ; une scène peut aussi être un contenu d'une liste, pendant sa durée. |
| Partie | `Part` (`Part1`…) | Un morceau d'une scène : Gauche, Centre, Droite en paysage ; Haut, Milieu, Bas en portrait. Jamais « zone », qui désigne un groupe d'écrans. Une **partie fixe** montre en permanence une image ou une vidéo de la médiathèque. |
| Écran | `Screen` | Un affichage géré par Linkivi, relié à un appareil. |
| Mur d'écrans | `ScreenWall` | Plusieurs écrans qui affichent ensemble un même contenu. |
| Appareil / player | `Device` / `Player` | Le logiciel qui tourne sur le boîtier (web, Android, Windows, Raspberry Pi). |
| Appairage | `Pairing` | Associer un appareil à un écran avec le code affiché par le player. |
| Média | `Media` | Fichier importé : image, vidéo, PDF, présentation… |
| Médiathèque | `MediaLibrary` | L'ensemble des médias d'une organisation, rangés en dossiers. |
| Design | `CanvaDesign` | Ce qu'on crée dans Canva (une ou plusieurs pages, ou une vidéo), choisi dans le compte Canva de l'entreprise pour devenir un contenu de liste. Le mot de Canva, gardé tel quel. |
| Présentation | `GoogleFile` | Un fichier Google Slides choisi dans la fenêtre de Google pour devenir un contenu de liste ; ses pages s'appellent des **diapositives**. |
| Dossier | `Folder` | Rangement d'un seul niveau sur Médias, Compositions, Listes ou Scènes, partagé par toute l'entreprise. Supprimer un dossier ne supprime jamais son contenu. Écrans se range par zones, pas par dossiers. |
| Liste de lecture | `Playlist` | Suite ordonnée de contenus diffusée sur un ou plusieurs écrans. |
| Composition | `Composition` | Mise en page libre (découpage, éléments, données) créée dans l'éditeur. |
| Application | `App` | Type de contenu fourni par Linkivi (météo, RSS, calendrier, Football…). |
| Widget | `Widget` | Petite application posée par-dessus un contenu (heure, météo…). |
| Bandeau | `Band` | Bande pleine largeur sur un écran, qui contient des widgets. |
| Store | `Store` | Catalogue des applications qu'on peut ajouter. |
| Document | `GoogleDocsSettings`, `DocumentShow` | Un fichier Google Docs montré par un contenu de liste, en « Défilement », « Deux pages » ou « Une page ». |
| Fichier Google Drive | `GoogleDriveFile` | Une image, une vidéo ou un PDF choisi dans Google Drive ; un contenu Google Drive en passe un ou plusieurs, l'un après l'autre. |
| Tableau | `GoogleSheetsSettings`, `TableShow` | Un onglet ou une plage d'une feuille Google Sheets montré par un contenu de liste ; il se découpe en **pages**. |
| Compte connecté | `ConnectedAccount` | Accès à un service externe (Microsoft, Google, Dropbox…), un par fournisseur. |
| Source de données | `DataSource` | Données externes (fichier, base, API) utilisées dans les compositions. |
| Programmation | `Schedule` | Une liste qui remplace la liste diffusée de certains écrans, certains jours, à certaines heures, pendant une période. |
| Veille | `Sleep` | Programmation qui éteint l'écran (noir) à certains moments, pour économiser l'énergie ; l'écran est alors « En veille ». |
| Agenda d'un écran | `Agenda` | Sa liste diffusée et les créneaux de ses programmations, envoyés ensemble à la publication. |
| Borne interactive | `Kiosk` | Écran tactile avec des listes interactives. |
| Alerte d'urgence | `Emergency` | Message prioritaire envoyé à des écrans, au-dessus de tout. |
| Approbation | `Approval` | Validation d'une publication avant diffusion (plan Pro). |
| Offre | `Plan` | Offre commerciale de l'entreprise : Free (essai de 7 jours avec toutes les fonctions de Pro), Essentiel ou Pro (`facturation.md`). |
| Mode Simple / Expert | `UiMode` | Deux niveaux d'interface. Le Simple montre toutes les applications mais cache les réglages avancés. |
| Relais | `Relay` | Petit service installé chez le client pour joindre ce qui n'est pas sur Internet (Home Assistant, bases locales). |
