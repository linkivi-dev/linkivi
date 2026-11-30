# Applications, widgets, bandeaux, Store

- **Statut** : inventaire fait (à valider)
- **Plan minimum** : Essential
- **Mode** : Simple et Expert (options avancées en Expert)
- **Maquettes** : à reprendre du POC : `contenus.html`, `detail-contenu.html`, `assistant-ajout-simplifie.html`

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
| Store, Mes applications, installation par organisation, interrupteurs, « Nouveau » | simplifier | V1 : applications de base disponibles d'office ; le Store revient avec les applications payantes ou partenaires. |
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
À rédiger une fois l'inventaire validé.

## Parcours
À rédiger une fois l'inventaire validé.

## Cas limites et erreurs
À rédiger une fois l'inventaire validé.

## Droits
Propriétaire, Administrateur et Éditeur : créent et configurent des contenus d'applications. Lecteur : voit seulement. Seuls Propriétaire et Administrateur gèrent les comptes connectés, qui relèvent des réglages.

## Dépendances
Dépend de : `medias`, `connexions` (pour les applications à compte). Expose : types de contenus à `listes` et `compositions`, rendus au player.

## Hors périmètre
- Réseaux sociaux
- Football
- Versions d'applications

## Vérifications réelles
- Météo réelle (Open-Meteo) depuis le serveur de prod
- YouTube : vidéos qui refusent l'intégration
