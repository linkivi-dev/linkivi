# Organisations, membres, rôles, zones

- **Statut** : validée le 2026-11-30
- **Plan minimum** : Essential
- **Mode** : pas encore de mode Simple / Expert (décision du 2026-11-30) ; quand il existera, les périmètres seront réservés à l’Expert
- **Maquettes** : `maquettes/organisations-membres.html`, `maquettes/organisations-zones.html`, `maquettes/organisations-reglages.html` (validées le 2026-11-30) ; `maquettes/medias-visionneuse-retouche.html` (un compte, une entreprise ; validée le 2026-12-02)

## But
Une organisation regroupe les écrans, contenus et membres d'un client. Les administrateurs invitent des membres et décident ce que chacun voit et gère.

## Inventaire du POC
| Fonction du POC | Décision | Remarque |
|---|---|---|
| Organisation : nom, fuseau horaire, durée par défaut d'un contenu | garder |  |
| Toute donnée appartient à une organisation ; filtre global et tests d'isolation | garder | Exigence n° 1. Le niveau revendeur viendra au-dessus, après la V1. |
| Invitation d'un membre par e-mail, renvoi, désactivation | garder |  |
| Deux rôles : Administrateur (tout) et Utilisateur | simplifier | La gestion des rôles est à revoir (décision du 2026-11-30) : voir « Modèle de rôles ». |
| Au moins un administrateur actif | simplifier | Remplacé par : exactement un propriétaire, transférable. |
| Utilisateur : par page, « gère les siens » ou « voit tout en lecture seule » | abandonner | Remplacé par des rôles fixes (voir « Modèle de rôles »). |
| Périmètre d'un utilisateur : zones entières ou écrans un à un | simplifier | Périmètre par zone (voir « Modèle de rôles »). |
| Rôle par aire ou par zone (ancien modèle) | abandonner | Définitif : voir « Modèle de rôles ». |
| Niveaux de droits sur mesure (pages, intégrations, périmètre) | abandonner | Définitif : retiré par le POC lui-même. |
| Aires de gestion (regroupement de zones) | abandonner | Hors V1 (décision du 2026-11-30). Les zones suffisent. |
| Zones ; tout écran est dans une zone, avec une zone « Défaut » par organisation | garder |  |
| Partage d'éléments entre aires | abandonner | Suit les aires. |
| Sélecteur d'aire global dans l'interface | abandonner | Définitif : retiré par le POC. |
| Retrait d'un membre : ses éléments passent à l'administrateur qui le retire | garder |  |
| « Copier les accès de… » à la création d'un membre | abandonner | Hors V1. |
| Vues « Lieux » et « Personnes », actions en lot sur la page Organisation | abandonner | Hors V1, utile au-delà de 50 écrans. |
| Mode Simple / Expert enregistré sur le compte | simplifier | Règle constante : le Simple montre toutes les applications et cache les réglages avancés. Une seule page par écran, l'Expert ne fait qu'ajouter des sections ; pas de pages doublées. |
| Historique des actions (qui a fait quoi) | simplifier | Journal d'audit minimal : publication, appairage, membres. |

## Modèle de rôles (validé le 2026-11-30)
Un membre a **un seul rôle** dans l'organisation et, selon ce rôle, un **périmètre** : toute l'organisation ou une liste de zones.

| Rôle | Périmètre | Ce qu'il fait |
|---|---|---|
| Propriétaire | toute l'organisation | Tout, plus l'abonnement, la suppression de l'organisation et le transfert de propriété. Exactement un par organisation. |
| Administrateur | toute l'organisation | Tout sauf l'abonnement et la suppression : membres, réglages, zones, écrans, contenus, publication. |
| Éditeur | zones choisies, ou toute l'organisation | Crée et modifie médias, listes et programmations ; appaire et publie sur les écrans de ses zones. Ni membres ni réglages. |
| Lecteur | zones choisies, ou toute l'organisation | Voit l'état des écrans et les contenus, sans rien modifier. |

