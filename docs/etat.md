# État du projet

Mis à jour à chaque brique terminée (skill `linkivi-clore-brique`). Une ligne par brique, la plus récente en haut de sa section.

## En cours
| Brique | Branche / PR | Ce qui reste |
|---|---|---|
| Réglages : onglets, applications et widgets | branche `claude/project-thread-k5w6qz` ; ADR 0019 acceptée | Codé et testé (maquette `parametres-applications.html` validée le 2026-12-03 avec les 9 recommandations, menu nommé « Réglages » ; `applications.md` règles 15 à 19, `listes.md` règle 3, `comptes.md` règle 15, `organisations.md`) : « Réglages » dans le menu du compte ouvre une page à onglets Mon compte, Applications, Widgets, puis Membres, Zones, Entreprise, Journal pour le propriétaire et les administrateurs ; Image et Vidéo activables par entreprise (confirmation si utilisée, contenus gardés), catalogue « Bientôt », onglet Widgets vide qui s'explique ; la colonne des listes ne propose que les applications activées |
| Où sont diffusées les listes et utilisés les médias | branche `claude/project-thread-k5w6qz` | Codé et testé (maquette `listes-medias-utilisation.html` validée le 2026-12-03, `listes.md` règle 17, `medias.md` règle 16, `interface.md` règle 12) : pastille « Sur 3 écrans » sous chaque liste, « Dans 2 listes » sous chaque média, info-bulle avec les écrans (état, zone) ou les listes (nombre d'écrans), cinq noms puis « et N autres », écrans hors des zones comptés sans nom, filtre Écrans par liste |
| Ordre des réglages image et vidéo, Réglages dans le menu du compte | branche `claude/project-thread-k5w6qz` | Codé et testé (retouches du 2026-12-03, sans maquette ; `applications.md` règle 14, `organisations.md`) : image = nom, durée, période, mouvement, cadrage ; vidéo = nom, son, extrait, lire, période, cadrage ; « Réglages » quitte le bas du menu latéral pour le menu du compte, sous « Mon compte » |
| Publication programmée | PR #28 fusionnée ; ADR 0017 acceptée | Codé et testé (maquette `ecrans-publication-programmee.html` validée le 2026-12-03, spec `ecrans.md` règles 20 à 30) : « Publier » à deux niveaux sur Écrans et l'accueil, fenêtre jour et heure (fuseau de l'entreprise), pastilles bleues et bandeau (Modifier, Publier maintenant, Annuler), messages de confirmation, service de fond qui publie au nom de l'auteur toutes les 30 s (rattrapage au redémarrage, tout ou rien, ligne rouge d'échec à l'accueil), journal. À voir sur le serveur de production avec un vrai écran |
| Images de la vidéo dans l'extrait | branche `claude/project-thread-k5w6qz` ; ADR 0018 acceptée | Codé et testé (maquette `applications-video-scenes.html` validée le 2026-12-03, spec `applications.md` règle 4 bis) : bande de 10 images faite par ffmpeg à la conversion (rattrapage des vidéos existantes au démarrage), bulle de temps et aperçu calé sur la poignée glissée, trait de lecture, clic dans la barre. À voir avec de vraies vidéos sur le serveur de production |
| Page d'accueil | branche `claude/project-thread-k5w6qz` | Codé et testé (maquette `accueil-tableau-de-bord.html` validée le 2026-12-02 avec les 15 recommandations, spec `accueil.md`) : quatre chiffres (écrans en ligne, hors ligne, à publier avec « Publier », espace des médias), « À faire » (écrans hors ligne, à publier, vidéos en échec, contenus qui s'arrêtent dans les 7 jours ou arrêtés depuis 7 jours) ou « Tout tourne », « En ce moment » (6 écrans, problèmes d'abord), activité récente, raccourcis, « Pour commencer » d'une nouvelle entreprise, relecture toutes les 10 s. Le journal note aussi médias, listes, écrans connectés et publications (contrat `IActivityJournal`). À voir avec un vrai écran débranché |
| Cartes médias, une entreprise par compte, visionneuse et retouche | branche `claude/project-thread-k5w6qz` ; ADR 0015 acceptée | Codé et testé (maquette `medias-visionneuse-retouche.html` validée le 2026-12-02 avec les 17 recommandations) : cartes de 240 px ; un compte = une entreprise (plus de choix ni de bascule, « Réglages » au lieu d'« Organisation », adresse déjà inscrite refusée à l'invitation, retirer un membre supprime son compte) ; visionneuse avec flèches, clavier, bande de vignettes, nom enregistré seul, plein écran et téléchargement ; retouche d'image côté serveur (recadrer, pivoter, retourner, redresser, luminosité, contraste, saturation), « Enregistrer » remplace l'image dans les brouillons des listes, copie, retour à l'original. À voir sur de vraies photos de téléphone et en plein écran sur un vrai poste |
| Écran d'attente, recherche et filtres, logo, démarrage du player | branche `claude/project-thread-kjko7o` | Codé et testé (maquette `attente-filtres-logo.html` validée le 2026-12-02, spec `interface.md`) : écran d'attente avec reconnexion légère et service worker (`/app-sw.js`, page `/waiting`), même barre Recherche + « Filtres » sur Médias, Listes et Écrans, seul le point du dernier i orange, écran de démarrage animé du player ; durée d'une image modifiable dans sa ligne, « dès 0:00 » masqué. Colonne `updated_at` ajoutée aux listes (tri « Modifiées récemment »). Script `scripts/deployer.sh` pour le serveur de production. À voir en https sur le serveur |
| Applications Image et Vidéo (tous les réglages) | branche `claude/project-thread-kjko7o` | Codé et testé (maquette `applications-image-video.html` validée le 2026-12-02 avec les 10 recommandations) : un seul média par contenu, cadrage entier ou rempli avec point gardé, fond flouté, noir ou couleur, zoom lent, extrait et nombre de lectures d'une vidéo, son et volume, période de diffusion, nom dans la liste, badges sur la ligne, player à jour (contrat `player-v1` étendu, compatible). À voir sur un vrai écran : son, zoom, changement de jour à minuit |
| Refonte visuelle « Corporate 2 » | PR #14, #15 et #16 (rouge) fusionnées | Décisions 5 et 6 de `identite-visuelle.html` (enregistrement automatique avec « Annuler », durée sur la ligne et sélection multiple) pas encore codées |
| Listes : colonne d'applications, glisser-déposer, fenêtre d'ajout | PR #17 | Codé et testé ; sur téléphone la colonne est sous la liste (écart noté dans `listes.md`) |
| Publication au niveau des écrans, messages en pop-up, état en direct | branche `claude/project-thread-7tjh6o` ; ADR 0014 proposée | Codé et testé (7 retouches du 2026-12-01, sans maquette) : bouton Publier orange dans Écrans, plus de publication sur les listes, icône « À publier » du menu, messages qui partent seuls, état des écrans mis à jour toutes les 10 s, colonne d'applications pleine hauteur. À voir sur un vrai écran |
| Écrans en cartes et format portrait | PR #21 fusionnée ; ADR 0013 proposée | Codé et testé (maquette `ecrans-cartes-format.html` validée le 2026-12-01, sans ce qui était marqué Expert) ; à essayer sur une vraie télévision posée de côté |
| Vidéos dans la médiathèque | PR #18 ; ADR 0012 acceptée | Codé et testé (vraie conversion ffmpeg en test) ; à vérifier sur le serveur (ffmpeg, envois de 2 Go par le proxy) et sur un vrai écran |
| Specs des domaines | — | Règles et parcours à rédiger domaine par domaine (inventaire fait) |

## Reprise du travail (point au 2026-12-01)
À lire en premier par une nouvelle session : ce paragraphe dit où on en est sans l'historique des conversations.

**Fait** : socle du dépôt (#1), squelette applicatif (#2), comptes et organisation (#3 : inscription, confirmation par e-mail, connexion, verrouillage, mot de passe oublié, Mon compte, choix de l'organisation, super-administrateur). Specs `comptes.md` et `organisations.md` validées ; maquette `maquettes/comptes-connexion.html` validée.

**Refonte « Corporate 2 »** (2026-12-01) : charte réécrite (`docs/charte.md`), maquette `maquettes/identite-visuelle.html` validée, ADR 0011 acceptée (PR #14). Menu latéral avec icônes et groupes, organisation en haut du menu, menu du compte en bas (langue, apparence, déconnexion), barre d'onglets en bas sur téléphone ; thème clair / sombre / « comme mon appareil » gardé sur le compte ; contrôles dessinés par Linkivi (listes déroulantes, champ numérique − +, cases, import) ; durée d'un contenu en un champ « 1:30 ». Puis pages en pleine largeur et fenêtre d'aperçu agrandie (`modal-preview`, `preview-stage`), modèle de toutes les fenêtres qui montrent un rendu.

**ADR acceptées** : 0001 pile, 0002 travail avec l'IA, 0003 langues, 0004 modules et base, 0005 comptes et e-mails, 0006 composants d'interface partagés (`Linkivi.Ui`), 0007 contrats entre comptes et organisations pour les invitations, 0008 journal et transfert de propriété.

**Décisions de l'utilisateur à respecter** : un compte appartient à une seule entreprise, le mot « organisation » n'apparaît plus dans l'interface (2026-12-02, ADR 0015) ; langue toujours en liste déroulante, en haut à droite des cartes de connexion ; pas de fuseau à l'inscription (pris du navigateur) ; adresse e-mail non modifiable en V1 ; pages de connexion sobres ; passkeys après la V1 ; l'utilisateur merge lui-même les PR.

**Vérifications réelles ouvertes** (détail dans `verifications-reelles.md`) :
- E-mails par SMTP Infomaniak ou Brevo ; en attendant, expéditeur sur le domaine personnel `lok-izy.fr`. Identifiants SMTP en variables d'environnement du serveur uniquement.
- Super-administrateur créé au démarrage sur le serveur (`Platform__SuperAdmin__*`).
- Staging sur SRVWEB01 : PostgreSQL 19 installé, bases `linkivi_staging` et `linkivi_prod` créées ; déploiement automatique non encore branché. Variables à poser : `ConnectionStrings__Linkivi`, `Platform__PublicUrl`, `Email__Provider=Smtp`, `Email__Smtp__*`, `Platform__SuperAdmin__*`.
- Sessions conservées après un redémarrage du serveur.

**Prochaine étape exacte** :
1. « Membres et zones » terminé (#5, #6, #7 ; ADR 0008 acceptée).
2. Tranche verticale, dans l'ordre voulu par l'utilisateur : médiathèque (images) → listes de lecture (contenus = applications, Image seule) → écrans et player web → hors ligne. Specs validées, ADR 0009 (médiathèque, dépendances entre modules) et 0010 (contrat du player) acceptées, maquette de la médiathèque validée (#8). Médiathèque fusionnée (#9, corrections de relecture en #10). Listes de lecture fusionnées (#11). Écrans et player web codés (module `Linkivi.Screens`, règles 1 à 13 d'`ecrans.md`, 1 à 9 et 11 à 13 de `players.md`, maquette `ecrans-player.html` validée le 2026-12-01) : appairage par code, page Écrans, fenêtre d'un écran, suppression, API du player `/api/player/v1` (contrat `contracts/player-v1.json`), player TypeScript dans `src/Linkivi.Player` servi à `/player` (#12). Hors ligne codé (règle 10 de `players.md`) : dernière version gardée dans le navigateur, images dans le cache, page rouverte sans réseau par un service worker (`/player-sw.js`), pastille « Hors ligne ». Ensuite : déploiement en staging.
3. Ensuite (décision du 2026-11-30, applications avant Android TV) : socle des applications (Image, Vidéo), diaporamas, applications web (page web, YouTube, RSS), petites applications ; puis coquille Android TV, Raspberry Pi et Windows.

## Feuille de route
1. **Socle du dépôt** : règles Claude, docs, CI. ✓
2. **Inventaire du POC** : une spec par domaine, statut « inventaire fait ». ✓
3. **Squelette applicatif** : solution .NET 10, modules, PostgreSQL, tests d'architecture et d'intégration, CI. ✓
4. **Socle applicatif** : comptes, organisations, rôles et zones, design system ✓ ; déploiement staging encore à brancher.
5. **Tranche verticale** : médiathèque → listes → écrans et player web → hors ligne, puis staging. ← en cours (hors ligne)
6. Applications de base (Image, Vidéo, diaporamas, page web, YouTube, RSS, petites applications), puis coquilles Android TV, Raspberry Pi et Windows, programmations, compositions.

## Terminé
| Brique | PR | Date | Non vérifié |
|---|---|---|---|
| Hors ligne du player | #13 | 2026-12-01 | Essai sur un vrai écran, réseau coupé |
| Écrans et player web | #12 | 2026-12-01 | Essai sur un vrai écran |
| Listes de lecture | #11 | 2026-11-30 | — |
| Médiathèque (images) | #9, #10 | 2026-11-30 | Import de vraies photos de téléphone (EXIF) sur le serveur |
| Squelette applicatif, ADR 0002 et 0004 | #2 | 2026-11-30 | `verifier.ps1` sous Windows PowerShell 5.1 ; migrations au démarrage avec un vrai module (catalogue encore vide) |
| Inventaire du POC, ADR 0001 et 0003 | #1 | 2026-11-30 | — |