- Médias et listes sont à toute l'organisation en V1 (pas de partage) : le périmètre ne filtre que les écrans, donc la publication et les programmations.
- Un rôle par zone est écarté : chaque membre aurait une matrice de droits à régler, ce qui est difficile à comprendre et à tester.
- Plus tard, sans changer ce modèle : « soumis à approbation » (case sur l'Éditeur), et des aires au-dessus des zones si un client gère beaucoup de sites.

## Règles
Brique « Comptes et organisation » : 1 à 3. Brique « Membres et zones », en trois PR : (1) menu, page Organisation, zones et réglages : 1, 4, 19 à 21 ; (2) membres, invitations, rôles et périmètres : 5 à 13, 17, 18, 22 ; (3) transfert de propriété et journal : 14 à 16, 23.

### Organisation
1. Une organisation a un nom (obligatoire, 100 caractères au plus), un fuseau horaire et une durée par défaut d’un contenu : un nombre entier de secondes de 1 à 3 600, 10 à la création.
2. Toute donnée d'un module porte l'identifiant de son organisation. Un filtre global ne laisse lire que celles de l'organisation courante ; chaque module a un test qui le prouve avec deux organisations.
3. Une organisation est créée par l'inscription (spec `comptes.md`), avec sa zone « Défaut » et son propriétaire.
4. Le propriétaire et les administrateurs modifient le nom, le fuseau, la durée par défaut et la langue des écrans.
4 ter. **Langue des écrans** (demande du 2026-12-11 : l'heure et la météo d'un Raspberry Pi s'affichaient en anglais) : une organisation a une langue, français ou anglais, dans laquelle ses écrans affichent dates, heures, jours de la météo et textes du player (`players.md`, règle 13). À la création, c'est la langue de la personne qui crée l'espace ; les organisations créées avant cette règle sont en français. Réglages › Entreprise la montre sous le fuseau (« Langue des écrans ») ; un changement arrive aux écrans à leur prochain contact, sans « Publier ». La langue du back-office reste celle de chaque personne.
4 bis. Une organisation a un code des réglages des écrans, 4 chiffres tirés au hasard à la création. Il protège les réglages cachés des coquilles (`players.md`, règle 25). Le propriétaire et les administrateurs le voient dans Réglages › Entreprise et en tirent un nouveau avec « Changer le code » ; les écrans le reçoivent à leur prochain contact, sans « Publier » (demande du 2026-12-05).

### Membres et invitations
5. Le propriétaire et les administrateurs invitent une personne par son adresse e-mail, avec un rôle (Administrateur, Éditeur ou Lecteur) et, pour un Éditeur ou un Lecteur, un périmètre.
6. L'invitation est valable 7 jours. Elle peut être renvoyée (nouveau délai de 7 jours) ou annulée tant qu'elle n'est pas acceptée.
7. En ouvrant le lien, une personne sans compte crée son compte (nom, mot de passe ; l'adresse est déjà vérifiée par le lien). Une personne dont le compte a été créé après l'invitation, sans entreprise, se connecte et rejoint l'organisation ; si son compte appartient déjà à une autre entreprise, la page le dit et rien ne change (ADR 0015).
8. Inviter une adresse déjà membre de l’organisation, une adresse qui a déjà un compte Linkivi (un compte n'appartient qu'à une entreprise, ADR 0015), ou une adresse qui a une invitation en cours de validité, est refusé avec un message qui le dit. Une invitation expirée reste listée (« Expirée le … ») et une nouvelle invitation à la même adresse la remplace.
9. Le rôle Propriétaire ne se donne jamais par invitation, seulement par transfert.

### Rôles et périmètres
10. Un membre a un seul rôle. Les droits de chaque rôle sont ceux du tableau « Modèle de rôles ».
11. Le périmètre d'un Éditeur ou d'un Lecteur est soit « toute l'organisation », soit une liste d'au moins une zone. Celui d'un Propriétaire ou d'un Administrateur est toujours toute l'organisation. Tant que le mode Simple / Expert n’existe pas (décision du 2026-11-30), le choix du périmètre est proposé à tous les administrateurs.
12. Le propriétaire et les administrateurs changent le rôle et le périmètre de tout membre, sauf du propriétaire. Le changement s'applique à la requête suivante du membre, sans reconnexion.
13. Un administrateur ne peut ni modifier son propre rôle ou périmètre, ni se désactiver, ni se retirer (évite de se bloquer dehors par erreur). Il n’y a pas de « Quitter l’organisation » en V1.

### Propriétaire
14. Une organisation a exactement un propriétaire.
15. Le propriétaire transfère la propriété à un administrateur actif, après avoir retapé son mot de passe. Il devient administrateur ; le nouveau propriétaire reçoit un e-mail qui le lui annonce.
16. Le propriétaire ne peut être ni désactivé ni retiré ; il doit d'abord transférer la propriété.

### Désactivation et retrait
17. Désactiver un membre lui retire l'accès à l'organisation tout de suite ; il peut être réactivé avec le même rôle et le même périmètre.
18. Retirer un membre est définitif : il perd l'accès, et les éléments qu'il a créés passent à la personne qui l'a retiré. Son compte est supprimé : l'adresse peut être invitée ailleurs ; le journal garde son nom (décision du 2026-12-02, ADR 0015). Tant que les briques Médias et Listes n'existent pas, il n'y a rien à transférer : la fenêtre de retrait ne donne pas encore de nombres.

### Zones
19. Une zone a un nom, unique dans l'organisation sans tenir compte des majuscules (60 caractères au plus).
20. La zone « Défaut » existe toujours : on peut la renommer, pas la supprimer.
21. Le propriétaire et les administrateurs créent, renomment et suppriment les zones. Supprimer une zone déplace ses écrans dans la zone « Défaut » et la retire des périmètres.
21 bis. Chaque zone, « Défaut » comprise, a un interrupteur « Écrans synchronisés » sur la page Zones (propriétaire et administrateurs ; demande de l'utilisateur du 2026-12-07, sans maquette). Allumé, les écrans de la zone passent le même contenu au même moment (`players.md`, règles 28 à 30). Comme tout ce qui change ce qu'un écran affiche, il arrive sur les écrans au prochain « Publier » : les écrans de la zone passent « À publier ». Le message « Les écrans de « Hall » seront synchronisés au prochain « Publier ». » le rappelle. Un écran changé de zone suit le réglage de sa nouvelle zone, au « Publier » suivant.
22. Un Éditeur ou un Lecteur dont le périmètre devient vide ne voit plus aucun écran ; la page Membres le signale pour qu'un administrateur lui en redonne.

### Journal
23. Sont journalisés, avec la date et l'auteur : invitation, acceptation, changement de rôle ou de périmètre, désactivation, réactivation, retrait, transfert de propriété, création, renommage et suppression de zone. Le propriétaire et les administrateurs le consultent. Le journal est conservé 12 mois, puis effacé automatiquement ; il s’affiche groupé par jour, 50 lignes à la fois, sans filtre en V1. Les heures sont celles du fuseau de l'organisation. « Afficher plus » va jusqu'aux 1 000 lignes les plus récentes. Renvoyer ou annuler une invitation n'est pas journalisé. Depuis la page d'accueil (2026-12-02, `accueil.md` règles 11 à 13), le journal note aussi les médias importés, retouchés ou supprimés, les listes créées, modifiées ou supprimées, les écrans connectés et les publications ; l'accueil en montre les dernières lignes à tous les membres, limitées aux écrans de leurs zones.

## Parcours
### P1 — Inviter un éditeur limité à une zone
Administrateur : Membres → Inviter → adresse, rôle Éditeur, zone « Siège » → l'invité ouvre le lien, crée son compte → il arrive dans l'organisation et ne voit que la zone « Siège ».

### P2 — Changer le rôle d'un membre
Administrateur : Membres → passer un Lecteur en Éditeur sur toute l'organisation → le membre voit le changement sans se reconnecter.

### P3 — Désactiver puis réactiver un membre
Administrateur : désactiver un membre → il perd l'accès à sa requête suivante → le réactiver → il retrouve le même rôle.

### P4 — Transférer la propriété
Propriétaire : Organisation → Transférer la propriété → choisir un administrateur, retaper son mot de passe → il devient administrateur, l'autre propriétaire.

### P5 — Gérer les zones
Administrateur : Zones → créer « Accueil » → la renommer → la supprimer → ses écrans reviennent dans « Défaut ».

## Cas limites et erreurs
- Invitation expirée, annulée ou déjà acceptée : page qui le dit ; l'invité demande un nouveau lien à l'organisation.
- Invitation ouverte en étant connecté avec une autre adresse : on propose de se déconnecter pour continuer avec l'adresse invitée.
- Deux administrateurs qui modifient le même membre en même temps : la seconde modification est refusée avec « Ce membre a changé, rechargez la page ».
- Dernier administrateur qui se désactiverait : impossible, le propriétaire existe toujours (règle 16).
- Membre désactivé déjà connecté : sa requête suivante le renvoie vers une page « Votre accès à cette organisation est suspendu ».
- Transfert vers un administrateur désactivé ou rétrogradé entre-temps : refusé avec « Cette personne ne peut plus recevoir la propriété : son accès a changé ».
- Mot de passe faux au transfert : « Mot de passe incorrect. » ; les erreurs comptent pour le verrouillage du compte.

## Écarts avec la maquette (V1)
- L'aperçu « Ce que cette personne pourra faire » des fenêtres Inviter et Modifier n'est pas affiché : les pages sont rendues côté serveur, sans script, et l'aperçu ne pourrait pas suivre les choix en direct. Il reviendra avec les écrans, quand il aura des nombres à montrer.
- Les nombres d'écrans par zone ne sont pas affichés : il n'y a pas encore d'écrans.
- Après une action, le message de confirmation est générique (« Invitation envoyée. ») et ne reprend pas l'adresse ni le nom.

## Droits
Voir « Modèle de rôles ». Le propriétaire et les administrateurs voient, dans la page Réglages du menu du compte, les onglets Membres, Zones, Entreprise (ex « Général ») et Journal, après Mon compte, Applications et Widgets et un trait (maquette `parametres-applications.html`, validée le 2026-12-03 ; Propriété en bas d'Entreprise pour le propriétaire seul). À l'écran, l'organisation s'appelle « entreprise » (décision du 2026-12-02). Un Éditeur ou un Lecteur qui ouvre ces adresses voit une page qui lui dit son rôle, ses zones et le nom des administrateurs à contacter.

## Dépendances
Exposé : organisation courante, membre courant, son rôle et son périmètre (zones), la liste des zones. Utilisé par tous les modules. Dépend de : `comptes` (identité), `notifications` (e-mails d'invitation).

## Hors périmètre
- Niveaux de droits sur mesure
- Aires de gestion
- Partage entre aires
- Actions en lot

## Vérifications réelles
- Réception réelle des e-mails d'invitation.
